using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

// S3-T37: los calculadores avisan con null cuando un resultado no entra en un decimal, y el borrador no
// acepta un cambio que lo provoque.
public class ImportesFueraDeRangoTests
{
    private const decimal Billon = 1_000_000_000_000m;
    private const decimal CienMilBillones = 100_000_000_000_000_000m;

    // ----- Calculadores -----

    [Fact]
    public void Subtotal_QueNoEntra_EsNullYNoSeConfundeConUnoIncompleto()
    {
        Assert.True(Material(1, CienMilBillones, Billon).SubtotalFueraDeRango);
        Assert.Null(Material(1, CienMilBillones, Billon).Subtotal);
        Assert.False(Material(1, null, Billon).SubtotalFueraDeRango);
        Assert.False(Material(1, 10m, Billon).SubtotalFueraDeRango);
    }

    [Fact]
    public void SumaDelTipo_QueNoEntra_QuedaMarcadaSinAfectarALosDemasTipos()
    {
        List<TipoBaseMargenDto> tipos = AgrupadorSubtotalesPorTipo.Agrupar(
            [Material(1, CienMilBillones, 500_000_000_000m), Material(2, CienMilBillones, 500_000_000_000m), Importe(3, 10m)]);

        Assert.True(tipos.Single(t => t.TipoId == TipoConcepto.MaterialId).FueraDeRango);
        Assert.False(tipos.Single(t => t.TipoId == TipoConcepto.ManoDeObraId).FueraDeRango);
    }

    [Theory]
    [InlineData(0, 1e27, 40, 20)]     // base en dólares: 4 × 10^29 × 20 %
    [InlineData(1e27, 0, 40, 99999)]  // importe del margen
    public void Margen_QueNoEntra_EsNull(double uyu, double usd, double cotizacion, double porcentaje)
    {
        var tipo = new TipoBaseMargenDto
        {
            TipoId = TipoConcepto.MaterialId, SubtotalUYU = (decimal)uyu, SubtotalUSD = (decimal)usd * 10
        };

        Assert.Null(CalculadorMargen.Calcular([tipo], [TipoConcepto.MaterialId], (decimal)porcentaje, (decimal)cotizacion));
    }

    [Fact]
    public void Margen_QueEntra_NoSeRechazaPorUnPasoIntermedio()
    {
        var tipo = new TipoBaseMargenDto { TipoId = TipoConcepto.MaterialId, SubtotalUYU = 5e28m };

        Assert.Equal(5e27m, CalculadorMargen.Calcular([tipo], [TipoConcepto.MaterialId], 10m, 40m));
    }

    [Fact]
    public async Task BorradorQueYaVeniaMal_NoAceptaUnProblemaDistinto()
    {
        // El margen ya no entraba; ahora además no entraría la suma de los materiales.
        ConceptoBorradorDto grande = Fila(1, CienMilBillones, 500_000_000_000m);
        ConceptoBorradorDto margen = new()
        {
            Id = 99, TipoConceptoId = TipoConcepto.MargenId, PorcentajeMargen = 1000m, TiposBaseMargen = [TipoConcepto.MaterialId]
        };
        VerificarImportesBorrador verificar = VerificadorImportesDePrueba.Crear();

        Assert.NotNull(await verificar.ObtenerErrorAsync(
            Borrador(grande, margen), Borrador(grande, margen, Fila(2, CienMilBillones, 500_000_000_000m)), CancellationToken.None));
        Assert.Null(await verificar.ObtenerErrorAsync(
            Borrador(grande, margen), Borrador(grande, margen, Fila(2, 1m, 5m)), CancellationToken.None));
    }

    [Fact]
    public void Margen_SoloSeVeAfectadoPorLosTiposDeSuBase()
    {
        var fueraDeRango = new TipoBaseMargenDto { TipoId = TipoConcepto.MaterialId, FueraDeRango = true };
        var normal = new TipoBaseMargenDto { TipoId = TipoConcepto.ManoDeObraId, SubtotalUYU = 1000m };

        Assert.Null(CalculadorMargen.Calcular([fueraDeRango, normal], [TipoConcepto.MaterialId], 10m, 40m));
        Assert.Equal(100m, CalculadorMargen.Calcular([fueraDeRango, normal], [TipoConcepto.ManoDeObraId], 10m, 40m));
    }

    [Fact]
    public void Totales_QueNoEntran_SonNull()
    {
        Assert.Null(CalculadorTotales.Calcular([Material(1, CienMilBillones, Billon)], 40m).TotalUYU);
        Assert.Null(CalculadorTotales.Calcular([Material(1, CienMilBillones, 1_000_000_000m, Moneda.USD)], 1000m).TotalUYU);
        Assert.Null(CalculadorTotales.Calcular([Material(1, CienMilBillones, 100_000_000_000m)], 0.0000000001m).TotalUSD);
        Assert.Null(CalculadorTotales.SumarPorMoneda(
            [Material(1, CienMilBillones, 500_000_000_000m), Material(2, CienMilBillones, 500_000_000_000m)]));
    }

    [Fact]
    public async Task CalcularTotales_ConImportesQueNoEntran_InformaSinLanzarExcepcion()
    {
        var cotizaciones = new CotizacionesFijas(40m);
        var calcular = new CalcularTotalesPresupuesto(cotizaciones, new CalcularMargenPresupuesto(cotizaciones));

        var sinMargen = await calcular.EjecutarAsync([Material(1, CienMilBillones, Billon)]);
        var conMargen = await calcular.EjecutarAsync([Material(1, CienMilBillones, 10_000_000_000m), Margen(99999m)]);

        Assert.Equal((null, null, ValidadorImportesPresupuesto.MensajeDemasiadoGrandes), (sinMargen.TotalUYU, sinMargen.TotalUSD, sinMargen.MensajeError));
        Assert.Equal((null, null, ValidadorImportesPresupuesto.MensajeDemasiadoGrandes), (conMargen.TotalUYU, conMargen.TotalUSD, conMargen.MensajeError));
    }

    [Fact]
    public void ImportesGrandesPeroRepresentables_SeSiguenCalculandoIgual()
    {
        Assert.Equal(CienMilBillones * 100_000_000_000m, Material(1, CienMilBillones, 100_000_000_000m).Subtotal);
        Assert.True(ValidadorImportesPresupuesto.SePuedenCalcular([Material(1, CienMilBillones, 10_000_000_000m), Margen(10m)], 40m));
    }

    [Fact]
    public void Confirmacion_ExplicaElImporteFueraDeRango()
    {
        IReadOnlyList<FilaConceptoDto> filas = [Material(1, CienMilBillones, Billon)];

        Assert.Equal(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, ValidadorConfirmacionPresupuesto.ObtenerError(filas));
        Assert.Equal(0, ValidadorConfirmacionPresupuesto.ContarConceptosSinImporte(filas));
    }

    // ----- Control antes de aceptar un cambio -----

    [Fact]
    public async Task ImportesNormales_SeAceptanSinConsultarLaCotizacion()
    {
        var cotizaciones = new CotizacionesFijas(null);

        Assert.Null(await new VerificarImportesBorrador(cotizaciones).ObtenerErrorAsync(
            Borrador(), Borrador(Fila(1, 1_000m, 25_000m)), CancellationToken.None));
        Assert.Equal(0, cotizaciones.Consultas);
    }

    [Theory]
    [InlineData(40, true)]       // 10^27 dólares × 40 = 4 × 10^28: entra
    [InlineData(100, false)]     // 10^29: no entra
    public async Task ImportesEnormesEnDolares_DependenDeLaCotizacionReal(int cotizacion, bool seAcepta)
    {
        string? error = await VerificadorImportesDePrueba.Crear(cotizacion).ObtenerErrorAsync(
            Borrador(), Borrador(Fila(1, CienMilBillones, 10_000_000_000m, Moneda.USD)), CancellationToken.None);

        Assert.Equal(seAcepta, error == null);
    }

    [Fact]
    public async Task SinCotizacion_SeRevisaLoQueNoNecesitaConvertir()
    {
        VerificarImportesBorrador verificar = VerificadorImportesDePrueba.Crear(null);

        Assert.Null(await verificar.ObtenerErrorAsync(
            Borrador(), Borrador(Fila(1, CienMilBillones, 10_000_000_000m, Moneda.USD)), CancellationToken.None));
        Assert.NotNull(await verificar.ObtenerErrorAsync(
            Borrador(), Borrador(Fila(1, CienMilBillones, Billon, Moneda.USD)), CancellationToken.None));
        Assert.NotNull(await verificar.ObtenerErrorAsync(
            Borrador(), Borrador(Fila(1, CienMilBillones, 500_000_000_000m), Fila(2, CienMilBillones, 500_000_000_000m)), CancellationToken.None));
    }

    [Fact]
    public async Task EliminarUnImporteNegativoQueCompensaba_TambienSeControla()
    {
        ConceptoBorradorDto grande = Fila(1, CienMilBillones, 700_000_000_000m);
        ConceptoBorradorDto compensacion = Fila(2, CienMilBillones, -200_000_000_000m);
        ConceptoBorradorDto otra = Fila(3, CienMilBillones, 200_000_000_000m);
        VerificarImportesBorrador verificar = VerificadorImportesDePrueba.Crear();

        Assert.NotNull(await verificar.ObtenerErrorAsync(
            Borrador(grande, compensacion, otra), Borrador(grande, otra), CancellationToken.None));
    }

    [Fact]
    public async Task BorradorQueYaVeniaMal_SePuedeCorregirPeroNoEmpeorar()
    {
        VerificarImportesBorrador verificar = VerificadorImportesDePrueba.Crear();
        ConceptoBorradorDto imposible = Fila(1, CienMilBillones, Billon);
        ConceptoBorradorDto otroImposible = Fila(2, CienMilBillones, Billon);
        BorradorPresupuestoDto anterior = Borrador(imposible, otroImposible);

        Assert.Null(await verificar.ObtenerErrorAsync(anterior, Borrador(otroImposible), CancellationToken.None));
        Assert.Null(await verificar.ObtenerErrorAsync(anterior, Borrador(Fila(1, 1m, Billon), otroImposible), CancellationToken.None));
        Assert.NotNull(await verificar.ObtenerErrorAsync(anterior, Borrador(Fila(1, CienMilBillones * 2, Billon), otroImposible), CancellationToken.None));
        Assert.NotNull(await verificar.ObtenerErrorAsync(
            anterior, Borrador(imposible, otroImposible, Fila(3, CienMilBillones, Billon)), CancellationToken.None));
    }

    [Fact]
    public void ValidarBorrador_RechazaGuardarUnaFilaConSubtotalFueraDeRango()
    {
        ConceptoBorradorDto fila = Fila(1, CienMilBillones, Billon);
        fila.FueModificado = true;

        Assert.Equal(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, ValidadorBorradorPresupuesto.ValidarBorrador(Borrador(fila)));
    }

    private static FilaConceptoDto Material(int id, decimal? cantidad, decimal? precio, Moneda moneda = Moneda.UYU) =>
        new(id, TipoConcepto.MaterialId, "Material", null, "Cable", 1, id, null, cantidad, null, precio, moneda);

    private static FilaConceptoDto Importe(int id, decimal importe) =>
        new(id, TipoConcepto.ManoDeObraId, "Mano de obra", null, "Cuadrilla", null, null, null, null, null, importe, Moneda.UYU);

    private static FilaConceptoDto Margen(decimal porcentaje) =>
        new(99, TipoConcepto.MargenId, "Margen", null, null, null, null, null, null, null, null, null)
        {
            PorcentajeMargen = porcentaje,
            TiposBaseMargen = [TipoConcepto.MaterialId]
        };

    private static ConceptoBorradorDto Fila(int id, decimal cantidad, decimal precio, Moneda moneda = Moneda.UYU) => new()
    {
        Id = id, TipoConceptoId = TipoConcepto.MaterialId, TipoNombre = "Material", Concepto = "Cable",
        MaterialId = 1, MaterialProveedorId = id, Cantidad = cantidad, PrecioUnitario = precio, Moneda = moneda
    };

    private static BorradorPresupuestoDto Borrador(params ConceptoBorradorDto[] filas) => new() { PresupuestoId = 1, Conceptos = [.. filas] };
}
