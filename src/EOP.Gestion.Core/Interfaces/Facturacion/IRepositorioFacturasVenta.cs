using EOP.Gestion.Core.Entidades.Facturacion;

namespace EOP.Gestion.Core.Interfaces.Facturacion
{
    public interface IRepositorioFacturasVenta
    {
        Task<int> ObtenerSiguienteCorrelativoAsync(CancellationToken cancellationToken = default);

        Task<bool> ExisteComprobanteActivoAsync(string rutEmisor,TipoComprobante tipoComprobante,string serie, string numeroReal,CancellationToken cancellationToken = default);
    }
}