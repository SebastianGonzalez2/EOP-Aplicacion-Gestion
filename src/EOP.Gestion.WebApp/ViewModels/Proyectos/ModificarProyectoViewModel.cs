using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    public class ModificarProyectoViewModel
    {
        // Estos datos los carga el servidor.
        // No permitimos que el usuario los modifique desde el formulario.
        [BindNever]
        [ValidateNever]
        public int Id { get; set; }

        [BindNever]
        [ValidateNever]
        public string Codigo { get; set; } = string.Empty;

        [BindNever]
        [ValidateNever]
        public string NombreCliente { get; set; } = string.Empty;

        [BindNever]
        [ValidateNever]
        public string NombreResponsable { get; set; } = string.Empty;

        [Display(Name = "Nombre del proyecto")]
        [Required(ErrorMessage = "El nombre del proyecto es obligatorio.")]
        [StringLength(200, ErrorMessage = "El nombre no puede superar los 200 caracteres.")]
        public string Nombre { get; set; } = string.Empty;

        [Display(Name = "Tipo de proyecto")]
        [Required(ErrorMessage = "Seleccioná un tipo de proyecto.")]
        public int? TipoProyectoId { get; set; }

        [Display(Name = "Fecha de inicio")]
        [Required(ErrorMessage = "Ingresá la fecha de inicio.")]
        public DateOnly? FechaInicio { get; set; }

        [Display(Name = "Fecha estimada de finalización")]
        [Required(ErrorMessage = "Ingresá la fecha estimada de finalización.")]
        public DateOnly? FechaEstimadaFinalizacion { get; set; }

        // Los tipos de proyecto los carga el servidor para mostrar
        // únicamente las opciones existentes en el sistema.
        [BindNever]
        [ValidateNever]
        public List<SelectListItem> TiposProyecto { get; set; } = new();
    }
}