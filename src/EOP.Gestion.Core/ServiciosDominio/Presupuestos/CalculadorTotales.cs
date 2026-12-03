using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

public static class CalculadorTotales
{
    // Devuelve (null, null) si falta la cotización, si falta calcular el margen, si algún importe
    // es demasiado grande o si alguno de los totales redondeados a 2 decimales no entra exacto en
    // un decimal de C# (S3-T37).
    public static (decimal? TotalUYU, decimal? TotalUSD) Calcular(IReadOnlyList<FilaConceptoDto> filas,decimal? cotizacion)
    {
        (ImporteExacto TotalUYU, ImporteExacto TotalUSD)? totalesExactos = CalcularExactos(filas, cotizacion);

        if (!totalesExactos.HasValue)
        {
            return (null, null);
        }

        // Redondeamos únicamente los resultados finales
        // a dos decimales, según RF-29.
        decimal? totalUYURedondeado = totalesExactos.Value.TotalUYU.Redondear(2);
        decimal? totalUSDRedondeado = totalesExactos.Value.TotalUSD.Redondear(2);

        // S3-T37: si uno de los dos no entra exacto con dos decimales en un decimal, no devolvemos
        // ninguno alterado.
        if (!totalUYURedondeado.HasValue || !totalUSDRedondeado.HasValue)
        {
            return (null, null);
        }

        return (totalUYURedondeado, totalUSDRedondeado);
    }

    // S3-T37 (tercera auditoría): devuelve los totales sin pasar por decimal, para poder presentarlos
    // exactamente redondeados a dos decimales incluso cuando superan lo que decimal puede guardar con
    // escala 2 (por ejemplo UYU 10^27 + 0,01). Devuelve null si falta la cotización, si falta el
    // margen o si el total supera el rango mostrable de un decimal (~7,9 × 10^28).
    public static (ImporteExacto TotalUYU, ImporteExacto TotalUSD)? CalcularExactos(
        IReadOnlyList<FilaConceptoDto> filas, decimal? cotizacion)
    {
        if (!cotizacion.HasValue || cotizacion.Value <= 0)
        {
            return null;
        }

        return CalcularExactos(filas, (ImporteExacto)cotizacion.Value);
    }

    public static (ImporteExacto TotalUYU, ImporteExacto TotalUSD)? CalcularExactos(
        IReadOnlyList<FilaConceptoDto> filas, ImporteExacto? cotizacion)
    {
        // Necesitamos una cotización válida para calcular
        // los totales generales en ambas monedas.
        if (cotizacion == null || !cotizacion.EsPositivo)
        {
            return null;
        }

        (ImporteExacto UYU, ImporteExacto USD)? subtotales = Sumar(filas);

        if (!subtotales.HasValue)
        {
            return null;
        }

        ImporteExacto subtotalUYU = subtotales.Value.UYU;
        ImporteExacto subtotalUSD = subtotales.Value.USD;

        // Convertimos utilizando una única cotización
        // y sin redondear los cálculos intermedios.
        ImporteExacto totalUYU = subtotalUYU + (subtotalUSD * cotizacion);

        ImporteExacto totalUSD = subtotalUSD + (subtotalUYU / cotizacion);

        // S3-T37: si uno de los dos supera el rango representable (~7,9 × 10^28), no mostramos ninguno.
        if (!totalUYU.ADecimal().HasValue || !totalUSD.ADecimal().HasValue)
        {
            return null;
        }

        return (totalUYU, totalUSD);
    }

    // Suma los subtotales de cada moneda, sin convertir. Devuelve null si falta calcular el margen o
    // si la suma es demasiado grande (S3-T37).
    public static (decimal UYU, decimal USD)? SumarPorMoneda(IReadOnlyList<FilaConceptoDto> filas)
    {
        (ImporteExacto UYU, ImporteExacto USD)? subtotales = Sumar(filas);

        decimal? sumaUYU = subtotales?.UYU.ADecimal();
        decimal? sumaUSD = subtotales?.USD.ADecimal();

        if (!sumaUYU.HasValue || !sumaUSD.HasValue)
        {
            return null;
        }

        return (sumaUYU.Value, sumaUSD.Value);
    }

    private static (ImporteExacto UYU, ImporteExacto USD)? Sumar(IReadOnlyList<FilaConceptoDto> filas)
    {
        ImporteExacto subtotalUYU = ImporteExacto.Cero;
        ImporteExacto subtotalUSD = ImporteExacto.Cero;

        foreach (FilaConceptoDto fila in filas)
        {
            ImporteExacto? subtotal = fila.SubtotalExacto;

            // Si existe un margen que todavía no pudo calcularse,
            // no podemos presentar los totales como definitivos.
            if (fila.TipoId == TipoConcepto.MargenId
                && subtotal == null)
            {
                return null;
            }

            // S3-T37: un subtotal que no se pudo calcular no se puede dejar afuera
            // como si el concepto estuviera incompleto: el total quedaría mal.
            if (fila.SubtotalFueraDeRango)
            {
                return null;
            }

            // Los conceptos incompletos todavía no aportan
            // un importe al presupuesto.
            if (subtotal == null || !fila.Moneda.HasValue)
            {
                continue;
            }

            // Sumamos los subtotales por separado,
            // respetando la moneda original de cada concepto.
            if (fila.Moneda.Value == Moneda.UYU)
            {
                subtotalUYU += subtotal;
            }
            else if (fila.Moneda.Value == Moneda.USD)
            {
                subtotalUSD += subtotal;
            }
        }

        return (subtotalUYU, subtotalUSD);
    }
}