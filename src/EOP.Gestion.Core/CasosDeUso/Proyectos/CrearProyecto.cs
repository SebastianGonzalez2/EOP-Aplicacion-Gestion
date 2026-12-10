using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Interfaces.Proyectos;

namespace EOP.Gestion.Core.CasosDeUso.Proyectos
{
    // La acción completa de "crear un proyecto manualmente" (US-026, RF-48): valida los datos
    // y, si está todo bien, completa lo que pone el sistema y lo guarda.
    // Las dos primeras cosas las hace PrepararProyectoNuevo, porque también las va a necesitar
    // la creación a partir de un presupuesto aprobado (US-027). Acá solo se decide guardar.
    public class CrearProyecto
    {
        private readonly PrepararProyectoNuevo _prepararProyectoNuevo;

        private readonly IRepositorioProyectos _repositorioProyectos;

        public CrearProyecto(
            PrepararProyectoNuevo prepararProyectoNuevo,
            IRepositorioProyectos repositorioProyectos)
        {
            _prepararProyectoNuevo = prepararProyectoNuevo;
            _repositorioProyectos = repositorioProyectos;
        }

        // Devuelve la lista de errores para el usuario. Vacía quiere decir que el proyecto
        // se guardó, y en ese caso el proyecto recibido ya queda con su Id y su código.
        public async Task<List<ErrorProyectoDto>> EjecutarAsync(Proyecto proyecto, CancellationToken cancellationToken = default)
        {
            List<ErrorProyectoDto> errores = await _prepararProyectoNuevo.EjecutarAsync(proyecto, cancellationToken);

            if (errores.Count > 0)
            {
                return errores;
            }

            // El repositorio genera el código y guarda el proyecto junto con su participante.
            await _repositorioProyectos.AgregarConCodigoAsignadoAsync(proyecto, cancellationToken);

            return errores;
        }
    }
}
