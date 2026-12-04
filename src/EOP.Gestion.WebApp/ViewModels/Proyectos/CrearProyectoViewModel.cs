using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Datos que se cargan en el formulario de alta manual de un proyecto (US-026, RF-48).
    // No están el código ni el estado a propósito: los pone el sistema y el usuario no los elige.
    public class CrearProyectoViewModel
    {
        [Display(Name = "Nombre del proyecto")]
        [Required(ErrorMessage = "El nombre del proyecto es obligatorio.")]
        [StringLength(200, ErrorMessage = "El nombre no puede superar los 200 caracteres.")]
        public string Nombre { get; set; } = string.Empty;

        // Los Id y las fechas son anulables para poder distinguir "no completó el campo"
        // de un valor cualquiera, y así mostrar el mensaje de obligatorio.
        [Display(Name = "Cliente")]
        [Required(ErrorMessage = "Seleccioná un cliente.")]
        public int? ClienteId { get; set; }

        [Display(Name = "Tipo de proyecto")]
        [Required(ErrorMessage = "Seleccioná un tipo de proyecto.")]
        public int? TipoProyectoId { get; set; }

        [Display(Name = "Responsable")]
        [Required(ErrorMessage = "Seleccioná un responsable.")]
        public int? ResponsableId { get; set; }

        [Display(Name = "Fecha de inicio")]
        [Required(ErrorMessage = "Ingresá la fecha de inicio.")]
        public DateOnly? FechaInicio { get; set; }

        [Display(Name = "Fecha estimada de finalización")]
        [Required(ErrorMessage = "Ingresá la fecha estimada de finalización.")]
        public DateOnly? FechaEstimadaFinalizacion { get; set; }

        // Opciones de los desplegables. Las carga siempre el servidor, nunca vienen del formulario.
        [BindNever]
        [ValidateNever]
        public List<SelectListItem> Clientes { get; set; } = new();

        [BindNever]
        [ValidateNever]
        public List<SelectListItem> TiposProyecto { get; set; } = new();

        [BindNever]
        [ValidateNever]
        public List<SelectListItem> Responsables { get; set; } = new();
    }
}
