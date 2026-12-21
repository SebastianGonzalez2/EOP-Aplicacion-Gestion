using System.ComponentModel.DataAnnotations;
using EOP.Gestion.Core.ServiciosDominio.Documentos;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Criterios de búsqueda y filtrado de la pestaña Documentos (US-034, RF-60).
    // Llegan en la URL. El que viene vacío es la opción «Todos» y no restringe nada.
    //
    // «TipoDocumento» no se llama «TipoDocumentoId» a propósito: ese nombre ya lo usa el formulario
    // de carga de la misma pestaña, y no queremos que un error de un filtro aparezca en el otro.
    public class FiltrosDocumentosViewModel
    {
        // El nombre de un archivo tiene hasta 255 caracteres, así que buscar algo más largo no tiene sentido.
        [StringLength(ValidadorArchivoDocumento.LargoMaximoDelNombre)]
        public string? Nombre { get; set; }

        public int? TipoDocumento { get; set; }

        // El día elegido, según la hora de Uruguay.
        public DateTime? FechaSubida { get; set; }

        // Sirve para distinguir «no hay documentos» de «ninguno cumple lo que se pidió».
        public bool HayCriterios
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Nombre))
                {
                    return true;
                }

                if (TipoDocumento.HasValue || FechaSubida.HasValue)
                {
                    return true;
                }

                return false;
            }
        }
    }
}
