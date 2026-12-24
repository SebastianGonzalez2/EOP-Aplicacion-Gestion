using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.Interfaces.Cotizaciones;

namespace EOP.Gestion.Tests.Compartido;

// Cotización histórica a medida de cada prueba. Por defecto, 40,5 publicada en la fecha pedida.
internal sealed class CotizacionesHistoricasFalsas : IServicioCotizaciones
{
    public Func<DateOnly, CotizacionUsd?> Responder { get; set; } = fecha => new CotizacionUsd(40.5m, fecha, fecha);

    public List<DateOnly> FechasConsultadas { get; } = [];

    public Task<CotizacionUsd?> ObtenerCotizacionHistoricaAsync(DateOnly fecha, CancellationToken cancellationToken = default)
    {
        FechasConsultadas.Add(fecha);
        return Task.FromResult(Responder(fecha));
    }

    public Task<CotizacionUsd?> ObtenerCotizacionVigenteAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Una factura usa la cotización de su fecha de emisión, no la vigente.");
}
