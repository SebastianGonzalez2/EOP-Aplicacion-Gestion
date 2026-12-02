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

    public async Task<ResultadoCalculoTotales> EjecutarAsync(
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
            return new ResultadoCalculoTotales(null, null, mensajeError, null);
        }

        if (resultadoMargen.MensajeError != null)
        {
            return new ResultadoCalculoTotales(
                null,
                null,
                resultadoMargen.MensajeError,
                cotizacion);
        }

        // Una vez calculado el margen, podemos sumar
        // todos los conceptos y obtener ambos totales exactos.
        ImporteExacto? valorCotizacion = cotizacion.ObtenerValorExacto();

        if (valorCotizacion == null)
        {
            return new ResultadoCalculoTotales(
                null,
                null,
                ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable,
                cotizacion);
        }

        (ImporteExacto TotalUYU, ImporteExacto TotalUSD)? totales = CalculadorTotales.CalcularExactos(
            filas,
            valorCotizacion);

        // S3-T37: con cotización y margen calculado, si no hay totales comprobamos si el problema
        // vino solo de una cotización extrema no guardable (por ejemplo 10^-28) o de los importes.
        if (!totales.HasValue)
        {
            string? errorCotizacion = ValidadorConfirmacionPresupuesto.ObtenerErrorDeCotizacion(cotizacion);

            if (errorCotizacion != null && ValidadorImportesPresupuesto.SePuedenCalcular(filas, null))
            {
                return new ResultadoCalculoTotales(
                    null,
                    null,
                    errorCotizacion,
                    cotizacion);
            }

            return new ResultadoCalculoTotales(
                null,
                null,
                ValidadorImportesPresupuesto.MensajeDemasiadoGrandes,
                cotizacion);
        }

        return new ResultadoCalculoTotales(
            totales.Value.TotalUYU,
            totales.Value.TotalUSD,
            null,
            cotizacion);
    }
}

// S3-T37 (tercera auditoría): conserva los totales exactos para mostrarlos sin pérdida silenciosa
// de precisión, y expone también los decimales redondeados cuando ambos entran exactos en decimal.
public sealed record ResultadoCalculoTotales(
    ImporteExacto? TotalUYUExacto,
    ImporteExacto? TotalUSDExacto,
    string? MensajeError,
    CotizacionUsd? Cotizacion)
{
    public decimal? TotalUYU
    {
        get
        {
            if (TotalUYUExacto == null || TotalUSDExacto == null)
            {
                return null;
            }

            decimal? uyu = TotalUYUExacto.Redondear(2);
            decimal? usd = TotalUSDExacto.Redondear(2);

            if (!uyu.HasValue || !usd.HasValue)
            {
                return null;
            }

            return uyu;
        }
    }

    public decimal? TotalUSD
    {
        get
        {
            if (TotalUYUExacto == null || TotalUSDExacto == null)
            {
                return null;
            }

            decimal? uyu = TotalUYUExacto.Redondear(2);
            decimal? usd = TotalUSDExacto.Redondear(2);

            if (!uyu.HasValue || !usd.HasValue)
            {
                return null;
            }

            return usd;
        }
    }
}