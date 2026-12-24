using EOP.Gestion.Core.DTOs.Facturacion;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Lo que muestra la pestaña «Facturas de venta» o «Facturas de compra» de la ficha.
    public class ListadoFacturasViewModel
    {
        public int ProyectoId { get; set; }

        // Dice cuál de las dos pestañas es, porque cambian los textos y a dónde lleva el alta.
        public bool SonDeVenta { get; set; }

        public List<FacturaListadoDto> Facturas { get; set; } = new List<FacturaListadoDto>();
    }
}
