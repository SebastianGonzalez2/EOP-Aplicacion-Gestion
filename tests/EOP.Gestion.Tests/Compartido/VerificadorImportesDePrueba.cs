using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.Interfaces.Cotizaciones;

namespace EOP.Gestion.Tests.Compartido;

// Cotización fija (o ninguna) y la cantidad de veces que se consultó.
internal sealed class CotizacionesFijas(decimal? valor = 40m) : IServicioCotizaciones
{
    private static readonly DateOnly Fecha = new(2026, 12, 1);

    public int Consultas { get; private set; }

    public Task<CotizacionUsd?> ObtenerCotizacionVigenteAsync(CancellationToken cancellationToken = default)
    {
        Consultas++;
        return Task.FromResult(valor.HasValue ? new CotizacionUsd(valor.Value, Fecha, Fecha) : null);
    }

    public Task<CotizacionUsd?> ObtenerCotizacionHistoricaAsync(DateOnly fecha, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}

internal static class VerificadorImportesDePrueba
{
    public static VerificarImportesBorrador Crear(decimal? cotizacion = 40m) => new(new CotizacionesFijas(cotizacion));
}
