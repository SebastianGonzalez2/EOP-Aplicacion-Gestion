using EOP.Gestion.Core.CasosDeUso.Usuarios;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;

namespace EOP.Gestion.Core.CasosDeUso.Proyectos
{
    // US-033 (RF-59 y RF-73): decide si el usuario de la sesión puede cargar documentos en un proyecto.
    public class AutorizarCargaDocumento
    {
        private readonly IRepositorioProyectos _repositorioProyectos;
        private readonly VerificarUsuarioHabilitado _verificarUsuarioHabilitado;

        public AutorizarCargaDocumento(
            IRepositorioProyectos repositorioProyectos,
            VerificarUsuarioHabilitado verificarUsuarioHabilitado)
        {
            _repositorioProyectos = repositorioProyectos;
            _verificarUsuarioHabilitado = verificarUsuarioHabilitado;
        }

        public async Task<bool> PuedeCargarAsync(
            int proyectoId, string? entraObjectId, CancellationToken cancellationToken = default)
        {
            Usuario? usuario = await ObtenerUsuarioAutorizadoAsync(proyectoId, entraObjectId, cancellationToken);

            return usuario != null;
        }

        // Devuelve el usuario si puede cargar documentos en el proyecto, o null si no puede.
        // Al guardar hace falta el usuario, y no solo un sí o no, para anotar quién subió el documento.
        public async Task<Usuario?> ObtenerUsuarioAutorizadoAsync(
            int proyectoId, string? entraObjectId, CancellationToken cancellationToken = default)
        {
            // El usuario y su rol salen de la base, no de lo que mande el navegador.
            Usuario? usuario = await _verificarUsuarioHabilitado.ObtenerUsuarioHabilitadoAsync(entraObjectId, cancellationToken);

            if (usuario == null)
            {
                return null;
            }

            Proyecto? proyecto = await _repositorioProyectos.ObtenerConParticipantesAsync(proyectoId, cancellationToken);

            if (proyecto == null)
            {
                return null;
            }

            if (!PermisosProyecto.PuedeCargarDocumentos(proyecto, usuario))
            {
                return null;
            }

            return usuario;
        }
    }
}
