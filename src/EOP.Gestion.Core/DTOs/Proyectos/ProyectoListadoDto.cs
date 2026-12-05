using EOP.Gestion.Core.Entidades.Proyectos;

namespace EOP.Gestion.Core.DTOs.Proyectos
{
    // Contiene solamente los datos que muestra el listado general de proyectos.
    // RF-46 pide exactamente estos siete, sin agregar otros.
    public class ProyectoListadoDto
    {
        public string Codigo { get; set; } = string.Empty;

        public string Nombre { get; set; } = string.Empty;

        public string NombreCliente { get; set; } = string.Empty;

        public EstadoProyecto Estado { get; set; }

        public string NombreTipoProyecto { get; set; } = string.Empty;

        public string NombreResponsable { get; set; } = string.Empty;

        public DateOnly FechaInicio { get; set; }
    }
}
