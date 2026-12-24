using EOP.Gestion.Core.Interfaces.Facturacion;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Persistencia.Repositorios.Facturacion
{
    // Marca facturas como eliminadas (US-049). ExecuteUpdate manda un solo UPDATE que toca
    // únicamente la columna Eliminada, así los datos históricos y la referencia al PDF quedan igual.
    //
    // La condición de que siga activa va en el mismo UPDATE: si dos personas eliminan la misma
    // factura a la vez, solo una recibe true. Ahí también se exige que sea del proyecto pedido,
    // así nadie puede eliminar la factura de otro proyecto cambiando el Id a mano.
    public class RepositorioEliminacionFacturas : IRepositorioEliminacionFacturas
    {
        private readonly EopDbContext _context;

        public RepositorioEliminacionFacturas(EopDbContext context)
        {
            _context = context;
        }

        public async Task<bool> MarcarVentaEliminadaAsync(
            int proyectoId,
            int facturaId,
            CancellationToken cancellationToken = default)
        {
            int filasModificadas = await _context.FacturasVenta
                .Where(factura => factura.Id == facturaId
                    && factura.ProyectoId == proyectoId
                    && !factura.Eliminada)
                .ExecuteUpdateAsync(
                    cambios => cambios.SetProperty(factura => factura.Eliminada, true),
                    cancellationToken);

            return filasModificadas == 1;
        }

        public async Task<bool> MarcarCompraEliminadaAsync(
            int proyectoId,
            int facturaId,
            CancellationToken cancellationToken = default)
        {
            int filasModificadas = await _context.FacturasCompra
                .Where(factura => factura.Id == facturaId
                    && factura.ProyectoId == proyectoId
                    && !factura.Eliminada)
                .ExecuteUpdateAsync(
                    cambios => cambios.SetProperty(factura => factura.Eliminada, true),
                    cancellationToken);

            return filasModificadas == 1;
        }
    }
}
