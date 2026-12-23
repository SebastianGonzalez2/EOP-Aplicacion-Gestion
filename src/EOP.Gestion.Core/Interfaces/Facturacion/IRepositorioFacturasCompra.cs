using EOP.Gestion.Core.Entidades.Facturacion;

namespace EOP.Gestion.Core.Interfaces.Facturacion
{
    public interface IRepositorioFacturasCompra
    {
        // Recibe el RUT, la serie y el número ya normalizados, que es como quedan guardados.
        Task<bool> ExisteComprobanteActivoAsync(
            string rutEmisor,
            TipoComprobante tipoComprobante,
            string serie,
            string numeroReal,
            CancellationToken cancellationToken = default);
    }
}
