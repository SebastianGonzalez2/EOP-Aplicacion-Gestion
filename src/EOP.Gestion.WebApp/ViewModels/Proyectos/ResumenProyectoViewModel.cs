using EOP.Gestion.Core.DTOs.Proyectos;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Lo que muestra el resumen general de la ficha (US-028, RF-55): los datos del proyecto y
    // cuántas cosas activas tiene. Los participantes ya vienen en los datos del proyecto.
    public class ResumenProyectoViewModel
    {
        public ProyectoDetalleDto Proyecto { get; set; } = new ProyectoDetalleDto();

        public int CantidadDocumentos { get; set; }

        // Las ventas y las compras se cuentan por separado, sin un total combinado.
        public int CantidadFacturasDeVenta { get; set; }

        public int CantidadFacturasDeCompra { get; set; }
    }
}
