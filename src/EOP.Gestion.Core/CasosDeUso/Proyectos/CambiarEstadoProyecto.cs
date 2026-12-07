using EOP.Gestion.Core.CasosDeUso.Usuarios;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;

namespace EOP.Gestion.Core.CasosDeUso.Proyectos
{
    // US-030 / RF-51: un usuario autorizado cambia a mano el estado de un proyecto.
    // No hay reglas de transición: desde cualquier estado se puede pasar a cualquier otro.
    public class CambiarEstadoProyecto
    {
        private readonly IRepositorioProyectos _repositorioProyectos;
        private readonly VerificarUsuarioHabilitado _verificarUsuarioHabilitado;

        public CambiarEstadoProyecto(
            IRepositorioProyectos repositorioProyectos,
            VerificarUsuarioHabilitado verificarUsuarioHabilitado)
        {
            _repositorioProyectos = repositorioProyectos;
            _verificarUsuarioHabilitado = verificarUsuarioHabilitado;
        }

        // La ficha usa esto para saber si muestra el botón «Cambiar estado». Es solo para la
        // pantalla: EjecutarAsync vuelve a controlar el permiso cuando llega el pedido.
        public async Task<bool> PuedeCambiarEstadoAsync(
            int proyectoId, string? entraObjectId, CancellationToken cancellationToken = default)
        {
            Usuario? usuario = await _verificarUsuarioHabilitado.ObtenerUsuarioHabilitadoAsync(entraObjectId, cancellationToken);

            if (usuario == null)
            {
                return false;
            }

            Proyecto? proyecto = await _repositorioProyectos.ObtenerPorIdAsync(proyectoId, cancellationToken);

            if (proyecto == null)
            {
                return false;
            }

            return PermisosProyecto.PuedeCambiarEstado(proyecto, usuario);
        }

        public async Task<ResultadoCambiarEstadoProyecto> EjecutarAsync(
            int proyectoId,
            EstadoProyecto nuevoEstado,
            string? entraObjectId,
            CancellationToken cancellationToken = default)
        {
            // Un enum puede traer cualquier número, así que comprobamos que sea uno de los cinco.
            if (!Enum.IsDefined(nuevoEstado))
            {
                return ResultadoCambiarEstadoProyecto.EstadoInvalido;
            }

            // El usuario y su rol salen de la base, no de lo que mande el navegador.
            Usuario? usuario = await _verificarUsuarioHabilitado.ObtenerUsuarioHabilitadoAsync(entraObjectId, cancellationToken);

            if (usuario == null)
            {
                return ResultadoCambiarEstadoProyecto.SinAutorizacion;
            }

            Proyecto? proyecto = await _repositorioProyectos.ObtenerPorIdAsync(proyectoId, cancellationToken);

            if (proyecto == null)
            {
                return ResultadoCambiarEstadoProyecto.ProyectoNoEncontrado;
            }

            if (!PermisosProyecto.PuedeCambiarEstado(proyecto, usuario))
            {
                return ResultadoCambiarEstadoProyecto.SinAutorizacion;
            }

            if (proyecto.Estado == nuevoEstado)
            {
                return ResultadoCambiarEstadoProyecto.YaTeniaEseEstado;
            }

            // Le pasamos el Responsable con el que controlamos el permiso: si cambió en el medio,
            // no se guarda nada.
            bool seGuardo = await _repositorioProyectos.ActualizarEstadoAsync(
                proyecto.Id, proyecto.ResponsableId, nuevoEstado, cancellationToken);

            if (!seGuardo)
            {
                return ResultadoCambiarEstadoProyecto.ResponsableModificado;
            }

            return ResultadoCambiarEstadoProyecto.EstadoCambiado;
        }
    }
}
