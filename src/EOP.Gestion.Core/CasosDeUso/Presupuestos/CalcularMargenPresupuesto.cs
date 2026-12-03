using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

public class CalcularMargenPresupuesto
{
    private readonly IServicioCotizaciones _servicioCotizaciones;

    public CalcularMargenPresupuesto(IServicioCotizaciones servicioCotizaciones)
    {
        _servicioCotizaciones = servicioCotizaciones;
    }

    public async Task<(string? MensajeError, CotizacionUsd? Cotizacion)>
        EjecutarAsync(
            List<FilaConceptoDto> filas,
            CancellationToken cancellationToken = default,
            CotizacionUsd? cotizacionCompartida = null,
            bool cotizacionYaConsultada = false)
    {
        int indiceMargen = filas.FindIndex(fila => fila.TipoId == TipoConcepto.MargenId);

        // Si el presupuesto no tiene margen,
        // no tenemos nada que calcular.
        if (indiceMargen == -1)
        {
            return (null, null);
        }

        FilaConceptoDto margen = filas[indiceMargen];

        if (!margen.PorcentajeMargen.HasValue)
        {
            return ("El margen no tiene un porcentaje definido.", null);
        }

        // Agrupamos los subtotales utilizando los valores
        // actuales de los conceptos del presupuesto.
        var subtotales = AgrupadorSubtotalesPorTipo.Agrupar(filas);

        bool necesitaCotizacion = false;

        foreach (TipoBaseMargenDto tipo in subtotales)
        {
            if (margen.TiposBaseMargen.Contains(tipo.TipoId)
                && !tipo.SubtotalUSD.EsCero)
            {
                necesitaCotizacion = true;
                break;
            }
        }

        ImporteExacto? valorCotizacion = null;
        CotizacionUsd? cotizacionUtilizada = null;

        // Solo necesitamos consultar la cotización si existen
        // importes en dólares dentro de la base seleccionada.
        if (necesitaCotizacion)
        {
            try
            {
                CotizacionUsd? cotizacion = cotizacionCompartida;

                // Si ya intentamos obtener la cotización desde
                // el cálculo de los totales, no volvemos a consultar
                // el servicio durante la misma operación.
                if (cotizacion == null && !cotizacionYaConsultada)
                {
                    cotizacion = await _servicioCotizaciones
                        .ObtenerCotizacionVigenteAsync(cancellationToken);
                }

                if (cotizacion == null || cotizacion.Valor <= 0)
                {
                    filas[indiceMargen] = margen with
                    {
                        SubtotalMargen = null
                    };

                    return (
                        "No hay una cotización válida para calcular el margen.",
                        null);
                }

                // Conservamos también la cotización completa
                // para mostrar su valor y fecha de publicación.
                cotizacionUtilizada = cotizacion;
                valorCotizacion = cotizacion.ObtenerValorExacto();

                if (valorCotizacion == null)
                {
                    filas[indiceMargen] = margen with
                    {
                        SubtotalMargen = null
                    };

                    return (ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable, cotizacionUtilizada);
                }
            }
            catch (CotizacionNoDisponibleException excepcion)
            {
                filas[indiceMargen] = margen with
                {
                    SubtotalMargen = null
                };

                return (excepcion.Message, null);
            }
        }

        ImporteExacto? subtotalMargen = CalculadorMargen.CalcularExacto(
            subtotales,
            margen.TiposBaseMargen,
            margen.PorcentajeMargen.Value,
            valorCotizacion);

        // S3-T37: la cotización ya se comprobó arriba, así que si no hay importe
        // es porque el resultado es demasiado grande.
        if (subtotalMargen == null || !subtotalMargen.ADecimal().HasValue)
        {
            filas[indiceMargen] = margen with
            {
                SubtotalMargen = null
            };

            if (cotizacionUtilizada != null
                && ValidadorConfirmacionPresupuesto.ObtenerErrorDeCotizacion(cotizacionUtilizada) != null)
            {
                return (ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable, cotizacionUtilizada);
            }

            return (ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, null);
        }

        // Actualizamos únicamente la fila que representa el margen.
        // El resultado siempre se expresa en pesos uruguayos.
        filas[indiceMargen] = margen with
        {
            SubtotalMargen = subtotalMargen,
            Moneda = Moneda.UYU
        };

        return (null, cotizacionUtilizada);
    }
}