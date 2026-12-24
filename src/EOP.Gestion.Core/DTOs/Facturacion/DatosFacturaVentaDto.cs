using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;

namespace EOP.Gestion.Core.DTOs.Facturacion
{
    public class DatosFacturaVentaDto
    {
        // Estos datos los obtiene el servidor.
        public int ProyectoId { get; set; }

        public int ClienteId { get; set; }

        public string? RutEmisor { get; set; }

        public string? RutReceptor { get; set; }

        // Estos datos los ingresa el usuario en el formulario.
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