namespace EOP.Gestion.Core.Interfaces.Facturacion
{
    // La baja lógica de las facturas (US-049). No hay ningún método que las borre de verdad.
    public interface IRepositorioEliminacionFacturas
    {
        // Los dos devuelven false si ese proyecto no tiene una factura activa con ese Id.
        Task<bool> MarcarVentaEliminadaAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default);

        Task<bool> MarcarCompraEliminadaAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default);
    }
}
