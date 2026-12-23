using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Core.Interfaces.Proveedores;
using EOP.Gestion.Core.ServiciosDominio.Facturacion;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Facturacion
{
    // S5-T16 (US-068, RF-104): registra una factura de compra con su PDF original,
    // el RUT que tiene hoy el proveedor y la cotización de la fecha de emisión.
    // S5-T17: si algo falla, no queda una factura incompleta ni un PDF sin factura.
    public class GuardarFacturaCompra
    {
        // Carpeta del almacenamiento privado donde van estos PDF.
        public const string Carpeta = "facturas-compra";

        // La cotización no es un campo del formulario, por eso su error tiene una clave propia.
        public const string ClaveErrorCotizacion = "Cotizacion";

        // Lo mismo para las fallas del almacenamiento o de la base (S5-T17).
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

        private readonly ValidarFacturaCompra _validarFacturaCompra;
        private readonly IRepositorioFacturasCompra _repositorioFacturasCompra;
        private readonly IRepositorioProveedores _repositorioProveedores;
        private readonly IServicioCotizaciones _servicioCotizaciones;
        private readonly Func<IServicioAlmacenamiento> _obtenerAlmacenamiento;
        private readonly TimeProvider _reloj;

        // El almacenamiento llega como una función para pedirlo recién al momento de subir el PDF:
        // si le falta configuración, el formulario igual se puede abrir (RNF-13).
        public GuardarFacturaCompra(
            ValidarFacturaCompra validarFacturaCompra,
            IRepositorioFacturasCompra repositorioFacturasCompra,
            IRepositorioProveedores repositorioProveedores,
            IServicioCotizaciones servicioCotizaciones,
            Func<IServicioAlmacenamiento> obtenerAlmacenamiento,
            TimeProvider reloj)
        {
            _validarFacturaCompra = validarFacturaCompra;
            _repositorioFacturasCompra = repositorioFacturasCompra;
            _repositorioProveedores = repositorioProveedores;
            _servicioCotizaciones = servicioCotizaciones;
            _obtenerAlmacenamiento = obtenerAlmacenamiento;
            _reloj = reloj;
        }

        public async Task<ResultadoGuardarFacturaCompra> EjecutarAsync(
            DatosFacturaCompraDto datos,
            CancellationToken cancellationToken = default)
        {
            var resultado = new ResultadoGuardarFacturaCompra();

            // 1. Validamos todos los datos, incluido el duplicado.
            resultado.Errores = await _validarFacturaCompra.EjecutarAsync(
                datos.ProveedorId,
                datos.TipoComprobante,
                datos.FechaEmision,
                datos.Serie,
                datos.NumeroReal,
                datos.Importe,
                datos.Moneda,
                datos.RutReceptor,
                datos.NombrePdf,
                datos.ContenidoPdf,
                cancellationToken);

            if (resultado.Errores.Count > 0)
            {
                return resultado;
            }

            // De acá en adelante sabemos que los datos obligatorios están.
            DateOnly fechaEmision = datos.FechaEmision!.Value;

            // 2. Conseguimos la cotización antes de subir el PDF: si falta, no queda nada guardado.
            CotizacionUsd? cotizacion = await ObtenerCotizacionAsync(
                fechaEmision, resultado.Errores, cancellationToken);

            if (cotizacion == null)
            {
                return resultado;
            }

            // 3. El RUT emisor es el que tiene el proveedor en este momento. Queda copiado en la
            // factura, así que no cambia aunque después se modifique el del proveedor.
            string? rutEmisor = await _repositorioProveedores.ObtenerRutPorIdAsync(
                datos.ProveedorId!.Value, cancellationToken);

            // 4. Subimos el PDF al almacenamiento privado. Va antes que los datos porque, al revés,
            // podría quedar una factura registrada sin su PDF.
            string nombrePdf = QuitarCarpetas(datos.NombrePdf!);

            var archivo = new ArchivoParaGuardar(
                Carpeta,
                nombrePdf,
                "application/pdf",
                datos.ContenidoPdf!);

            // Desde acá no pasamos el cancellationToken a propósito: si el usuario cierra la pestaña
            // en plena subida, el PDF podría quedar guardado sin que sepamos su referencia. Es más
            // seguro terminar el registro.
            IServicioAlmacenamiento almacenamiento;
            string referenciaPdf;

            try
            {
                almacenamiento = _obtenerAlmacenamiento();
                referenciaPdf = await almacenamiento.GuardarAsync(archivo, CancellationToken.None);
            }
            catch (Exception falla) when (falla is AlmacenamientoNoDisponibleException || falla is InvalidOperationException)
            {
                // InvalidOperationException es la que avisa que falta configurar el almacenamiento.
                resultado.Errores.Add(ClaveErrorGuardado, MensajeAlmacenamientoNoDisponible);
                resultado.TipoDeFalla = falla.GetType().Name;
                return resultado;
            }

            // 5. Guardamos la factura.
            int? correlativo = null;
            bool seGuardo;

            try
            {
                correlativo = await _repositorioFacturasCompra.ObtenerSiguienteCorrelativoAsync(
                    CancellationToken.None);

                var factura = new FacturaCompra(
                    correlativo.Value,
                    datos.ProyectoId,
                    datos.ProveedorId.Value,
                    datos.TipoComprobante!.Value,
                    fechaEmision,
                    datos.Serie!,
                    datos.NumeroReal!,
                    datos.Importe!.Value,
                    datos.Moneda!.Value,
                    rutEmisor!,
                    cotizacion.Valor,
                    // La fecha de la publicación que usamos, que puede ser anterior a la de emisión.
                    cotizacion.FechaPublicacion,
                    referenciaPdf,
                    nombrePdf);

                seGuardo = await _repositorioFacturasCompra.AgregarAsync(factura, CancellationToken.None);
            }
            catch (Exception falla)
            {
                await ResolverFallaAlRegistrarAsync(
                    resultado, falla, correlativo, almacenamiento, referenciaPdf);
                return resultado;
            }

            if (!seGuardo)
            {
                // Otra persona registró el mismo comprobante mientras guardábamos este.
                resultado.Errores.Add("NumeroReal", ValidarFacturaCompra.MensajeDuplicado);
                await BorrarPdfSinFacturaAsync(resultado, almacenamiento, referenciaPdf);
                return resultado;
            }

            resultado.Codigo = GeneradorCodigoFacturaCompra.Generar(correlativo.Value);
            return resultado;
        }

        // La base falló con el PDF ya subido. Antes de borrarlo nos fijamos si la factura quedó
        // guardada: la conexión se puede cortar justo después de guardar, y en ese caso borrar el
        // PDF dejaría una factura registrada sin su archivo.
        private async Task ResolverFallaAlRegistrarAsync(
            ResultadoGuardarFacturaCompra resultado,
            Exception falla,
            int? correlativo,
            IServicioAlmacenamiento almacenamiento,
            string referenciaPdf)
        {
            bool quedoGuardada = false;

            // Si ni siquiera llegamos a tener un número, seguro que no se guardó nada.
            if (correlativo.HasValue)
            {
                try
                {
                    quedoGuardada = await _repositorioFacturasCompra.ExisteCorrelativoAsync(
                        correlativo.Value, CancellationToken.None);
                }
                catch (Exception)
                {
                    // La base sigue sin responder y no podemos saberlo. Dejamos el PDF donde está
                    // y devolvemos su referencia para que quede en los logs.
                    resultado.Errores.Add(ClaveErrorGuardado, MensajeSinConfirmar);
                    resultado.TipoDeFalla = falla.GetType().Name;
                    resultado.ReferenciaSinAsociar = referenciaPdf;
                    return;
                }
            }

            if (quedoGuardada)
            {
                resultado.Codigo = GeneradorCodigoFacturaCompra.Generar(correlativo!.Value);
                return;
            }

            resultado.Errores.Add(ClaveErrorGuardado, MensajeFallaAlRegistrar);
            resultado.TipoDeFalla = falla.GetType().Name;
            await BorrarPdfSinFacturaAsync(resultado, almacenamiento, referenciaPdf);
        }

        // El PDF se subió pero la factura no se registró: lo borramos para que no quede suelto.
        private static async Task BorrarPdfSinFacturaAsync(
            ResultadoGuardarFacturaCompra resultado,
            IServicioAlmacenamiento almacenamiento,
            string referenciaPdf)
        {
            try
            {
                await almacenamiento.EliminarNoRegistradoAsync(referenciaPdf, CancellationToken.None);
            }
            catch (Exception)
            {
                // Si tampoco se puede borrar, el usuario tiene que ver igual por qué no se guardó
                // la factura. Devolvemos la referencia para que quede en los logs.
                resultado.ReferenciaSinAsociar = referenciaPdf;
            }
        }

        // Devuelve la cotización para la fecha de emisión, o null si no hay una que se pueda usar.
        // En ese caso deja el motivo en la lista de errores.
        //
        // La pedimos también para las compras en UYU: el Costo real total del proyecto se muestra
        // en UYU y en USD sumando el equivalente histórico de cada compra (RF-103). Como la factura
        // no se puede editar después, la cotización tiene que quedar guardada ahora.
        private async Task<CotizacionUsd?> ObtenerCotizacionAsync(
            DateOnly fechaEmision,
            Dictionary<string, string> errores,
            CancellationToken cancellationToken)
        {
            DateTime ahoraEnUruguay = ZonaHorariaUruguay.ConvertirUtcALocal(_reloj.GetUtcNow().UtcDateTime);

            if (fechaEmision > DateOnly.FromDateTime(ahoraEnUruguay))
            {
                errores.Add("FechaEmision", MensajeFechaFutura);
                return null;
            }

            CotizacionUsd? cotizacion;

            try
            {
                cotizacion = await _servicioCotizaciones.ObtenerCotizacionHistoricaAsync(
                    fechaEmision, cancellationToken);
            }
            catch (CotizacionNoDisponibleException falla)
            {
                // Que el servicio falle no significa que no haya publicación. No usamos la
                // cotización de otra fecha: rechazamos el guardado y contamos el motivo.
                errores.Add(ClaveErrorCotizacion, "No se guardó la factura. " + falla.Message);
                return null;
            }

            if (cotizacion == null)
            {
                errores.Add(ClaveErrorCotizacion, MensajeSinCotizacion);
                return null;
            }

            // Si la base tuviera que redondear la cotización, guardaríamos un valor que nunca se publicó.
            if (cotizacion.PerdioPrecisionAlLeer
                || !ValidadorBorradorPresupuesto.AdmitePrecisionDeGuardado(cotizacion.Valor))
            {
                errores.Add(ClaveErrorCotizacion, MensajeCotizacionNoGuardable);
                return null;
            }

            return cotizacion;
        }

        // Algunos navegadores mandan la ruta completa del archivo: solo nos sirve el nombre.
        private static string QuitarCarpetas(string nombreArchivo)
        {
            return Path.GetFileName(nombreArchivo.Replace('\\', '/'));
        }
    }
}
