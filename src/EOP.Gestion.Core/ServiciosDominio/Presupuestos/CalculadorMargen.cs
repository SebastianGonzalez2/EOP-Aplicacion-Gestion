using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

public static class CalculadorMargen
{
    // Devuelve null si falta la cotización o si el resultado es demasiado grande (S3-T37).
    public static decimal? Calcular(IReadOnlyCollection<TipoBaseMargenDto> subtotalesPorTipo,IReadOnlyCollection<int> tiposSeleccionados,decimal porcentaje,decimal? cotizacion)
    {
        return CalcularExacto(subtotalesPorTipo, tiposSeleccionados, porcentaje, cotizacion)?.ADecimal();
    }

    // S3-T37: el margen con todos sus decimales. Es el que se suma en los totales.
    // Devuelve null si falta la cotización o si la base no se pudo calcular.
    public static ImporteExacto? CalcularExacto(IReadOnlyCollection<TipoBaseMargenDto> subtotalesPorTipo,IReadOnlyCollection<int> tiposSeleccionados,decimal porcentaje,decimal? cotizacion)
    {
        ImporteExacto? cotizacionExacta = null;
        if (cotizacion.HasValue)
        {
            cotizacionExacta = cotizacion.Value;
        }

        return CalcularExacto(subtotalesPorTipo, tiposSeleccionados, porcentaje, cotizacionExacta);
    }

    // S3-T37 (tercera auditoría): variante que acepta la cotización como ImporteExacto para no
    // calcular con un valor redondeado cuando la respuesta JSON supera la precisión de decimal.
    public static ImporteExacto? CalcularExacto(IReadOnlyCollection<TipoBaseMargenDto> subtotalesPorTipo,IReadOnlyCollection<int> tiposSeleccionados,decimal porcentaje,ImporteExacto? cotizacion)
    {
        ImporteExacto subtotalUYU = ImporteExacto.Cero;
        ImporteExacto subtotalUSD = ImporteExacto.Cero;

        // Recorremos únicamente los tipos de concepto
        // que el usuario seleccionó como base del margen.
        foreach (TipoBaseMargenDto tipo in subtotalesPorTipo)
        {
            if (!tiposSeleccionados.Contains(tipo.TipoId))
            {
                continue;
            }

            if (tipo.FueraDeRango)
            {
                return null;
            }

            subtotalUYU += tipo.SubtotalUYU;
            subtotalUSD += tipo.SubtotalUSD;
        }

        ImporteExacto baseEnUYU = subtotalUYU;

        // Si tenemos importes en dólares, necesitamos
        // una cotización válida para convertirlos a pesos.
        if (!subtotalUSD.EsCero)
        {
            if (cotizacion == null || !cotizacion.EsPositivo)
            {
                return null;
            }

            baseEnUYU += subtotalUSD * cotizacion;
        }

        // Aplicamos el porcentaje sobre la base en pesos.
        // No redondeamos para conservar la precisión.
        // S3-T37: con ImporteExacto el orden ya no importa: no se desborda ni se redondea ningún paso.
        return baseEnUYU * porcentaje / 100m;
    }
}