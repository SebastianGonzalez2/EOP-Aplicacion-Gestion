using EOP.Gestion.Core.CasosDeUso.Usuarios;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Facturacion;

namespace EOP.Gestion.Core.CasosDeUso.Facturacion
{
    // S5-T19 (US-049, RF-78): elimina una factura de forma lógica. El registro queda en la base,
    // solo que deja de contar como activo.
    //
    // El PDF original también se conserva: por eso esta clase ni siquiera recibe el servicio
    // de almacenamiento.
    public class EliminarFactura
    {
        private readonly IRepositorioEliminacionFacturas _repositorioEliminacion;
        private readonly VerificarUsuarioHabilitado _verificarUsuarioHabilitado;

        public EliminarFactura(
            IRepositorioEliminacionFacturas repositorioEliminacion,
            VerificarUsuarioHabilitado verificarUsuarioHabilitado)
        {
            _repositorioEliminacion = repositorioEliminacion;
            _verificarUsuarioHabilitado = verificarUsuarioHabilitado;
        }

        // Las ventas y las compras están en tablas distintas y sus Id se pueden repetir. Con un
        // método para cada una no hay forma de eliminar la equivocada por confundir la categoría.
        public async Task<ResultadoEliminarFactura> EliminarVentaAsync(
            int proyectoId,
            int facturaId,
            string? entraObjectId,
            CancellationToken cancellationToken = default)
        {
            if (!await PuedeEliminarAsync(entraObjectId, cancellationToken))
            {
                return ResultadoEliminarFactura.SinAutorizacion;
            }

            bool seElimino = await _repositorioEliminacion.MarcarVentaEliminadaAsync(
                proyectoId, facturaId, cancellationToken);

            return ObtenerResultado(seElimino);
        }

        public async Task<ResultadoEliminarFactura> EliminarCompraAsync(
            int proyectoId,
            int facturaId,
            string? entraObjectId,
            CancellationToken cancellationToken = default)
        {
            if (!await PuedeEliminarAsync(entraObjectId, cancellationToken))
            {
                return ResultadoEliminarFactura.SinAutorizacion;
            }

            bool seElimino = await _repositorioEliminacion.MarcarCompraEliminadaAsync(
                proyectoId, facturaId, cancellationToken);

            return ObtenerResultado(seElimino);
        }

        // Solo Supervisor y Administrador eliminan facturas (RF-73). El rol sale de la base,
        // no de lo que mande el navegador.
        private async Task<bool> PuedeEliminarAsync(string? entraObjectId, CancellationToken cancellationToken)
        {
            Usuario? usuario = await _verificarUsuarioHabilitado.ObtenerUsuarioHabilitadoAsync(
                entraObjectId, cancellationToken);

            if (usuario == null)
            {
                return false;
            }

            return usuario.Rol == RolUsuario.Supervisor || usuario.Rol == RolUsuario.Administrador;
        }

        private static ResultadoEliminarFactura ObtenerResultado(bool seElimino)
        {
            if (seElimino)
            {
                return ResultadoEliminarFactura.Eliminada;
            }

            return ResultadoEliminarFactura.FacturaNoEncontrada;
        }
    }
}
