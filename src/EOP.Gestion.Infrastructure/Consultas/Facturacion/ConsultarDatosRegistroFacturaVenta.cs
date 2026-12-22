using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Consultas.Facturacion
{
    public class ConsultarDatosRegistroFacturaVenta
    {
        private readonly EopDbContext _context;

        public ConsultarDatosRegistroFacturaVenta(EopDbContext context)
        {
            _context = context;
        }

        public async Task<DatosRegistroFacturaVentaDto?> EjecutarAsync(int proyectoId,CancellationToken cancellationToken = default)
        {
            // Buscamos el proyecto y el cliente que tiene asociado.
            // El usuario no puede seleccionar otro cliente.
            var consulta =
                from proyecto in _context.Proyectos.AsNoTracking()
                join cliente in _context.Clientes.AsNoTracking()
                    on proyecto.ClienteId equals cliente.Id
                where proyecto.Id == proyectoId
                select new DatosRegistroFacturaVentaDto
                {
                    ProyectoId = proyecto.Id,
                    NombreProyecto = proyecto.Nombre,
                    ClienteId = cliente.Id,
                    NombreCliente = cliente.Nombre,
                    RutReceptor = cliente.Rut
                };

            return await consulta.SingleOrDefaultAsync(cancellationToken);
        }
    }
}