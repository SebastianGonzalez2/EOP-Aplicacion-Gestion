using System.ComponentModel.DataAnnotations;
using EOP.Gestion.Core.DTOs.Presupuestos;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Formulario del proyecto que nace de un presupuesto aprobado (US-027, RF-52).
    // Solo se puede completar el responsable y las fechas. El nombre, el cliente y el tipo no
    // están entre los datos que se reciben a propósito: salen siempre del presupuesto guardado.
    public class CrearProyectoDerivadoViewModel
    {
        [Display(Name = "Responsable")]
        [Required(ErrorMessage = "Seleccioná un responsable.")]
        public int? ResponsableId { get; set; }

        [Display(Name = "Fecha de inicio")]
        [Required(ErrorMessage = "Ingresá la fecha de inicio.")]
        public DateOnly? FechaInicio { get; set; }

        [Display(Name = "Fecha estimada de finalización")]
        [Required(ErrorMessage = "Ingresá la fecha estimada de finalización.")]
        public DateOnly? FechaEstimadaFinalizacion { get; set; }

        // Todo lo de abajo lo completa el servidor, nunca viene del formulario.
        [BindNever]
        [ValidateNever]
        public PresupuestoDetalleDto? Presupuesto { get; set; }

        [BindNever]
        [ValidateNever]
        public List<SelectListItem> Responsables { get; set; } = new();

        // Queda en true cuando el formulario se envió y no tiene errores.
        [BindNever]
        [ValidateNever]
        public bool DatosValidados { get; set; }
    }
}
