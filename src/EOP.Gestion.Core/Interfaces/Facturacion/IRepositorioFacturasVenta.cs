namespace EOP.Gestion.Core.Interfaces.Facturacion
{
    public interface IRepositorioFacturasVenta
    {
        Task<int> ObtenerSiguienteCorrelativoAsync(CancellationToken cancellationToken = default);
    }
}