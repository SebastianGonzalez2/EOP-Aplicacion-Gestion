using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;

namespace EOP.Gestion.Core.DTOs.Facturacion
{
    // Una fila de los listados de facturas de la ficha del proyecto (US-036, RF-82).
    // Sirve tanto para las de venta como para las de compra.
    public class FacturaListadoDto
    {
        public int Id { get; set; }

        // FV-#### o FC-####.
        public string Codigo { get; set; } = string.Empty;

        public TipoComprobante TipoComprobante { get; set; }

        public string Serie { get; set; } = string.Empty;

        public string NumeroReal { get; set; } = string.Empty;

        public DateOnly FechaEmision { get; set; }

        // El cliente en las de venta y el proveedor en las de compra.
        public string NombreContraparte { get; set; } = string.Empty;

        // Importe y moneda originales, sin convertir.
        public decimal Importe { get; set; }

        public Moneda Moneda { get; set; }
    }
}
