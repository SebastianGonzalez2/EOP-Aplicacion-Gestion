using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Clientes;
using EOP.Gestion.Core.ServiciosDominio.Compartidos;
using EOP.Gestion.Core.ServiciosDominio.Facturacion;

namespace EOP.Gestion.Core.CasosDeUso.Facturacion
{
    public class ValidarFacturaVenta
    {
        public const string MensajeDuplicado =
            "Ya existe una factura de venta activa con ese comprobante.";

        private readonly IRepositorioFacturasVenta _repositorioFacturasVenta;

        private readonly IValidadorEstructuraPdf _validadorEstructuraPdf;

        public ValidarFacturaVenta(
            IRepositorioFacturasVenta repositorioFacturasVenta,
            IValidadorEstructuraPdf validadorEstructuraPdf)
        {
            _repositorioFacturasVenta = repositorioFacturasVenta;
            _validadorEstructuraPdf = validadorEstructuraPdf;
        }

        public async Task<Dictionary<string, string>> EjecutarAsync(
            TipoComprobante? tipoComprobante,
            DateOnly? fechaEmision,
            string? serie,
            string? numeroReal,
            decimal? importe,
            Moneda? moneda,
            string? rutEmisor,
            string? rutReceptor,
            string? nombrePdf,
            Stream? contenidoPdf,
            CancellationToken cancellationToken = default)
        {
            // Primero comprobamos los datos ingresados manualmente.
            Dictionary<string, string> errores =
                ValidadorDatosFacturaVenta.Validar(
                    tipoComprobante,
                    fechaEmision,
                    serie,
                    numeroReal,
                    importe,
                    moneda);

            // Los RUT se obtienen desde el servidor.
            // Los validamos antes de permitir registrar una factura.
            if (!ValidadorRut.EsValido(rutEmisor))
            {
                errores.Add(
                    "RutEmisor",
                    "El RUT de EOP no está configurado o no es válido.");
            }

            if (!ValidadorRut.EsValido(rutReceptor))
            {
                errores.Add(
                    "RutReceptor",
                    "El RUT del cliente no es válido.");
            }

            // Validamos la extensión y el formato del PDF.
            string? errorPdf = ValidadorFormatoPdf.ObtenerError(
                nombrePdf,
                contenidoPdf);

            if (errorPdf == null && contenidoPdf != null)
            {
                // Comprobamos que el PDF se pueda abrir realmente
                // y tenga al menos una página.
                errorPdf = _validadorEstructuraPdf.ObtenerError(
                    contenidoPdf);
            }

            if (errorPdf != null)
            {
                errores.Add("PdfOriginal", errorPdf);
            }
            else if (nombrePdf != null &&
                     Path.GetFileName(nombrePdf.Replace('\\', '/')).Length > 250)
            {
                errores.Add(
                    "PdfOriginal",
                    "El nombre del archivo no puede superar los 250 caracteres.");
            }

            // No consultamos duplicados con datos inválidos.
            if (errores.Count > 0)
            {
                return errores;
            }

            string rutEmisorNormalizado =
                ValidadorRut.Normalizar(rutEmisor);

            string serieNormalizada =
                NormalizadorIdentificacionComprobante.Normalizar(serie);

            string numeroRealNormalizado =
                NormalizadorIdentificacionComprobante.Normalizar(numeroReal);

            bool existeComprobante =
                await _repositorioFacturasVenta.ExisteComprobanteActivoAsync(
                    rutEmisorNormalizado,
                    tipoComprobante!.Value,
                    serieNormalizada,
                    numeroRealNormalizado,
                    cancellationToken);

            if (existeComprobante)
            {
                errores.Add("NumeroReal", MensajeDuplicado);
            }

            return errores;
        }
    }
}