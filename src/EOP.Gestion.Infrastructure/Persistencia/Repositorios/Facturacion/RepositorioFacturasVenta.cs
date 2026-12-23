using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Interfaces.Facturacion;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Persistencia.Repositorios.Facturacion
{
    public class RepositorioFacturasVenta : IRepositorioFacturasVenta
    {
        private readonly EopDbContext _context;

        public RepositorioFacturasVenta(EopDbContext context)
        {
            _context = context;
        }

        public async Task<int> ObtenerSiguienteCorrelativoAsync(
            CancellationToken cancellationToken = default)
        {
            // SQL Server entrega el siguiente número de la secuencia.
            // Así dos usuarios no reciben el mismo correlativo.
            List<int> resultado = await _context.Database.SqlQueryRaw<int>(
                    "SELECT NEXT VALUE FOR [" +
                    EopDbContext.NombreSecuenciaFacturasVenta +
                    "] AS [Value]")
                .ToListAsync(cancellationToken);

            return resultado.Single();
        }

        public async Task<bool> ExisteComprobanteActivoAsync(
            string rutEmisor,
            TipoComprobante tipoComprobante,
            string serie,
            string numeroReal,
            CancellationToken cancellationToken = default)
        {
            // Buscamos en todas las facturas de venta activas,
            // independientemente del proyecto o cliente.
            // Los identificadores llegan previamente normalizados.
            return await _context.FacturasVenta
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