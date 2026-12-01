using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Interfaces.Cotizaciones;

namespace EOP.Gestion.Tests.Unitarias;

public class CalcularTotalesPresupuestoTests
{
    [Fact]
    public async Task MargenYTotales_UtilizanUnaUnicaCotizacion()
    {
        var servicio = new ServicioCotizacionesFalso(40m);
        var casoDeUso = CrearCasoDeUso(servicio);

        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.MaterialId, 100m, Moneda.USD, 1m),
            CrearFila(2, TipoConcepto.AlquilerId, 2000m, Moneda.UYU),
            CrearMargen(20m, TipoConcepto.MaterialId, TipoConcepto.AlquilerId)
        };

        var resultado = await casoDeUso.EjecutarAsync(filas);

        Assert.Equal(1200m, filas[2].Subtotal);
        Assert.Equal(7200m, resultado.TotalUYU);
        Assert.Equal(180m, resultado.TotalUSD);
        Assert.Equal(40m, resultado.Cotizacion!.Valor);
        Assert.Null(resultado.MensajeError);
        Assert.Equal(1, servicio.CantidadConsultas);
    }

    [Fact]
    public async Task SinMargen_TambienCalculaAmbosTotales()
    {
        var servicio = new ServicioCotizacionesFalso(40m);
        var casoDeUso = CrearCasoDeUso(servicio);

        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 4000m, Moneda.UYU)
        };

        var resultado = await casoDeUso.EjecutarAsync(filas);

        Assert.Equal(4000m, resultado.TotalUYU);
        Assert.Equal(100m, resultado.TotalUSD);
        Assert.Null(resultado.MensajeError);
        Assert.Equal(1, servicio.CantidadConsultas);
    }

    [Fact]
    public async Task SinCotizacion_MargenEnPesosSigueCalculandose()
    {
        var servicio = new ServicioCotizacionesFalso(null);
        var casoDeUso = CrearCasoDeUso(servicio);

        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 2000m, Moneda.UYU),
            CrearMargen(10m, TipoConcepto.ManoDeObraId)
        };

        var resultado = await casoDeUso.EjecutarAsync(filas);

        Assert.Equal(200m, filas[1].Subtotal);
        Assert.Null(resultado.TotalUYU);
        Assert.Null(resultado.TotalUSD);
        Assert.Null(resultado.Cotizacion);
        Assert.NotNull(resultado.MensajeError);
        Assert.Equal(1, servicio.CantidadConsultas);
    }

    [Fact]
    public async Task SinCotizacion_MargenEnDolaresNoDisponible()
    {
        var servicio = new ServicioCotizacionesFalso(null);
        var casoDeUso = CrearCasoDeUso(servicio);

        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.MaterialId, 100m, Moneda.USD, 1m),
            CrearMargen(10m, TipoConcepto.MaterialId)
        };

        var resultado = await casoDeUso.EjecutarAsync(filas);

        Assert.Null(filas[1].Subtotal);
        Assert.Null(resultado.TotalUYU);
        Assert.Null(resultado.TotalUSD);
        Assert.NotNull(resultado.MensajeError);
        Assert.Equal(1, servicio.CantidadConsultas);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-40)]
    public async Task CotizacionInvalida_NoCalculaTotales(int cotizacion)
    {
        var servicio = new ServicioCotizacionesFalso(cotizacion);
        var casoDeUso = CrearCasoDeUso(servicio);

        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 1000m, Moneda.UYU)
        };

        var resultado = await casoDeUso.EjecutarAsync(filas);

        Assert.Null(resultado.TotalUYU);
        Assert.Null(resultado.TotalUSD);
        Assert.Null(resultado.Cotizacion);
        Assert.NotNull(resultado.MensajeError);
        Assert.Equal(1, servicio.CantidadConsultas);
    }

    [Fact]
    public async Task FallaDelServicio_NoInterrumpeElCalculoDelMargenEnPesos()
    {
        var servicio = new ServicioCotizacionesFalso(null)
        {
            SimularFalla = true
        };

        var casoDeUso = CrearCasoDeUso(servicio);

        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 2000m, Moneda.UYU),
            CrearMargen(10m, TipoConcepto.ManoDeObraId)
        };

        var resultado = await casoDeUso.EjecutarAsync(filas);

        Assert.Equal(200m, filas[1].Subtotal);
        Assert.Null(resultado.TotalUYU);
        Assert.Null(resultado.TotalUSD);
        Assert.NotNull(resultado.MensajeError);
        Assert.Contains("datosUruguay", resultado.MensajeError);
        Assert.Equal(1, servicio.CantidadConsultas);
    }

    [Fact]
    public async Task FallaDelServicio_MargenEnDolaresNoDisponible()
    {
        var servicio = new ServicioCotizacionesFalso(null)
        {
            SimularFalla = true
        };

        var casoDeUso = CrearCasoDeUso(servicio);

        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.MaterialId, 100m, Moneda.USD, 1m),
            CrearMargen(10m, TipoConcepto.MaterialId)
        };

        var resultado = await casoDeUso.EjecutarAsync(filas);

        Assert.Null(filas[1].Subtotal);
        Assert.Null(resultado.TotalUYU);
        Assert.Null(resultado.TotalUSD);
        Assert.NotNull(resultado.MensajeError);
        Assert.Equal(1, servicio.CantidadConsultas);
    }

    [Fact]
    public async Task CotizacionAnterior_ConservaSuFechaDePublicacion()
    {
        var servicio = new ServicioCotizacionesFalso(40m);
        var casoDeUso = CrearCasoDeUso(servicio);

        var filas = new List<FilaConceptoDto>
        {
            CrearFila(1, TipoConcepto.ManoDeObraId, 4000m, Moneda.UYU)
        };

        var resultado = await casoDeUso.EjecutarAsync(filas);

        Assert.NotNull(resultado.Cotizacion);

        Assert.Equal(
            new DateOnly(2026, 11, 27),
            resultado.Cotizacion.FechaPublicacion);

        Assert.Equal(
            new DateOnly(2026, 11, 28),
            resultado.Cotizacion.FechaSolicitada);

        Assert.Equal(100m, resultado.TotalUSD);
        Assert.Equal(1, servicio.CantidadConsultas);
    }

    private static CalcularTotalesPresupuesto CrearCasoDeUso(
        IServicioCotizaciones servicio)
    {
        var calcularMargen = new CalcularMargenPresupuesto(servicio);

        return new CalcularTotalesPresupuesto(
            servicio,
            calcularMargen);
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

    private static FilaConceptoDto CrearMargen(
        decimal porcentaje,
        params int[] tiposBase)
    {
        return CrearFila(
            100,
            TipoConcepto.MargenId,
            null,
            Moneda.UYU)
        with
        {
            PorcentajeMargen = porcentaje,
            TiposBaseMargen = tiposBase
        };
    }

    // Simulamos el servicio de cotizaciones para probar los cálculos
    // sin depender de internet ni de la disponibilidad de datosUruguay.
    private class ServicioCotizacionesFalso : IServicioCotizaciones
    {
        private readonly decimal? _valor;

        public int CantidadConsultas { get; private set; }

        public bool SimularFalla { get; set; }

        public ServicioCotizacionesFalso(decimal? valor)
        {
            _valor = valor;
        }

        public Task<CotizacionUsd?> ObtenerCotizacionVigenteAsync(
            CancellationToken cancellationToken = default)
        {
            CantidadConsultas++;

            if (SimularFalla)
            {
                throw new CotizacionNoDisponibleException(
                    MotivoCotizacionNoDisponible.FallaDeConexion,
                    null);
            }

            if (!_valor.HasValue)
            {
                return Task.FromResult<CotizacionUsd?>(null);
            }

            var cotizacion = new CotizacionUsd(
                _valor.Value,
                new DateOnly(2026, 11, 27),
                new DateOnly(2026, 11, 28));

            return Task.FromResult<CotizacionUsd?>(cotizacion);
        }

        public Task<CotizacionUsd?> ObtenerCotizacionHistoricaAsync(
            DateOnly fecha,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}