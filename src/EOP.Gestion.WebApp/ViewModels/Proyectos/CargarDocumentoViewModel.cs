using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Lo que se elige en la pestaña Documentos de la ficha para cargar un archivo (US-033, RF-59).
    public class CargarDocumentoViewModel
    {
        // Anulable para distinguir "no eligió nada" de un número cualquiera.
        [Display(Name = "Tipo de documento")]
        [Required(ErrorMessage = "Seleccioná un tipo de documento.")]
        public int? TipoDocumentoId { get; set; }

        [Display(Name = "Archivo")]
        [Required(ErrorMessage = "Seleccioná un archivo.")]
        public IFormFile? Archivo { get; set; }

        // El proyecto sale de la ruta y las opciones las carga el servidor: nada de esto viene del formulario.
        [BindNever]
        public int ProyectoId { get; set; }

        [BindNever]
        [ValidateNever]
        public List<SelectListItem> TiposDocumento { get; set; } = new();
    }
}
