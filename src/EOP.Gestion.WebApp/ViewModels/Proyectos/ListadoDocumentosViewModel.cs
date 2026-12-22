using EOP.Gestion.Core.DTOs.Documentos;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Todo lo que necesita el listado de la pestaña Documentos (US-034).
    public class ListadoDocumentosViewModel
    {
        public int ProyectoId { get; set; }

        // Lo que eligió el usuario, para que siga puesto al mostrar los resultados.
        public FiltrosDocumentosViewModel Filtros { get; set; } = new FiltrosDocumentosViewModel();

        // Los tipos de documento fijos de la aplicación.
        public List<SelectListItem> TiposDocumento { get; set; } = new List<SelectListItem>();

        // Si algún criterio no es válido no se consulta: la pantalla lo explica en lugar de mostrar
        // documentos que no responden a lo que se pidió.
        public bool CriteriosValidos { get; set; } = true;

        public List<DocumentoListadoDto> Documentos { get; set; } = new List<DocumentoListadoDto>();
    }
}
