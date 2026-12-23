using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Core.Interfaces.Proveedores;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Facturacion
{
    // S5-T16 (US-068, RF-104): registra una factura de compra con su PDF original,
    // el RUT que tiene hoy el proveedor y la cotización de la fecha de emisión.
    public class GuardarFacturaCompra
    {
        // Carpeta del almacenamiento privado donde van estos PDF.
        public const string Carpeta = "facturas-compra";

        // La cotización no es un campo del formulario, por eso su error tiene una clave propia.
        public const string ClaveErrorCotizacion = "Cotizacion";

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

            IServicioAlmacenamiento almacenamiento = _obtenerAlmacenamiento();
            string referenciaPdf = await almacenamiento.GuardarAsync(archivo, cancellationToken);

            // 5. Guardamos la factura. No pasamos el cancellationToken a propósito: el PDF ya está
            // subido, así que terminamos el registro aunque el usuario cierre la pestaña.
            int correlativo = await _repositorioFacturasCompra.ObtenerSiguienteCorrelativoAsync(
                CancellationToken.None);

            var factura = new FacturaCompra(
                correlativo,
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

            bool seGuardo = await _repositorioFacturasCompra.AgregarAsync(factura, CancellationToken.None);

            if (!seGuardo)
            {
                // Otra persona registró el mismo comprobante mientras guardábamos este.
                resultado.Errores.Add("NumeroReal", ValidarFacturaCompra.MensajeDuplicado);
                return resultado;
            }

            resultado.Codigo = factura.Codigo;
            return resultado;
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
