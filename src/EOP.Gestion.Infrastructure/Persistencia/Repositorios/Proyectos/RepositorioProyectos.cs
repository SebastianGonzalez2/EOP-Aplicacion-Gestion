using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Persistencia.Repositorios.Proyectos
{
    public class RepositorioProyectos : IRepositorioProyectos
    {
        private readonly EopDbContext _context;

        public RepositorioProyectos(EopDbContext context)
        {
            _context = context;
        }

        public async Task AgregarConCodigoAsignadoAsync(Proyecto proyecto, CancellationToken cancellationToken = default)
        {
            // El correlativo lo entrega la base con una secuencia, igual que en los presupuestos:
            // así dos personas creando un proyecto a la vez nunca reciben el mismo número.
            int correlativo = await ObtenerSiguienteCorrelativoAsync(cancellationToken);

            proyecto.NumeroCorrelativo = correlativo;
            // FechaCreacion está en UTC; el generador la pasa a hora de Uruguay para el AAAAMMDD.
            proyecto.Codigo = GeneradorCodigoProyecto.GenerarDesdeFechaUtc(
                proyecto.FechaCreacion,
                proyecto.Nombre,
                correlativo);

            // Add marca como nuevos el proyecto y también sus participantes. SaveChanges guarda
            // todo dentro de una misma transacción: o entra completo o no entra nada.
            _context.Proyectos.Add(proyecto);
            await _context.SaveChangesAsync(cancellationToken);
        }

        // Si el guardado falla después de pedir el número, ese número se pierde (una secuencia no
        // se deshace). Los requerimientos no piden una numeración sin saltos, y nunca se repite.
        private async Task<int> ObtenerSiguienteCorrelativoAsync(CancellationToken cancellationToken)
        {
            // Usamos ToListAsync y no SingleAsync porque SingleAsync haría que EF envolviera la
            // consulta en otra, y SQL Server no permite NEXT VALUE FOR dentro de una subconsulta.
            List<int> resultado = await _context.Database
                .SqlQueryRaw<int>("SELECT NEXT VALUE FOR [" + EopDbContext.NombreSecuenciaProyectos + "] AS [Value]")
                .ToListAsync(cancellationToken);

            return resultado.Single();
        }
    }
}
