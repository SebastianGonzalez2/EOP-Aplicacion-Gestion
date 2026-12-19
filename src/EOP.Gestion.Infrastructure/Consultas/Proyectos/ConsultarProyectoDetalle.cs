using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Consultas.Proyectos
{
    // Obtiene los datos de la ficha básica de un proyecto.
    public class ConsultarProyectoDetalle
    {
        private readonly EopDbContext _context;

        public ConsultarProyectoDetalle(EopDbContext context)
        {
            _context = context;
        }

        // Devuelve null si no existe un proyecto con ese Id.
        public async Task<ProyectoDetalleDto?> EjecutarAsync(int proyectoId, CancellationToken cancellationToken = default)
        {
            // AsNoTracking porque la ficha solo muestra información.
            Proyecto? proyecto = await _context.Proyectos
                .AsNoTracking()
                .Include(p => p.Participantes)
                .FirstOrDefaultAsync(p => p.Id == proyectoId, cancellationToken);

            if (proyecto == null)
            {
                return null;
            }

            // El proyecto guarda solo los Id, así que buscamos los nombres para mostrarlos.
            // No filtramos por activos: un cliente o usuario inactivado sigue figurando en sus proyectos.
            var cliente = await _context.Clientes
                .AsNoTracking()
                .SingleAsync(c => c.Id == proyecto.ClienteId, cancellationToken);

            var tipoProyecto = await _context.TiposProyecto
                .AsNoTracking()
                .SingleAsync(t => t.Id == proyecto.TipoProyectoId, cancellationToken);

            var responsable = await _context.Usuarios
                .AsNoTracking()
                .SingleAsync(u => u.Id == proyecto.ResponsableId, cancellationToken);

            List<int> idsParticipantes = proyecto.Participantes
                .Select(participante => participante.UsuarioId)
                .ToList();

            List<string> nombresParticipantes = await _context.Usuarios
                .AsNoTracking()
                .Where(u => idsParticipantes.Contains(u.Id))
                .OrderBy(u => u.NombreCompleto)
                .Select(u => u.NombreCompleto)
                .ToListAsync(cancellationToken);

            // El medio de envío no se guarda en el proyecto: sale de su presupuesto (RF-54).
            // Un proyecto tiene como máximo un presupuesto. Si no tiene, esto queda en null, y si
            // nunca se registró el envío, su medio también.
            var presupuesto = await _context.Presupuestos
                .AsNoTracking()
                .Where(p => p.ProyectoId == proyectoId)
                .Select(p => new { p.Id, p.Codigo, p.MedioEnvio })
                .SingleOrDefaultAsync(cancellationToken);

            return new ProyectoDetalleDto
            {
                Id = proyecto.Id,
                Codigo = proyecto.Codigo,
                Nombre = proyecto.Nombre,
                NombreCliente = cliente.Nombre,
                NombreTipoProyecto = tipoProyecto.Nombre,
                NombreResponsable = responsable.NombreCompleto,
                Estado = proyecto.Estado,
                FechaCreacion = proyecto.FechaCreacion,
                FechaInicio = proyecto.FechaInicio,
                FechaEstimadaFinalizacion = proyecto.FechaEstimadaFinalizacion,
                NombresParticipantes = nombresParticipantes,
                PresupuestoId = presupuesto?.Id,
                CodigoPresupuesto = presupuesto?.Codigo,
                MedioEnvio = presupuesto?.MedioEnvio
            };
        }
    }
}
