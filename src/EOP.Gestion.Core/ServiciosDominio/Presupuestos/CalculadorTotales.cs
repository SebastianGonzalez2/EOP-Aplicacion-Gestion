using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

public static class CalculadorTotales
{
    public static (decimal? TotalUYU, decimal? TotalUSD) Calcular(IReadOnlyList<FilaConceptoDto> filas,decimal? cotizacion)
    {
        decimal subtotalUYU = 0m;
        decimal subtotalUSD = 0m;

        // Necesitamos una cotización válida para calcular
        // los totales generales en ambas monedas.
        if (!cotizacion.HasValue || cotizacion.Value <= 0)
        {
            return (null, null);
        }

        foreach (FilaConceptoDto fila in filas)
        {
            decimal? subtotal = fila.Subtotal;

            // Si existe un margen que todavía no pudo calcularse,
            // no podemos presentar los totales como definitivos.
            if (fila.TipoId == TipoConcepto.MargenId
                && !subtotal.HasValue)
            {
                return (null, null);
            }

            // Los conceptos incompletos todavía no aportan
            // un importe al presupuesto.
            if (!subtotal.HasValue || !fila.Moneda.HasValue)
            {
                continue;
            }

            // Sumamos los subtotales por separado,
            // respetando la moneda original de cada concepto.
            if (fila.Moneda.Value == Moneda.UYU)
            {
                subtotalUYU += subtotal.Value;
            }
            else if (fila.Moneda.Value == Moneda.USD)
            {
                subtotalUSD += subtotal.Value;
            }
        }

        // Convertimos utilizando una única cotización
        // y sin redondear los cálculos intermedios.
        decimal totalUYU = subtotalUYU+ (subtotalUSD * cotizacion.Value);

        decimal totalUSD = subtotalUSD+ (subtotalUYU / cotizacion.Value);

        // Redondeamos únicamente los resultados finales
        // a dos decimales, según RF-29.
        totalUYU = Math.Round(totalUYU, 2, MidpointRounding.AwayFromZero);

        totalUSD = Math.Round(totalUSD, 2, MidpointRounding.AwayFromZero);

        return (totalUYU, totalUSD);
    }
}