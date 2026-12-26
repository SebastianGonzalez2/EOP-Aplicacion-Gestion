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

        public async Task<int> ObtenerSiguienteCorrelativoAsync(
            CancellationToken cancellationToken = default)
        {
            // El número lo entrega una secuencia de SQL Server, así dos personas que guardan a la
            // vez no reciben el mismo. Si después falla el guardado, ese número se saltea.
            // Usamos ToListAsync porque SQL Server no permite NEXT VALUE FOR en una subconsulta.
            List<int> resultado = await _context.Database.SqlQueryRaw<int>(
                    "SELECT NEXT VALUE FOR [" +
                    EopDbContext.NombreSecuenciaFacturasCompra +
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

        public async Task<bool> ExisteCorrelativoAsync(
            int numeroCorrelativo,
            CancellationToken cancellationToken = default)
        {
            return await _context.FacturasCompra
                .AsNoTracking()
                .AnyAsync(
                    factura => factura.NumeroCorrelativo == numeroCorrelativo,
                    cancellationToken);
        }

        public async Task<FacturaCompra?> ObtenerActivaDelProyectoAsync(
            int proyectoId,
            int facturaId,
            CancellationToken cancellationToken = default)
        {
            // Exigimos el proyecto y que siga activa: así nadie llega a la factura de otro
            // proyecto, ni a una eliminada, cambiando el Id a mano.
            return await _context.FacturasCompra
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    factura => factura.Id == facturaId
                        && factura.ProyectoId == proyectoId
                        && !factura.Eliminada,
                    cancellationToken);
        }

        public async Task<bool> AgregarAsync(
            FacturaCompra factura,
            CancellationToken cancellationToken = default)
        {
            _context.FacturasCompra.Add(factura);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);

                return true;
            }
            catch (DbUpdateException excepcion) when (IndicesUnicos.RepitioElIndice(excepcion, IndicesUnicos.FacturasCompraComprobanteActivo))
            {
                // Dos personas registraron el mismo comprobante a la vez y la otra llegó primero.
                // Sacamos la factura rechazada del contexto para que no se intente guardar de nuevo.
                _context.ChangeTracker.Clear();

                return false;
            }
        }
    }
}
