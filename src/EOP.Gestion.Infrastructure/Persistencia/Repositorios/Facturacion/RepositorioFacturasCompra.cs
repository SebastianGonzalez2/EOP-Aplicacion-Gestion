using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Interfaces.Facturacion;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Persistencia.Repositorios.Facturacion
{
    public class RepositorioFacturasCompra : IRepositorioFacturasCompra
    {
        private readonly EopDbContext _context;

        public RepositorioFacturasCompra(EopDbContext context)
        {
            _context = context;
        }

        public async Task<bool> ExisteComprobanteActivoAsync(
            string rutEmisor,
            TipoComprobante tipoComprobante,
            string serie,
            string numeroReal,
            CancellationToken cancellationToken = default)
        {
            // Buscamos en las facturas de compra activas de todos los proyectos.
            // Usamos el RUT guardado en la factura y no el actual del proveedor,
            // porque el comprobante conserva el que tenía al registrarse.
            return await _context.FacturasCompra
                .AsNoTracking()
                .AnyAsync(
                    factura =>
                        !factura.Eliminada &&
                        factura.RutEmisor == rutEmisor &&
                        factura.TipoComprobante == tipoComprobante &&
                        factura.Serie == serie &&
                        factura.NumeroReal == numeroReal,
                    cancellationToken);
        }
    }
}
