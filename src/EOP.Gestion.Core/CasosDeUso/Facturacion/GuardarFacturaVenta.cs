using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Core.ServiciosDominio.Clientes;
using EOP.Gestion.Core.ServiciosDominio.Facturacion;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Facturacion
{
    // S5-T13: registra una factura de venta junto con su PDF
    // original y la cotización histórica cuando corresponde.
    public class GuardarFacturaVenta
    {
        public const string Carpeta = "facturas-venta";

        public const string ClaveErrorCotizacion = "Cotizacion";

        public const string ClaveErrorGuardado = "Guardado";

        public const string MensajeAlmacenamientoNoDisponible =
            "No se guardó la factura porque el almacenamiento de archivos no está disponible. Adjuntá de nuevo el PDF e intentá más tarde.";

        public const string MensajeFallaAlRegistrar =
            "No se pudo guardar la factura. Adjuntá de nuevo el PDF e intentá más tarde.";

        public const string MensajeSinConfirmar =
            "No pudimos confirmar si la factura quedó guardada. Intentá registrarla de nuevo más tarde: si ya se guardó, te vamos a avisar que el comprobante existe.";

        public const string MensajeFechaFutura =
            "La fecha de emisión no puede ser posterior a hoy, porque todavía no hay cotización para ese día.";

        public const string MensajeSinCotizacion =
            "No se guardó la factura: no existe una cotización del dólar publicada para la fecha de emisión ni para una fecha anterior.";

        public const string MensajeCotizacionNoGuardable =
            "No se guardó la factura: la cotización publicada no se puede guardar exacta. Se admiten hasta 18 dígitos enteros y 10 decimales.";

        private readonly ValidarFacturaVenta _validarFacturaVenta;

        private readonly IRepositorioFacturasVenta _repositorioFacturasVenta;

        private readonly IServicioCotizaciones _servicioCotizaciones;

        private readonly Func<IServicioAlmacenamiento> _obtenerAlmacenamiento;

        private readonly TimeProvider _reloj;

        public GuardarFacturaVenta(
            ValidarFacturaVenta validarFacturaVenta,
            IRepositorioFacturasVenta repositorioFacturasVenta,
            IServicioCotizaciones servicioCotizaciones,
            Func<IServicioAlmacenamiento> obtenerAlmacenamiento,
            TimeProvider reloj)
        {
            _validarFacturaVenta = validarFacturaVenta;
            _repositorioFacturasVenta = repositorioFacturasVenta;
            _servicioCotizaciones = servicioCotizaciones;
            _obtenerAlmacenamiento = obtenerAlmacenamiento;
            _reloj = reloj;
        }

        public async Task<ResultadoGuardarFacturaVenta> EjecutarAsync(
            DatosFacturaVentaDto datos,
            CancellationToken cancellationToken = default)
        {
            var resultado = new ResultadoGuardarFacturaVenta();

            // 1. Reutilizamos las validaciones de la S5-T12.
            resultado.Errores =
                await _validarFacturaVenta.EjecutarAsync(
                    datos.TipoComprobante,
                    datos.FechaEmision,
                    datos.Serie,
                    datos.NumeroReal,
                    datos.Importe,
                    datos.Moneda,
                    datos.RutEmisor,
                    datos.RutReceptor,
                    datos.NombrePdf,
                    datos.ContenidoPdf,
                    cancellationToken);

            if (resultado.Errores.Count > 0)
            {
                return resultado;
            }

            if (datos.ProyectoId <= 0 || datos.ClienteId <= 0)
            {
                resultado.Errores.Add(
                    ClaveErrorGuardado,
                    "El proyecto o cliente indicado no es válido.");

                return resultado;
            }

            DateOnly fechaEmision = datos.FechaEmision!.Value;

            CotizacionUsd? cotizacion = null;

            // 2. Las ventas se consolidan en UYU.
            // Solo necesitamos una cotización histórica
            // cuando la factura está expresada en USD.
            if (datos.Moneda == Moneda.USD)
            {
                cotizacion = await ObtenerCotizacionAsync(
                    fechaEmision,
                    resultado.Errores,
                    cancellationToken);

                if (cotizacion == null)
                {
                    return resultado;
                }
            }

            // 3. Preparamos el PDF original.
            // Conservamos el nombre, pero no una posible ruta
            // enviada por el navegador.
            string nombrePdf = Path.GetFileName(
                datos.NombrePdf!.Replace('\\', '/'));

            Stream contenidoPdf = datos.ContenidoPdf!;

            // Las validaciones pueden haber leído el archivo.
            // Volvemos al principio para subirlo completo.
            contenidoPdf.Position = 0;

            var archivo = new ArchivoParaGuardar(
                Carpeta,
                nombrePdf,
                "application/pdf",
                contenidoPdf);

            // Comprobamos si el usuario canceló antes de iniciar
            // las operaciones de almacenamiento y persistencia.
            cancellationToken.ThrowIfCancellationRequested();

            IServicioAlmacenamiento almacenamiento;
            string referenciaPdf;

            try
            {
                // Solicitamos Azure recién cuando necesitamos
                // guardar el PDF, no al abrir el formulario.
                almacenamiento = _obtenerAlmacenamiento();

                // Una vez iniciada la subida, intentamos completar
                // el registro aunque el usuario cierre la pestaña.
                referenciaPdf = await almacenamiento.GuardarAsync(
                    archivo,
                    CancellationToken.None);
            }
            catch (Exception falla)
                when (falla is AlmacenamientoNoDisponibleException
                    || falla is InvalidOperationException)
            {
                resultado.Errores.Add(
                    ClaveErrorGuardado,
                    MensajeAlmacenamientoNoDisponible);

                resultado.TipoDeFalla = falla.GetType().Name;

                return resultado;
            }

            // 4. El PDF ya está guardado.
            // Ahora obtenemos el correlativo y registramos la factura.
            int? correlativo = null;
            bool seGuardo;

            try
            {
                correlativo =
                    await _repositorioFacturasVenta
                        .ObtenerSiguienteCorrelativoAsync(
                            CancellationToken.None);

                var factura = new FacturaVenta(
                    correlativo.Value,
                    datos.ProyectoId,
                    datos.ClienteId,
                    datos.TipoComprobante!.Value,
                    fechaEmision,
                    datos.Serie!,
                    datos.NumeroReal!,
                    datos.Importe!.Value,
                    datos.Moneda!.Value,
                    ValidadorRut.Normalizar(datos.RutEmisor),
                    ValidadorRut.Normalizar(datos.RutReceptor),
                    cotizacion?.Valor,
                    cotizacion?.FechaPublicacion,
                    referenciaPdf,
                    nombrePdf);

                seGuardo =
                    await _repositorioFacturasVenta.AgregarAsync(
                        factura,
                        CancellationToken.None);
            }
            catch (Exception falla)
            {
                await ResolverFallaAlRegistrarAsync(
                    resultado,
                    falla,
                    correlativo,
                    almacenamiento,
                    referenciaPdf);

                return resultado;
            }

            // Otra persona pudo registrar el mismo comprobante
            // después de nuestra validación inicial.
            if (!seGuardo)
            {
                resultado.Errores.Add(
                    "NumeroReal",
                    ValidarFacturaVenta.MensajeDuplicado);

                await BorrarPdfSinFacturaAsync(
                    resultado,
                    almacenamiento,
                    referenciaPdf);

                return resultado;
            }

            // 5. La factura quedó registrada correctamente.
            resultado.Codigo =
                GeneradorCodigoFacturaVenta.Generar(
                    correlativo!.Value);

            return resultado;
        }

        private async Task<CotizacionUsd?> ObtenerCotizacionAsync(
            DateOnly fechaEmision,
            Dictionary<string, string> errores,
            CancellationToken cancellationToken)
        {
            DateTime ahoraEnUruguay =
                ZonaHorariaUruguay.ConvertirUtcALocal(
                    _reloj.GetUtcNow().UtcDateTime);

            if (fechaEmision > DateOnly.FromDateTime(ahoraEnUruguay))
            {
                errores.Add(
                    "FechaEmision",
                    MensajeFechaFutura);

                return null;
            }

            CotizacionUsd? cotizacion;

            try
            {
                cotizacion =
                    await _servicioCotizaciones
                        .ObtenerCotizacionHistoricaAsync(
                            fechaEmision,
                            cancellationToken);
            }
            catch (CotizacionNoDisponibleException falla)
            {
                errores.Add(
                    ClaveErrorCotizacion,
                    "No se guardó la factura. " + falla.Message);

                return null;
            }

            if (cotizacion == null)
            {
                errores.Add(
                    ClaveErrorCotizacion,
                    MensajeSinCotizacion);

                return null;
            }

            // No queremos guardar una cotización incorrecta,
            // posterior a la emisión o con pérdida de precisión.
            if (cotizacion.Valor <= 0 ||
                cotizacion.FechaPublicacion > fechaEmision)
            {
                errores.Add(
                    ClaveErrorCotizacion,
                    "La cotización obtenida no es válida para la fecha de emisión.");

                return null;
            }

            if (cotizacion.PerdioPrecisionAlLeer ||
                !ValidadorBorradorPresupuesto.AdmitePrecisionDeGuardado(
                    cotizacion.Valor))
            {
                errores.Add(
                    ClaveErrorCotizacion,
                    MensajeCotizacionNoGuardable);

                return null;
            }

            return cotizacion;
        }

        private async Task ResolverFallaAlRegistrarAsync(
            ResultadoGuardarFacturaVenta resultado,
            Exception falla,
            int? correlativo,
            IServicioAlmacenamiento almacenamiento,
            string referenciaPdf)
        {
            bool quedoGuardada = false;

            // Si tenemos un correlativo, es posible que SQL Server
            // haya guardado la factura antes de perder la conexión.
            if (correlativo.HasValue)
            {
                try
                {
                    quedoGuardada =
                        await _repositorioFacturasVenta
                            .ExisteCorrelativoAsync(
                                correlativo.Value,
                                CancellationToken.None);
                }
                catch (Exception)
                {
                    // Si no sabemos si se guardó, no borramos el PDF.
                    // Podríamos dejar una factura sin su archivo.
                    resultado.Errores.Add(
                        ClaveErrorGuardado,
                        MensajeSinConfirmar);

                    resultado.TipoDeFalla = falla.GetType().Name;
                    resultado.ReferenciaSinAsociar = referenciaPdf;

                    return;
                }
            }

            if (quedoGuardada)
            {
                resultado.Codigo =
                    GeneradorCodigoFacturaVenta.Generar(
                        correlativo!.Value);

                return;
            }

            resultado.Errores.Add(
                ClaveErrorGuardado,
                MensajeFallaAlRegistrar);

            resultado.TipoDeFalla = falla.GetType().Name;

            await BorrarPdfSinFacturaAsync(
                resultado,
                almacenamiento,
                referenciaPdf);
        }

        private static async Task BorrarPdfSinFacturaAsync(
            ResultadoGuardarFacturaVenta resultado,
            IServicioAlmacenamiento almacenamiento,
            string referenciaPdf)
        {
            try
            {
                // Solo eliminamos el archivo si sabemos que
                // no quedó registrado en una factura.
                await almacenamiento.EliminarNoRegistradoAsync(
                    referenciaPdf,
                    CancellationToken.None);
            }
            catch (Exception)
            {
                // Si Azure tampoco permite eliminarlo,
                // conservamos la referencia para los logs.
                resultado.ReferenciaSinAsociar = referenciaPdf;
            }
        }
    }
}