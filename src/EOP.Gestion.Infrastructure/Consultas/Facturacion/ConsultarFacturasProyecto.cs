using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Consultas.Facturacion
{
    // Obtiene las facturas que muestran las pestañas de la ficha de un proyecto (US-036, RF-82) y las
    // cantidades de su resumen (RF-55). Siempre son solo las del proyecto pedido y las que no están
    // eliminadas.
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
                from factura in FiltrarVentasActivas(proyectoId)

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
                from factura in FiltrarComprasActivas(proyectoId)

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

        public async Task<int> ContarVentasAsync(
            int proyectoId,
            CancellationToken cancellationToken = default)
        {
            return await FiltrarVentasActivas(proyectoId).CountAsync(cancellationToken);
        }

        public async Task<int> ContarComprasAsync(
            int proyectoId,
            CancellationToken cancellationToken = default)
        {
            return await FiltrarComprasActivas(proyectoId).CountAsync(cancellationToken);
        }

        // El listado y el contador parten del mismo filtro, así nunca muestran cosas distintas:
        // una factura eliminada lógicamente sale de los dos (RF-78).
        private IQueryable<FacturaVenta> FiltrarVentasActivas(int proyectoId)
        {
            return _context.FacturasVenta
                .AsNoTracking()
                .Where(factura => factura.ProyectoId == proyectoId && !factura.Eliminada);
        }

        private IQueryable<FacturaCompra> FiltrarComprasActivas(int proyectoId)
        {
            return _context.FacturasCompra
                .AsNoTracking()
                .Where(factura => factura.ProyectoId == proyectoId && !factura.Eliminada);
        }
    }
}
