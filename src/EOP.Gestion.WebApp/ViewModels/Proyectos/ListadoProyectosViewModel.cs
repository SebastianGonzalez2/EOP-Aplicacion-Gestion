using EOP.Gestion.Core.DTOs.Proyectos;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Todo lo que necesita la pantalla del listado de proyectos (US-025).
    public class ListadoProyectosViewModel
    {
        // Lo que eligió el usuario, para que siga puesto al mostrar los resultados.
        public FiltrosProyectosViewModel Filtros { get; set; } = new FiltrosProyectosViewModel();

        public List<SelectListItem> Clientes { get; set; } = new List<SelectListItem>();

        public List<SelectListItem> Estados { get; set; } = new List<SelectListItem>();

        public List<SelectListItem> TiposProyecto { get; set; } = new List<SelectListItem>();

        public List<SelectListItem> Responsables { get; set; } = new List<SelectListItem>();

        public List<ProyectoListadoDto> Proyectos { get; set; } = new List<ProyectoListadoDto>();
    }
}
