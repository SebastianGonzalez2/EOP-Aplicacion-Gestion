using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.Interfaces.Proveedores;
using EOP.Gestion.Core.ServiciosDominio.Clientes;
using EOP.Gestion.Core.ServiciosDominio.Compartidos;
using EOP.Gestion.Core.ServiciosDominio.Facturacion;

namespace EOP.Gestion.Core.CasosDeUso.Facturacion
{
    // S5-T15 (US-068): controla los datos de una factura de compra antes de guardarla.
    // Devuelve los errores por campo; si no hay ninguno, la factura se puede registrar.
    public class ValidarFacturaCompra
    {
        public const string MensajeDuplicado =
            "Ya existe una factura de compra activa con ese comprobante.";

        private const int LargoMaximoNombrePdf = 250;

        private readonly IRepositorioFacturasCompra _repositorioFacturasCompra;
        private readonly IRepositorioProveedores _repositorioProveedores;
        private readonly IValidadorEstructuraPdf _validadorEstructuraPdf;

        public ValidarFacturaCompra(
            IRepositorioFacturasCompra repositorioFacturasCompra,
            IRepositorioProveedores repositorioProveedores,
            IValidadorEstructuraPdf validadorEstructuraPdf)
        {
            _repositorioFacturasCompra = repositorioFacturasCompra;
            _repositorioProveedores = repositorioProveedores;
            _validadorEstructuraPdf = validadorEstructuraPdf;
        }

        public async Task<Dictionary<string, string>> EjecutarAsync(
            int? proveedorId,
            TipoComprobante? tipoComprobante,
            DateOnly? fechaEmision,
            string? serie,
            string? numeroReal,
            decimal? importe,
            Moneda? moneda,
            string? rutReceptor,
            string? nombrePdf,
            Stream? contenidoPdf,
            CancellationToken cancellationToken = default)
        {
            // Los datos del comprobante tienen las mismas reglas que en una venta
            // (RF-077 y RF-104), por eso usamos el mismo validador.
            Dictionary<string, string> errores =
                ValidadorDatosFacturaVenta.Validar(
                    tipoComprobante,
                    fechaEmision,
                    serie,
                    numeroReal,
                    importe,
                    moneda);

            // En una compra, quien recibe la factura es EOP.
            if (!ValidadorRut.EsValido(rutReceptor))
            {
                errores.Add(
                    "RutReceptor",
                    "El RUT de EOP no está configurado o no es válido.");
            }

            // El RUT emisor sale del proveedor guardado, nunca del navegador.
            string? rutEmisor = null;

            if (!proveedorId.HasValue)
            {
                errores.Add("ProveedorId", "Seleccioná un proveedor.");
            }
            else
            {
                rutEmisor = await _repositorioProveedores.ObtenerRutPorIdAsync(
                    proveedorId.Value,
                    cancellationToken);

                if (rutEmisor == null)
                {
                    errores.Add(
                        "ProveedorId",
                        "El proveedor seleccionado no existe.");
                }
                else if (!ValidadorRut.EsValido(rutEmisor))
                {
                    errores.Add(
                        "ProveedorId",
                        "El RUT del proveedor seleccionado no es válido.");
                }
            }

            string? errorPdf = ObtenerErrorDelPdf(nombrePdf, contenidoPdf);

            if (errorPdf != null)
            {
                errores.Add("PdfOriginal", errorPdf);
            }

            // No consultamos duplicados con datos inválidos.
            if (errores.Count > 0)
            {
                return errores;
            }

            // Comparamos la clave fiscal normalizada: si no, el mismo comprobante
            // escrito con puntos o guiones pasaría como uno distinto.
            bool existeComprobante =
                await _repositorioFacturasCompra.ExisteComprobanteActivoAsync(
                    ValidadorRut.Normalizar(rutEmisor),
                    tipoComprobante!.Value,
                    NormalizadorIdentificacionComprobante.Normalizar(serie),
                    NormalizadorIdentificacionComprobante.Normalizar(numeroReal),
                    cancellationToken);

            if (existeComprobante)
            {
                errores.Add("NumeroReal", MensajeDuplicado);
            }

            return errores;
        }

        private string? ObtenerErrorDelPdf(string? nombrePdf, Stream? contenidoPdf)
        {
            // Primero la extensión y el formato general del archivo.
            string? error = ValidadorFormatoPdf.ObtenerError(nombrePdf, contenidoPdf);

            if (error != null)
            {
                return error;
            }

            // Después comprobamos que se pueda abrir y tenga al menos una página.
            if (contenidoPdf != null)
            {
                error = _validadorEstructuraPdf.ObtenerError(contenidoPdf);

                if (error != null)
                {
                    return error;
                }
            }

            // Algunos navegadores mandan la ruta completa: solo cuenta el nombre.
            if (nombrePdf != null)
            {
                string nombreSinRuta = Path.GetFileName(nombrePdf.Replace('\\', '/'));

                if (nombreSinRuta.Length > LargoMaximoNombrePdf)
                {
                    return "El nombre del archivo no puede superar los 250 caracteres.";
                }
            }

            return null;
        }
    }
}
