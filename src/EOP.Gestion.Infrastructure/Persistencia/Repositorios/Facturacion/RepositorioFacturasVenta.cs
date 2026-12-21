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

        public async Task<int> ObtenerSiguienteCorrelativoAsync(CancellationToken cancellationToken = default)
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
    }
}