using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

public class CalculadorTotalesTests
{
    [Fact]
    public void MonedasMixtas_CalculaAmbosTotales()
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.MaterialId, 100m, Moneda.USD, 1m),
            CrearFila(2, TipoConcepto.ManoDeObraId, 2000m, Moneda.UYU)
        };

        var resultado = CalculadorTotales.Calcular(filas, 40m);

        Assert.Equal(6000m, resultado.TotalUYU);
        Assert.Equal(150m, resultado.TotalUSD);
    }

    [Fact]
    public void SoloPesos_ConvierteTotalADolares()
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 4000m, Moneda.UYU)
        };

        var resultado = CalculadorTotales.Calcular(filas, 40m);

        Assert.Equal(4000m, resultado.TotalUYU);
        Assert.Equal(100m, resultado.TotalUSD);
    }

    [Fact]
    public void SoloDolares_ConvierteTotalAPesos()
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.MaterialId, 100m, Moneda.USD, 2m)
        };

        var resultado = CalculadorTotales.Calcular(filas, 40m);

        Assert.Equal(8000m, resultado.TotalUYU);
        Assert.Equal(200m, resultado.TotalUSD);
    }

    [Fact]
    public void Margen_SeIncluyeEnAmbosTotales()
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.MaterialId, 100m, Moneda.USD, 1m),
            CrearFila(2, TipoConcepto.AlquilerId, 2000m, Moneda.UYU),

            CrearFila(3, TipoConcepto.MargenId, null, Moneda.UYU)
            with
            {
                SubtotalMargen = 1200m
            }
        };

        var resultado = CalculadorTotales.Calcular(filas, 40m);

        Assert.Equal(7200m, resultado.TotalUYU);
        Assert.Equal(180m, resultado.TotalUSD);
    }

    [Fact]
    public void Totales_RedondeanMatematicamenteADosDecimales()
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 125.345m, Moneda.UYU)
        };

        var resultado = CalculadorTotales.Calcular(filas, 1m);

        Assert.Equal(125.35m, resultado.TotalUYU);
        Assert.Equal(125.35m, resultado.TotalUSD);
    }

    [Fact]
    public void Totales_NoRedondeanImportesIntermedios()
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 10.004m, Moneda.UYU),
            CrearFila(2, TipoConcepto.AlquilerId, 10.004m, Moneda.UYU)
        };

        var resultado = CalculadorTotales.Calcular(filas, 1m);

        Assert.Equal(20.01m, resultado.TotalUYU);
        Assert.Equal(20.01m, resultado.TotalUSD);

        Assert.Equal(10.004m, filas[0].Subtotal);
        Assert.Equal(10.004m, filas[1].Subtotal);
    }

    [Fact]
    public void SinCotizacion_NoCalculaTotales()
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 100m, Moneda.UYU)
        };

        var resultado = CalculadorTotales.Calcular(filas, null);

        Assert.Null(resultado.TotalUYU);
        Assert.Null(resultado.TotalUSD);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-40)]
    public void CotizacionInvalida_NoCalculaTotales(int cotizacion)
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 100m, Moneda.UYU)
        };

        var resultado = CalculadorTotales.Calcular(filas, cotizacion);

        Assert.Null(resultado.TotalUYU);
        Assert.Null(resultado.TotalUSD);
    }

    [Fact]
    public void MargenSinCalcular_NoPresentaTotalesDefinitivos()
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 100m, Moneda.UYU),
            CrearFila(2, TipoConcepto.MargenId, null, Moneda.UYU)
        };

        var resultado = CalculadorTotales.Calcular(filas, 40m);

        Assert.Null(resultado.TotalUYU);
        Assert.Null(resultado.TotalUSD);
    }

    [Fact]
    public void PresupuestoSinConceptos_TotalesEnCero()
    {
        var filas = new List<FilaConceptoDto>();

        var resultado = CalculadorTotales.Calcular(filas, 40m);

        Assert.Equal(0m, resultado.TotalUYU);
        Assert.Equal(0m, resultado.TotalUSD);
    }

    [Fact]
    public void ConceptoIncompleto_NoAportaImporte()
    {
        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.MaterialId, null, Moneda.USD),
            CrearFila(2, TipoConcepto.ManoDeObraId, 4000m, Moneda.UYU)
        };

        var resultado = CalculadorTotales.Calcular(filas, 40m);

        Assert.Equal(4000m, resultado.TotalUYU);
        Assert.Equal(100m, resultado.TotalUSD);
    }

    private static FilaConceptoDto CrearFila(
        int id,
        int tipoId,
        decimal? importe,
        Moneda moneda,
        decimal? cantidad = null)
    {
        return new FilaConceptoDto(
            id,
            tipoId,
            "Concepto",
            null,
            null,
            null,
            null,
            null,
            cantidad,
            null,
            importe,
            moneda);
    }
}