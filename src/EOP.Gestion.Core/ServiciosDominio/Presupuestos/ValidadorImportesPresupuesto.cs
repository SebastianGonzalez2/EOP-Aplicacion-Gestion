using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

// S3-T37: comprueba que los importes de un presupuesto se puedan calcular.
//
// No es un límite comercial de EOP. Un decimal de C# llega hasta unos 79.000 cuatrillones (29 cifras),
// y una cantidad y un precio que por separado entran en la base (18 cifras enteras cada uno) pueden
// dar un resultado mayor. Acá no se repite ninguna fórmula: se usan los mismos calculadores que la
// pantalla, que devuelven null cuando el número no entra.
public static class ValidadorImportesPresupuesto
{
    public const string MensajeDemasiadoGrandes =
        "Los importes son demasiado grandes para calcular el presupuesto. Revisá las cantidades, los importes y el margen.";

    // La cotización se conserva en una columna decimal(28,10). Estos son el menor y el mayor valor
    // que admite: cualquier cotización real está en el medio.
    public const decimal MenorCotizacionPosible = 0.0000000001m;
    public const decimal MayorCotizacionPosible = ValidadorPrecioUnitario.ValorMaximo;

    // Indica si se pueden calcular los subtotales, las sumas, el margen y los totales de esas filas.
    public static bool SePuedenCalcular(IReadOnlyList<FilaConceptoDto> filas, decimal? cotizacion)
    {
        return ObtenerProblemas(filas, cotizacion).Count == 0;
    }

    // Devuelve qué es lo que no se puede calcular (por ejemplo "fila 5", "tipo 1" o "margen"). Sirve
    // para saber si un cambio agrega un problema o solo conserva uno que ya estaba.
    // Sin cotización se comprueba todo lo que no necesita convertir monedas.
    public static List<string> ObtenerProblemas(IReadOnlyList<FilaConceptoDto> filas, decimal? cotizacion)
    {
        var problemas = new List<string>();

        foreach (FilaConceptoDto fila in filas)
        {
            if (fila.SubtotalFueraDeRango)
            {
                problemas.Add($"fila {fila.Id}");
            }
        }

        List<TipoBaseMargenDto> subtotales = AgrupadorSubtotalesPorTipo.Agrupar(filas);

        foreach (TipoBaseMargenDto subtotal in subtotales)
        {
            if (subtotal.FueraDeRango)
            {
                problemas.Add($"tipo {subtotal.TipoId}");
            }
        }

        var filasConMargen = new List<FilaConceptoDto>();

        foreach (FilaConceptoDto fila in filas)
        {
            if (fila.TipoId != TipoConcepto.MargenId || !fila.PorcentajeMargen.HasValue)
            {
                filasConMargen.Add(fila);
                continue;
            }

            if (!cotizacion.HasValue && LaBaseTieneDolares(fila, subtotales))
            {
                // Sin cotización no se puede saber cuánto da este margen.
                continue;
            }

            ImporteExacto? importeMargen = CalculadorMargen.CalcularExacto(
                subtotales, fila.TiposBaseMargen, fila.PorcentajeMargen.Value, cotizacion);

            if (importeMargen == null || !importeMargen.ADecimal().HasValue)
            {
                // Lo dejamos afuera de las sumas para revisar también los totales de lo demás.
                problemas.Add("margen");
                continue;
            }

            filasConMargen.Add(fila with
            {
                SubtotalMargen = importeMargen,
                Moneda = Moneda.UYU
            });
        }

        bool hayTotales;

        if (cotizacion.HasValue)
        {
            hayTotales = CalculadorTotales.CalcularExactos(filasConMargen, cotizacion).HasValue;
        }
        else
        {
            hayTotales = CalculadorTotales.SumarPorMoneda(filasConMargen).HasValue;
        }

        if (!hayTotales)
        {
            problemas.Add("totales");
        }

        return problemas;
    }

    private static bool LaBaseTieneDolares(FilaConceptoDto margen, List<TipoBaseMargenDto> subtotales)
    {
        foreach (TipoBaseMargenDto subtotal in subtotales)
        {
            if (margen.TiposBaseMargen.Contains(subtotal.TipoId) && !subtotal.SubtotalUSD.EsCero)
            {
                return true;
            }
        }

        return false;
    }
}
