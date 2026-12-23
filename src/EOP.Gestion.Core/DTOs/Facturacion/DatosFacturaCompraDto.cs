using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;

namespace EOP.Gestion.Core.DTOs.Facturacion
{
    // Lo que se necesita para registrar una factura de compra (US-068).
    // Los campos admiten null porque el usuario puede enviar el formulario incompleto.
    public class DatosFacturaCompraDto
    {
        // El proyecto sale de la ruta y el RUT de EOP de la configuración, no del formulario.
        public int ProyectoId { get; set; }

        public string? RutReceptor { get; set; }

        public int? ProveedorId { get; set; }

        public TipoComprobante? TipoComprobante { get; set; }

        public DateOnly? FechaEmision { get; set; }

        public string? Serie { get; set; }

        public string? NumeroReal { get; set; }

        public decimal? Importe { get; set; }

        public Moneda? Moneda { get; set; }

        public string? NombrePdf { get; set; }

        public Stream? ContenidoPdf { get; set; }
    }
}
