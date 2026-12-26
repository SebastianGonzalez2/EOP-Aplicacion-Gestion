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

        public async Task<bool> ExisteCorrelativoAsync(
            int numeroCorrelativo,
            CancellationToken cancellationToken = default)
        {
            return await _context.FacturasVenta
                .AsNoTracking()
                .AnyAsync(
                    factura =>
                        factura.NumeroCorrelativo == numeroCorrelativo,
                    cancellationToken);
        }

        public async Task<FacturaVenta?> ObtenerActivaDelProyectoAsync(
            int proyectoId,
            int facturaId,
            CancellationToken cancellationToken = default)
        {
            // Exigimos el proyecto y que siga activa: así nadie llega a la factura de otro
            // proyecto, ni a una eliminada, cambiando el Id a mano.
            return await _context.FacturasVenta
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    factura => factura.Id == facturaId
                        && factura.ProyectoId == proyectoId
                        && !factura.Eliminada,
                    cancellationToken);
        }

        public async Task<bool> AgregarAsync(
            FacturaVenta factura,
            CancellationToken cancellationToken = default)
        {
            _context.FacturasVenta.Add(factura);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);

                return true;
            }
            catch (DbUpdateException excepcion)
                when (IndicesUnicos.RepitioElIndice(
                    excepcion,
                    IndicesUnicos.FacturasVentaComprobanteActivo))
            {
                // Dos usuarios pueden intentar registrar el mismo
                // comprobante al mismo tiempo.
                // El índice único de SQL Server evita que se guarden ambos.

                // Quitamos la factura rechazada del seguimiento de EF
                // para que no se vuelva a intentar guardar.
                _context.Entry(factura).State = EntityState.Detached;

                return false;
            }
        }
    }
}