using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;

namespace EOP.Gestion.Core.DTOs.Proyectos
{
    // Contiene los datos que muestra la ficha básica de un proyecto.
    public class ProyectoDetalleDto
    {
        public int Id { get; set; }

        public string Codigo { get; set; } = string.Empty;

        public string Nombre { get; set; } = string.Empty;

        public string NombreCliente { get; set; } = string.Empty;

        public string NombreTipoProyecto { get; set; } = string.Empty;

        public string NombreResponsable { get; set; } = string.Empty;

        public EstadoProyecto Estado { get; set; }

        // Está en UTC; la vista la pasa a hora de Uruguay.
        public DateTime FechaCreacion { get; set; }

        public DateOnly FechaInicio { get; set; }

        public DateOnly FechaEstimadaFinalizacion { get; set; }

        // Presupuesto asociado al proyecto, para poder abrirlo desde la ficha. Quedan en null si no
        // tiene ninguno.
        public int? PresupuestoId { get; set; }

        public string? CodigoPresupuesto { get; set; }

        // Medio con el que se envió el presupuesto asociado. Queda en null si el proyecto no tiene
        // presupuesto o si nunca se registró su envío.
        public MedioEnvioPresupuesto? MedioEnvio { get; set; }

        public List<string> NombresParticipantes { get; set; } = new();
    }
}
