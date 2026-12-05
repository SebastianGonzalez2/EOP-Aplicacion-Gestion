using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Consultas.Proyectos
{
    // Obtiene los proyectos para el listado general (US-025).
    public class ConsultarProyectos
    {
        private readonly EopDbContext _context;

        public ConsultarProyectos(EopDbContext context)
        {
            _context = context;
        }

        // Devuelve todos los proyectos registrados, en cualquier estado, porque todos tienen que
        // seguir disponibles para consulta (RF-46). Los más recientes aparecen primero.
        public async Task<List<ProyectoListadoDto>> EjecutarAsync(CancellationToken cancellationToken = default)
        {
            // El proyecto guarda solo los Id, así que lo cruzamos con las otras tablas para traer
            // los nombres. Todo sale en una sola consulta, sin ir a la base una vez por proyecto.
            // No filtramos por activos: un cliente o usuario inactivado sigue figurando en sus proyectos.
            // AsNoTracking porque el listado solo muestra información.
            var consulta =
                from proyecto in _context.Proyectos.AsNoTracking()

                join cliente in _context.Clientes.AsNoTracking()
                    on proyecto.ClienteId equals cliente.Id

                join tipoProyecto in _context.TiposProyecto.AsNoTracking()
                    on proyecto.TipoProyectoId equals tipoProyecto.Id

                join responsable in _context.Usuarios.AsNoTracking()
                    on proyecto.ResponsableId equals responsable.Id

                // Si dos proyectos se crearon en el mismo instante, desempatamos por Id
                // para que el orden sea siempre el mismo.
                orderby proyecto.FechaCreacion descending, proyecto.Id descending

                select new ProyectoListadoDto
                {
                    Codigo = proyecto.Codigo,
                    Nombre = proyecto.Nombre,
                    NombreCliente = cliente.Nombre,
                    Estado = proyecto.Estado,
                    NombreTipoProyecto = tipoProyecto.Nombre,
                    NombreResponsable = responsable.NombreCompleto,
                    FechaInicio = proyecto.FechaInicio
                };

            return await consulta.ToListAsync(cancellationToken);
        }
    }
}
