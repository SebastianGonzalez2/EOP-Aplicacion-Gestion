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

        public Task<Proyecto?> ObtenerPorIdAsync(int proyectoId, CancellationToken cancellationToken = default)
        {
            return _context.Proyectos
                .AsNoTracking()
                .SingleOrDefaultAsync(proyecto => proyecto.Id == proyectoId, cancellationToken);
        }

        public Task<Proyecto?> ObtenerConParticipantesAsync(int proyectoId, CancellationToken cancellationToken = default)
        {
            return _context.Proyectos
                .AsNoTracking()
                .Include(proyecto => proyecto.Participantes)
                .SingleOrDefaultAsync(proyecto => proyecto.Id == proyectoId, cancellationToken);
        }

        public async Task<bool> ActualizarEstadoAsync(
            int proyectoId,
            int responsableIdComprobado,
            EstadoProyecto nuevoEstado,
            CancellationToken cancellationToken = default)
        {
            // ExecuteUpdate manda un solo UPDATE que toca únicamente la columna Estado, así no
            // pisamos otros datos del proyecto. La condición del Responsable viaja en el mismo
            // UPDATE, por lo que no queda un hueco entre controlar y guardar.
            int filasModificadas = await _context.Proyectos
                .Where(proyecto => proyecto.Id == proyectoId && proyecto.ResponsableId == responsableIdComprobado)
                .ExecuteUpdateAsync(
                    cambios => cambios.SetProperty(proyecto => proyecto.Estado, nuevoEstado),
                    cancellationToken);

            return filasModificadas == 1;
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



        public async Task<bool> ActualizarDatosGeneralesAsync(
        int proyectoId,
        int responsableIdComprobado,
        string nombre,
        int tipoProyectoId,
        DateOnly fechaInicio,
        DateOnly fechaEstimadaFinalizacion,
        CancellationToken cancellationToken = default)
        {
            // Comprobamos que el responsable no haya cambiado desde que
            // se verificaron los permisos del usuario.
            int filasModificadas = await _context.Proyectos
                .Where(proyecto =>
                    proyecto.Id == proyectoId &&
                    proyecto.ResponsableId == responsableIdComprobado)
                .ExecuteUpdateAsync(
                    cambios => cambios
                        .SetProperty(proyecto => proyecto.Nombre, nombre)
                        .SetProperty(proyecto => proyecto.TipoProyectoId, tipoProyectoId)
                        .SetProperty(proyecto => proyecto.FechaInicio, fechaInicio)
                        .SetProperty(proyecto => proyecto.FechaEstimadaFinalizacion,
                            fechaEstimadaFinalizacion),
                    cancellationToken);

            return filasModificadas == 1;
        }

    }
}
