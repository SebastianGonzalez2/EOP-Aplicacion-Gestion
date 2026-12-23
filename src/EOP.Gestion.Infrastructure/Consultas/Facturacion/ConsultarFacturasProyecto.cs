using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Consultas.Facturacion
{
    // Obtiene las facturas que muestran las pestañas de la ficha de un proyecto (US-036, RF-82).
    // Siempre son solo las del proyecto pedido y las que no están eliminadas.
    public class ConsultarFacturasProyecto
    {
        private readonly EopDbContext _context;

        public ConsultarFacturasProyecto(EopDbContext context)
        {
            _context = context;
        }

        public async Task<List<FacturaListadoDto>> ObtenerVentasAsync(
            int proyectoId,
            CancellationToken cancellationToken = default)
        {
            // La factura guarda solo el Id del cliente: lo cruzamos para traer el nombre.
            // No filtramos por activos, un cliente inactivado sigue figurando en sus facturas.
            var consulta =
                from factura in _context.FacturasVenta.AsNoTracking()
                where factura.ProyectoId == proyectoId && !factura.Eliminada

                join cliente in _context.Clientes.AsNoTracking()
                    on factura.ClienteId equals cliente.Id

                // Las más nuevas primero. Con la misma fecha, la que se registró después.
                orderby factura.FechaEmision descending, factura.NumeroCorrelativo descending

                select new FacturaListadoDto
                {
                    Id = factura.Id,
                    Codigo = factura.Codigo,
                    TipoComprobante = factura.TipoComprobante,
                    Serie = factura.Serie,
                    NumeroReal = factura.NumeroReal,
                    FechaEmision = factura.FechaEmision,
                    NombreContraparte = cliente.Nombre,
                    Importe = factura.Importe,
                    Moneda = factura.Moneda
                };

            return await consulta.ToListAsync(cancellationToken);
        }

        public async Task<List<FacturaListadoDto>> ObtenerComprasAsync(
            int proyectoId,
            CancellationToken cancellationToken = default)
        {
            var consulta =
                from factura in _context.FacturasCompra.AsNoTracking()
                where factura.ProyectoId == proyectoId && !factura.Eliminada

                join proveedor in _context.Proveedores.AsNoTracking()
                    on factura.ProveedorId equals proveedor.Id

                orderby factura.FechaEmision descending, factura.NumeroCorrelativo descending

                select new FacturaListadoDto
                {
                    Id = factura.Id,
                    Codigo = factura.Codigo,
                    TipoComprobante = factura.TipoComprobante,
                    Serie = factura.Serie,
                    NumeroReal = factura.NumeroReal,
                    FechaEmision = factura.FechaEmision,
                    NombreContraparte = proveedor.Nombre,
                    Importe = factura.Importe,
                    Moneda = factura.Moneda
                };

            return await consulta.ToListAsync(cancellationToken);
        }
    }
}
