using EOP.Gestion.Core.Entidades.Facturacion;

namespace EOP.Gestion.Core.Interfaces.Facturacion
{
    public interface IRepositorioFacturasVenta
    {
        Task<int> ObtenerSiguienteCorrelativoAsync(
            CancellationToken cancellationToken = default);

        Task<bool> ExisteComprobanteActivoAsync(
            string rutEmisor,
            TipoComprobante tipoComprobante,
            string serie,
            string numeroReal,
            CancellationToken cancellationToken = default);

        // Permite comprobar si una factura quedó registrada
        // cuando ocurre una falla durante el guardado.
        Task<bool> ExisteCorrelativoAsync(
            int numeroCorrelativo,
            CancellationToken cancellationToken = default);

        // Trae la factura solo si está activa y es de ese proyecto (RF-83). Si no, devuelve null.
        Task<FacturaVenta?> ObtenerActivaDelProyectoAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default);

        // Devuelve false si ya existe otra factura activa
        // con la misma identificación fiscal.
        Task<bool> AgregarAsync(
            FacturaVenta factura,
            CancellationToken cancellationToken = default);
    }
}