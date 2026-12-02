using System.Globalization;
using System.Numerics;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// Segunda auditoría de S3-T37 (RF-29): las cuentas no redondean ni desbordan en el medio; solo se redondea el
// resultado final.
public class PrecisionEconomicaTests
{
    // ----- ImporteExacto -----

    [Theory]
    [InlineData("0.005", "0.01")]
    [InlineData("-0.005", "-0.01")]
    [InlineData("0.0049999999999999999999999999", "0.00")]
    [InlineData("-0.0049999999999999999999999999", "0.00")]
    [InlineData("0.0050000000000000000000000001", "0.01")]
    [InlineData("2.675", "2.68")]
    [InlineData("2.665", "2.67")]
    [InlineData("0", "0.00")]
    public void Redondear_UsaElRedondeoHabitual(string valor, string esperado) =>
        Assert.Equal(Decimal(esperado), ((ImporteExacto)Decimal(valor)).Redondear(2));

    [Fact]
    public void Redondear_NoRedondeaDosVeces()
    {
        // 0,005 − 10^-35: en un decimal no entra y pasaría a 0,005.
        ImporteExacto casi = (ImporteExacto)0.005m + (ImporteExacto)(-0.0000000001m) * 0.0000000001m * 0.000000000000001m;

        Assert.Equal(0.005m, casi.ADecimal());
        Assert.Equal(0.00m, casi.Redondear(2));
        Assert.Equal(0.00m, (casi * -1m).Redondear(2));
        Assert.Equal(-0.01m, ((ImporteExacto)(-0.005m)).Redondear(2));
    }

    [Theory]
    [InlineData("79228162514264337593543950335")]
    [InlineData("-79228162514264337593543950335")]
    [InlineData("0.0000000000000000000000000001")]
    [InlineData("7.9228162514264337593543950335")]
    [InlineData("-123.4500")]
    public void ConvertirDesdeYHaciaDecimal_NoCambiaElValor(string valor) =>
        Assert.Equal(Decimal(valor), ((ImporteExacto)Decimal(valor)).ADecimal());

    [Fact]
    public void ADecimal_QueNoEntra_EsNull_YEnElMedioSePuedePasar()
    {
        ImporteExacto maximo = decimal.MaxValue;

        Assert.Null((maximo + 1m).ADecimal());
        Assert.Null((maximo * maximo).ADecimal());
        Assert.Equal(decimal.MaxValue, (maximo * maximo / maximo).ADecimal());
        Assert.Throws<DivideByZeroException>(() => maximo / 0m);
        Assert.Equal(-2.5m, ((ImporteExacto)5m / -2m).ADecimal());
    }

    // ----- Margen y totales -----

    // Cotización y margen del escenario de Codex. El total exacto queda 5 × 10^-35 por debajo de medio centésimo.
    [Theory]
    [InlineData("147961694395884.0119721843", "-592193.5948322121")]
    [InlineData("95923388791768.0239443686", "-383918.3946143949")]
    [InlineData("19425415938260.1795827645", "-77747.1919328592")]
    public void TotalUnPocoMenorQueMedioCentesimo_NoSeRedondeaHaciaArriba(string precio, string compensacion)
    {
        Assert.Equal(0.00m, Total(0.0000000001m, Decimal(precio), Decimal(compensacion)));
        Assert.Equal(0.00m, Total(-0.0000000001m, Decimal(precio), -Decimal(compensacion)));

        // Con una diezmilmillonésima más ya pasa el medio centésimo.
        Assert.Equal(0.01m, Total(0.0000000001m, Decimal(precio), Decimal(compensacion) + 0.0000000001m));
        Assert.Equal(-0.01m, Total(-0.0000000001m, Decimal(precio), -Decimal(compensacion) - 0.0000000001m));

        static decimal? Total(decimal cantidad, decimal precio, decimal compensacion)
        {
            List<FilaConceptoDto> filas = [Material(cantidad, precio, Moneda.USD), ManoDeObra(compensacion)];
            return CalculadorTotales.Calcular([.. filas, Margen(filas, 0.0586m, 40.0000000025m)], 40.0000000025m).TotalUYU;
        }
    }

    [Fact]
    public void Margen_ConPasosIntermediosQueNoEntranEnDecimal_SeCalculaIgual()
    {
        // La base convertida es 4 × 10^29 (no entra) y el margen 4 × 10^28 (entra).
        var tipo = new TipoBaseMargenDto { TipoId = TipoConcepto.MaterialId, SubtotalUSD = 1e28m };

        Assert.Equal(4e28m, CalculadorMargen.Calcular([tipo], [TipoConcepto.MaterialId], 10m, 40m));
    }

    [Fact]
    public void ImporteQueCompensaAOtro_NoDependeDelOrdenDeLasFilas()
    {
        FilaConceptoDto grande = Material(100_000_000_000_000_000m, 500_000_000_000m, Moneda.UYU);
        FilaConceptoDto negativo = Material(-100_000_000_000_000_000m, 500_000_000_000m, Moneda.UYU);

        Assert.Equal(500_000_000_000m * 100_000_000_000_000_000m, CalculadorTotales.Calcular([grande, grande, negativo], 1m).TotalUYU);
        Assert.Equal(500_000_000_000m * 100_000_000_000_000_000m, CalculadorTotales.Calcular([negativo, grande, grande], 1m).TotalUYU);
        Assert.False(AgrupadorSubtotalesPorTipo.Agrupar([grande, grande, negativo]).Single().FueraDeRango);
    }

    // Compara con una cuenta hecha aparte, solo con enteros, en muchos presupuestos al azar (la semilla es fija).
    [Fact]
    public void TotalesAlAzar_CoincidenConUnaCuentaHechaSoloConEnteros()
    {
        var azar = new Random(37);
        decimal AlAzar(int cifras) => EnteroAlAzar(azar, cifras) / 10_000_000_000m;

        for (int i = 0; i < 3000; i++)
        {
            int cifras = azar.Next(1, 19);
            decimal cantidad = AlAzar(cifras) + 0.0000000001m;
            decimal precio = AlAzar(azar.Next(1, 19)) + 0.0000000001m;
            decimal importe = AlAzar(azar.Next(1, 19)) * (azar.Next(2) == 0 ? 1 : -1);
            decimal cotizacion = AlAzar(azar.Next(9, 13)) + 0.0000000001m;
            decimal porcentaje = azar.Next(0, 1_000_000) / 10_000m;

            // Todo con 10 decimales, menos el porcentaje (4): material USD + mano de obra UYU + margen sobre el material.
            BigInteger q = Escalar(cantidad, 10), p = Escalar(precio, 10), m = Escalar(importe, 10), c = Escalar(cotizacion, 10), g = Escalar(porcentaje, 4);
            BigInteger materialUyu36 = q * p * c * BigInteger.Pow(10, 6);              // 30 decimales → 36
            BigInteger margen36 = q * p * c * g;                                      // 30 + 4 + 2 (por ciento)
            BigInteger uyu36 = m * BigInteger.Pow(10, 26) + margen36;
            decimal totalUyu = DosDecimales(uyu36 + materialUyu36, BigInteger.Pow(10, 36));
            // (material USD × cotización + pesos) ÷ cotización.
            decimal totalUsd = DosDecimales((uyu36 + materialUyu36) * BigInteger.Pow(10, 10), BigInteger.Pow(10, 36) * c);

            List<FilaConceptoDto> filas = [Material(cantidad, precio, Moneda.USD), ManoDeObra(importe)];
            Assert.Equal(
                (totalUyu, totalUsd),
                CalculadorTotales.Calcular([.. filas, Margen(filas, porcentaje, cotizacion)], cotizacion));
        }

        static BigInteger Escalar(decimal valor, int decimales) => new(valor * (decimal)Math.Pow(10, decimales));

        static decimal DosDecimales(BigInteger numerador, BigInteger denominador)
        {
            BigInteger entero = BigInteger.DivRem(BigInteger.Abs(numerador) * 100, denominador, out BigInteger resto);
            if (resto * 2 >= denominador) entero++;
            return (decimal)(numerador < 0 ? -entero : entero) / 100m;
        }
    }

    // Los casos de todos los días dan lo mismo que la fórmula escrita con decimal.
    [Theory]
    [InlineData(10, 2.5, 1000, 40, 10)]
    [InlineData(3, 99.99, 12500.5, 40.643, 25.5)]
    [InlineData(0.75, 1234.56, -300, 39.871, 0)]
    public void CasosHabituales_DanLoMismoQueLaFormula(double cantidad, double precio, double importe, double cotizacion, double porcentaje)
    {
        decimal q = (decimal)cantidad, p = (decimal)precio, m = (decimal)importe, c = (decimal)cotizacion, g = (decimal)porcentaje;
        List<FilaConceptoDto> filas = [Material(q, p, Moneda.USD), ManoDeObra(m)];
        decimal uyu = m + q * p * c * g / 100m;

        Assert.Equal(
            (Math.Round(uyu + q * p * c, 2, MidpointRounding.AwayFromZero), Math.Round(q * p + uyu / c, 2, MidpointRounding.AwayFromZero)),
            CalculadorTotales.Calcular([.. filas, Margen(filas, g, c)], c));
    }

    // ----- Qué se puede confirmar -----

    [Theory]
    [InlineData("792281625142643375935439503.35", true)]
    [InlineData("-792281625142643375935439503.35", true)]
    [InlineData("792281625142643375935439503.4", false)]
    [InlineData("-792281625142643375935439503.4", false)]
    [InlineData("1100000000000000000000000000", false)]
    public void TotalGuardable_EnCualquieraDeLasDosMonedas(string total, bool seGuarda)
    {
        string? esperado = seGuarda ? null : ValidadorConfirmacionPresupuesto.MensajeTotalesNoGuardables;

        Assert.Equal(esperado, ValidadorConfirmacionPresupuesto.ObtenerErrorDeGuardado(Decimal(total), 1m, 40m));
        Assert.Equal(esperado, ValidadorConfirmacionPresupuesto.ObtenerErrorDeGuardado(1m, Decimal(total), 40m));
    }

    [Theory]
    [InlineData("40.643", true)]
    [InlineData("40.12345678900000", true)]
    [InlineData("999999999999999999.9999999999", true)]
    [InlineData("40.12345678901", false)]
    [InlineData("1000000000000000000", false)]
    [InlineData("0.00000000001", false)]
    public void CotizacionGuardable(string cotizacion, bool seGuarda) => Assert.Equal(
        seGuarda ? null : ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable,
        ValidadorConfirmacionPresupuesto.ObtenerErrorDeGuardado(1m, 1m, Decimal(cotizacion)));

    [Fact]
    public void MayorTotalGuardable_EsElMayorDecimalConDosDecimales() =>
        Assert.Equal(decimal.MaxValue / 100m, ValidadorConfirmacionPresupuesto.MayorTotalGuardable);

    // ----- Tercera auditoría: sin pérdida silenciosa al redondear ni al leer cotizaciones -----

    [Fact]
    public void Redondear_DiezALaVeintisieteMasUnCentesimo_NoReduceEscalaYFormateaExacto()
    {
        var cultura = CultureInfo.GetCultureInfo("es-UY");
        ImporteExacto diezALaVeintisieteMasUnCentesimo = (ImporteExacto)1_000_000_000_000_000_000_000_000_000m + 0.01m;
        ImporteExacto limiteMasUnCentesimo = (ImporteExacto)ValidadorConfirmacionPresupuesto.MayorTotalGuardable + 0.01m;

        // No puede representarse en decimal con escala 2 sin perder el centésimo: devuelve null en vez de ,00.
        Assert.Null(diezALaVeintisieteMasUnCentesimo.Redondear(2));
        Assert.Null((diezALaVeintisieteMasUnCentesimo * -1m).Redondear(2));
        Assert.Null(limiteMasUnCentesimo.Redondear(2));

        // El formateo exacto conserva todos los dígitos y el redondeo a dos decimales.
        Assert.Equal("1.000.000.000.000.000.000.000.000.000,01", diezALaVeintisieteMasUnCentesimo.FormatearRedondeado(2, cultura));
        Assert.Equal("-1.000.000.000.000.000.000.000.000.000,01", (diezALaVeintisieteMasUnCentesimo * -1m).FormatearRedondeado(2, cultura));
        Assert.Equal("792.281.625.142.643.375.935.439.503,36", limiteMasUnCentesimo.FormatearRedondeado(2, cultura));
        Assert.Equal("1000000000000000000000000000,01", diezALaVeintisieteMasUnCentesimo.FormatearHastaDecimales(10, cultura));

        // Un negativo chico que redondea a cero nunca lleva signo menos.
        Assert.Equal("0,00", ((ImporteExacto)(-0.004m)).FormatearRedondeado(2, cultura));
        Assert.Equal("-0,01", ((ImporteExacto)(-0.005m)).FormatearRedondeado(2, cultura));

        // Si el redondeo termina en cero, quitar ceros finales no pierde precisión y sí entra en decimal.
        Assert.Equal(1_000_000_000_000_000_000_000_000_000m, ((ImporteExacto)1_000_000_000_000_000_000_000_000_000m).Redondear(2));
        Assert.Equal(1_000_000_000_000_000_000_000_000_000.1m, ((ImporteExacto)1_000_000_000_000_000_000_000_000_000m + 0.10m).Redondear(2));
    }

    [Fact]
    public void CalculadorTotales_ConTotalDiezALaVeintisieteMasUnCentesimo_NoDevuelveDecimalAlterado()
    {
        var cultura = CultureInfo.GetCultureInfo("es-UY");
        List<FilaConceptoDto> filas =
        [
            Material(1_000_000_000_000_000m, 1_000_000_000_000m, Moneda.UYU),
            ManoDeObra(0.01m)
        ];

        Assert.Equal((null, null), CalculadorTotales.Calcular(filas, 40m));

        var exactos = CalculadorTotales.CalcularExactos(filas, 40m);
        Assert.NotNull(exactos);
        Assert.Equal("1.000.000.000.000.000.000.000.000.000,01", exactos.Value.TotalUYU.FormatearRedondeado(2, cultura));
        Assert.Equal("25.000.000.000.000.000.000.000.000,00", exactos.Value.TotalUSD.FormatearRedondeado(2, cultura));

        var cotizacion = new CotizacionUsd(40m, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2));
        Assert.Equal(
            ValidadorConfirmacionPresupuesto.MensajeTotalesNoGuardables,
            ValidadorConfirmacionPresupuesto.ObtenerErrorDeGuardado(exactos.Value.TotalUYU, exactos.Value.TotalUSD, cotizacion));
    }

    [Theory]
    [InlineData("40.697", "40.697", true)]
    [InlineData("40.00000000000000000000000000000", "40", true)]
    [InlineData("4.0697e1", "40.697", true)]
    [InlineData("40.00000000000000000000000000001", "40", false)]
    [InlineData("4.000000000000000000000000000001e1", "40", false)]
    [InlineData("0.00000000000000000000000000001", "0", false)]
    public void CoincideExactamenteConDecimal_DetectaCualquierRedondeoOTruncamiento(
        string textoJson, string valorDecimal, bool coincide) =>
        Assert.Equal(coincide, ImporteExacto.CoincideExactamenteConDecimal(textoJson, Decimal(valorDecimal)));

    [Fact]
    public void CotizacionQuePerdioPrecisionAlLeer_ImpideConfirmarAunqueElDecimalParezcaGuardable()
    {
        var cotizacion = new CotizacionUsd(
            40m,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 2),
            PerdioPrecisionAlLeer: true,
            ValorOriginal: "40.00000000000000000000000000001");

        Assert.Equal(
            ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable,
            ValidadorConfirmacionPresupuesto.ObtenerErrorDeCotizacion(cotizacion));
    }

    private static decimal Decimal(string valor) => decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);

    private static FilaConceptoDto Material(decimal cantidad, decimal precio, Moneda moneda) =>
        new(1, TipoConcepto.MaterialId, "Material", null, "Cable", 1, 1, null, cantidad, null, precio, moneda);

    private static FilaConceptoDto ManoDeObra(decimal importe) =>
        new(2, TipoConcepto.ManoDeObraId, "Mano de obra", null, "Cuadrilla", null, null, null, null, null, importe, Moneda.UYU);

    private static FilaConceptoDto Margen(IReadOnlyList<FilaConceptoDto> filas, decimal porcentaje, decimal cotizacion) =>
        new(3, TipoConcepto.MargenId, "Margen", null, null, null, null, null, null, null, null, Moneda.UYU)
        {
            SubtotalMargen = CalculadorMargen.CalcularExacto(
                AgrupadorSubtotalesPorTipo.Agrupar(filas), [TipoConcepto.MaterialId], porcentaje, cotizacion)
        };

    private static decimal EnteroAlAzar(Random azar, int cifras) =>
        decimal.Parse(string.Concat(Enumerable.Range(0, cifras).Select(_ => azar.Next(10))));
}
