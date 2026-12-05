using System.ComponentModel.DataAnnotations;
using EOP.Gestion.Core.Entidades.Proyectos;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Criterios de búsqueda y filtrado del listado de proyectos (US-025, RF-47).
    // Llegan en la URL. El que viene vacío es la opción «Todos» y no restringe nada.
    public class FiltrosProyectosViewModel
    {
        // El nombre de un proyecto tiene hasta 200 caracteres, así que buscar algo más largo no tiene sentido.
        [StringLength(200)]
        public string? Nombre { get; set; }

        public int? ClienteId { get; set; }

        public EstadoProyecto? Estado { get; set; }

        public int? TipoProyectoId { get; set; }

        public int? ResponsableId { get; set; }

        // Sirve para distinguir «no hay proyectos» de «ninguno cumple lo que se pidió».
        public bool HayCriterios
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Nombre))
                {
                    return true;
                }

                if (ClienteId.HasValue || Estado.HasValue)
                {
                    return true;
                }

                if (TipoProyectoId.HasValue || ResponsableId.HasValue)
                {
                    return true;
                }

                return false;
            }
        }
    }
}
