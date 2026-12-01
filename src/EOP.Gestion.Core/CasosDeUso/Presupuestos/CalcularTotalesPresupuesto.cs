using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

public class CalcularTotalesPresupuesto
{
    private readonly IServicioCotizaciones _servicioCotizaciones;
    private readonly CalcularMargenPresupuesto _calcularMargen;

    public CalcularTotalesPresupuesto(
        IServicioCotizaciones servicioCotizaciones,
        CalcularMargenPresupuesto calcularMargen)
    {
        _servicioCotizaciones = servicioCotizaciones;
        _calcularMargen = calcularMargen;
    }

    public async Task<(
        decimal? TotalUYU,
        decimal? TotalUSD,
        string? MensajeError,
        CotizacionUsd? Cotizacion)> EjecutarAsync(
            List<FilaConceptoDto> filas,
            CancellationToken cancellationToken = default)
    {
        CotizacionUsd? cotizacion = null;
        string? mensajeError = null;

        // Consultamos una única cotización para utilizarla
        // tanto en el margen como en los totales generales.
        try
        {
            cotizacion = await _servicioCotizaciones
                .ObtenerCotizacionVigenteAsync(cancellationToken);
        }
        catch (CotizacionNoDisponibleException excepcion)
        {
            mensajeError = excepcion.Message;
        }

        // Comprobamos que la cotización obtenida sea válida.
        if (cotizacion == null || cotizacion.Valor <= 0)
        {
            cotizacion = null;

            if (mensajeError == null)
            {
                mensajeError =
                    "No hay una cotización válida para calcular los totales.";
            }
        }

        // Primero calculamos el margen porque su subtotal
        // debe formar parte del total general en UYU.
        // Aunque no tengamos cotización, podemos calcularlo
        // si su base contiene únicamente pesos uruguayos.
        var resultadoMargen = await _calcularMargen.EjecutarAsync(
            filas,
            cancellationToken,
            cotizacion,
            cotizacionYaConsultada: true);

        // Sin una cotización válida no podemos mostrar
        // los totales convertidos como definitivos.
        // Recién retornamos después de intentar calcular el margen.
        if (cotizacion == null)
        {
            return (null, null, mensajeError, null);
        }

        if (resultadoMargen.MensajeError != null)
        {
            return (
                null,
                null,
                resultadoMargen.MensajeError,
                cotizacion);
        }

        // Una vez calculado el margen, podemos sumar
        // todos los conceptos y obtener ambos totales.
        var totales = CalculadorTotales.Calcular(
            filas,
            cotizacion.Valor);

        return (
            totales.TotalUYU,
            totales.TotalUSD,
            null,
            cotizacion);
    }
}