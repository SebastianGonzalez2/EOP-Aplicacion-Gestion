using EOP.Gestion.Core.Entidades.Facturacion;

namespace EOP.Gestion.Core.Interfaces.Facturacion
{
    public interface IRepositorioFacturasCompra
    {
        // El próximo número para el código FC-####. Nunca devuelve dos veces el mismo.
        Task<int> ObtenerSiguienteCorrelativoAsync(CancellationToken cancellationToken = default);

        // Recibe el RUT, la serie y el número ya normalizados, que es como quedan guardados.
        Task<bool> ExisteComprobanteActivoAsync(
            string rutEmisor,
            TipoComprobante tipoComprobante,
            string serie,
            string numeroReal,
            CancellationToken cancellationToken = default);

        // Dice si la factura con ese correlativo quedó guardada. Sirve para salir de la duda
        // cuando la base falló justo al guardar.
        Task<bool> ExisteCorrelativoAsync(int numeroCorrelativo, CancellationToken cancellationToken = default);

        // Trae la factura solo si está activa y es de ese proyecto (RF-83). Si no, devuelve null.
        Task<FacturaCompra?> ObtenerActivaDelProyectoAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default);

        // Devuelve false si ya hay una factura de compra activa con el mismo comprobante.
        Task<bool> AgregarAsync(FacturaCompra factura, CancellationToken cancellationToken = default);
    }
}
