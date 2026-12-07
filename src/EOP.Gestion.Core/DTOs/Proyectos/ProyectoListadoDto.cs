using EOP.Gestion.Core.Entidades.Proyectos;

namespace EOP.Gestion.Core.DTOs.Proyectos
{
    // Contiene los datos que muestra el listado general de proyectos.
    // RF-46 pide exactamente siete datos visibles, sin agregar otros.
    public class ProyectoListadoDto
    {
        // Identificador necesario para acceder a la ficha del proyecto.
        public int Id { get; set; }

        public string Codigo { get; set; } = string.Empty;

        public string Nombre { get; set; } = string.Empty;

        public string NombreCliente { get; set; } = string.Empty;

        public EstadoProyecto Estado { get; set; }

        public string NombreTipoProyecto { get; set; } = string.Empty;

        public string NombreResponsable { get; set; } = string.Empty;

        public DateOnly FechaInicio { get; set; }
    }
}