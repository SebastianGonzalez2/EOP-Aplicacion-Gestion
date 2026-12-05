using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Proyectos;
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
        // La búsqueda por nombre y los filtros (RF-47) son opcionales: el que no se informa no
        // restringe nada, y si se informan varios el proyecto tiene que cumplirlos todos.
        public async Task<List<ProyectoListadoDto>> EjecutarAsync(
            string? nombre = null,
            int? clienteId = null,
            EstadoProyecto? estado = null,
            int? tipoProyectoId = null,
            int? responsableId = null,
            CancellationToken cancellationToken = default)
        {
            // Arrancamos con todos los proyectos y vamos agregando condiciones. Todavía no se
            // consulta la base: EF Core arma un solo SELECT con todos los WHERE recién al final.
            // AsNoTracking porque el listado solo muestra información.
            IQueryable<Proyecto> proyectosFiltrados = _context.Proyectos.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(nombre))
            {
                // Sirve tanto el nombre completo como una parte. Las mayúsculas las resuelve
                // la intercalación de SQL Server, que no las distingue.
                string nombreBuscado = nombre.Trim();

                proyectosFiltrados = proyectosFiltrados.Where(proyecto => proyecto.Nombre.Contains(nombreBuscado));
            }

            if (clienteId.HasValue)
            {
                proyectosFiltrados = proyectosFiltrados.Where(proyecto => proyecto.ClienteId == clienteId.Value);
            }

            if (estado.HasValue)
            {
                proyectosFiltrados = proyectosFiltrados.Where(proyecto => proyecto.Estado == estado.Value);
            }

            if (tipoProyectoId.HasValue)
            {
                proyectosFiltrados = proyectosFiltrados.Where(proyecto => proyecto.TipoProyectoId == tipoProyectoId.Value);
            }

            if (responsableId.HasValue)
            {
                proyectosFiltrados = proyectosFiltrados.Where(proyecto => proyecto.ResponsableId == responsableId.Value);
            }

            // El proyecto guarda solo los Id, así que lo cruzamos con las otras tablas para traer
            // los nombres. Todo sale en una sola consulta, sin ir a la base una vez por proyecto.
            // No filtramos por activos: un cliente o usuario inactivado sigue figurando en sus proyectos.
            // AsNoTracking porque el listado solo muestra información.
            var consulta =
                from proyecto in proyectosFiltrados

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
