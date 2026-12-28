using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

public class GuardarFacturaVentaTests
{
    private const string RutEmisor = "010000010011";

    private const string RutReceptor = "215521750017";

    private static readonly DateOnly FechaEmision =
        new(2026, 12, 20);

    private readonly FacturasFalsas _facturas = new();

    private readonly CotizacionesHistoricasFalsas _cotizaciones = new();

    private readonly AlmacenamientoFalso _almacenamiento = new();

    private readonly RelojFijo _reloj =
        new(new DateTimeOffset(
            2026, 12, 24, 1, 0, 0,
            TimeSpan.Zero));

    private async Task<ResultadoGuardarFacturaVenta> GuardarAsync(
        Moneda moneda = Moneda.USD,
        DateOnly? fechaEmision = null,
        decimal importe = 1500m,
        CancellationToken cancelacion = default,
        Func<IServicioAlmacenamiento>? obtenerAlmacenamiento = null)
    {
        using var contenido =
            new MemoryStream(PdfDePrueba.Crear());

        var casoDeUso = new GuardarFacturaVenta(
            new ValidarFacturaVenta(
                _facturas,
                new ValidarFacturaCompraTests.EstructuraFalsa()),
            _facturas,
            _cotizaciones,
            obtenerAlmacenamiento ?? (() => _almacenamiento),
            _reloj);

        return await casoDeUso.EjecutarAsync(
            new DatosFacturaVentaDto
            {
                ProyectoId = 3,
                ClienteId = 5,
                RutEmisor = RutEmisor,
                RutReceptor = RutReceptor,
                TipoComprobante = TipoComprobante.NotaCreditoEFactura,
                FechaEmision = fechaEmision ?? FechaEmision,
                Serie = "a-01",
                NumeroReal = "00.123",
                Importe = importe,
                Moneda = moneda,
                NombrePdf = @"C:\facturas\factura.pdf",
                ContenidoPdf = contenido
            },
            cancelacion);
    }

    [Theory]
    [InlineData(Moneda.UYU)]
    [InlineData(Moneda.USD)]
    public async Task DatosValidos_GuardanFacturaCompleta(
        Moneda moneda)
    {
        var fechaPublicacion = new DateOnly(2026, 12, 18);

        _cotizaciones.Responder = fecha =>
            new CotizacionUsd(
                40.123456m,
                fechaPublicacion,
                fecha);

        _facturas.SiguienteCorrelativo = 10000;

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync(moneda);

        Assert.Empty(resultado.Errores);
        Assert.Equal("FV-10000", resultado.Codigo);

        FacturaVenta factura = Assert.Single(_facturas.Agregadas);

        Assert.Equal(10000, factura.NumeroCorrelativo);
        Assert.Equal("FV-10000", factura.Codigo);
        Assert.Equal(3, factura.ProyectoId);
        Assert.Equal(5, factura.ClienteId);
        Assert.Equal(RutEmisor, factura.RutEmisor);
        Assert.Equal(RutReceptor, factura.RutReceptor);
        Assert.Equal("A01", factura.Serie);
        Assert.Equal("00123", factura.NumeroReal);
        Assert.Equal(1500m, factura.Importe);
        Assert.Equal(moneda, factura.Moneda);
        Assert.Equal(
            TipoComprobante.NotaCreditoEFactura,
            factura.TipoComprobante);
        Assert.Equal(AlmacenamientoFalso.Referencia, factura.ReferenciaPdf);
        Assert.Equal("factura.pdf", factura.NombrePdf);
        Assert.False(factura.Eliminada);

        if (moneda == Moneda.USD)
        {
            Assert.Equal(40.123456m, factura.CotizacionAplicada);

            Assert.Equal(
                fechaPublicacion,
                factura.FechaCotizacionAplicada);

            Assert.Equal(
                new[] { FechaEmision },
                _cotizaciones.FechasConsultadas);
        }
        else
        {
            Assert.Null(factura.CotizacionAplicada);
            Assert.Null(factura.FechaCotizacionAplicada);
            Assert.Empty(_cotizaciones.FechasConsultadas);
        }

        ArchivoParaGuardar archivo =
            Assert.Single(_almacenamiento.Archivos);

        Assert.Equal("facturas-venta", archivo.Carpeta);
        Assert.Equal("application/pdf", archivo.TipoContenido);

        Assert.Equal(
            PdfDePrueba.Crear(),
            _almacenamiento.BytesRecibidos);
    }

    [Fact]
    public async Task DatosInvalidos_NoGuardaNada()
    {
        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync(importe: 0);

        Assert.Contains("Importe", resultado.Errores.Keys);

        Assert.Empty(_cotizaciones.FechasConsultadas);

        ComprobarQueNoSeGuardoNada(resultado);
    }

    [Fact]
    public async Task DuplicadoExistente_NoSubeElPdf()
    {
        _facturas.Existe = true;

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync();

        Assert.Equal(
            ValidarFacturaVenta.MensajeDuplicado,
            resultado.Errores["NumeroReal"]);

        ComprobarQueNoSeGuardoNada(resultado);
    }

    [Fact]
    public async Task SinCotizacion_SeRechazaLaFacturaUsd()
    {
        _cotizaciones.Responder = _ => null;

        await ComprobarRechazoPorCotizacionAsync(
            GuardarFacturaVenta.MensajeSinCotizacion);
    }

    [Fact]
    public async Task FallaCotizaciones_SeInformaElMotivo()
    {
        var falla = new CotizacionNoDisponibleException(
            MotivoCotizacionNoDisponible.FallaDeConexion,
            null);

        _cotizaciones.Responder = _ => throw falla;

        await ComprobarRechazoPorCotizacionAsync(
            "No se guardó la factura. " + falla.Message);
    }

    [Theory]
    [InlineData("40.12345678901", false)]
    [InlineData("40.5", true)]
    [InlineData("1000000000000000000", false)]
    public async Task CotizacionSinPrecisionExacta_SeRechaza(
        string valor,
        bool perdioPrecision)
    {
        decimal cotizacion = decimal.Parse(
            valor,
            System.Globalization.CultureInfo.InvariantCulture);

        _cotizaciones.Responder = fecha =>
            new CotizacionUsd(
                cotizacion,
                fecha,
                fecha,
                perdioPrecision);

        await ComprobarRechazoPorCotizacionAsync(
            GuardarFacturaVenta.MensajeCotizacionNoGuardable);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CotizacionInvalida_SeRechaza(
        bool fechaPosterior)
    {
        _cotizaciones.Responder = fecha =>
            new CotizacionUsd(
                fechaPosterior ? 40m : 0m,
                fechaPosterior ? fecha.AddDays(1) : fecha,
                fecha);

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync();

        Assert.Contains(
            GuardarFacturaVenta.ClaveErrorCotizacion,
            resultado.Errores.Keys);

        ComprobarQueNoSeGuardoNada(resultado);
    }

    [Fact]
    public async Task FacturaUsdConFechaFutura_SeRechaza()
    {
        // En UTC ya es 24, pero en Uruguay todavía es 23.
        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync(
                fechaEmision: new DateOnly(2026, 12, 24));

        Assert.Equal(
            GuardarFacturaVenta.MensajeFechaFutura,
            resultado.Errores["FechaEmision"]);

        Assert.Empty(_cotizaciones.FechasConsultadas);

        ComprobarQueNoSeGuardoNada(resultado);
    }

    [Fact]
    public async Task CancelacionAntesDeSubir_NoGuardaNada()
    {
        using var cancelacion = new CancellationTokenSource();

        cancelacion.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => GuardarAsync(cancelacion: cancelacion.Token));

        Assert.Empty(_almacenamiento.Archivos);
        Assert.Empty(_facturas.Agregadas);
    }

    [Fact]
    public async Task FallaAlmacenamiento_NoRegistraFactura()
    {
        _almacenamiento.Falla =
            new AlmacenamientoNoDisponibleException(
                "Sin conexión",
                null);

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync();

        Assert.Equal(
            GuardarFacturaVenta.MensajeAlmacenamientoNoDisponible,
            resultado.Errores[GuardarFacturaVenta.ClaveErrorGuardado]);

        ComprobarQueNoSeGuardoNada(resultado);

        Assert.Equal(1, _facturas.SiguienteCorrelativo);
    }

    [Fact]
    public async Task AlmacenamientoSinConfigurar_NoRegistraFactura()
    {
        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync(
                obtenerAlmacenamiento: () =>
                    throw new InvalidOperationException(
                        "Falta configuración"));

        Assert.Equal(
            GuardarFacturaVenta.MensajeAlmacenamientoNoDisponible,
            resultado.Errores[GuardarFacturaVenta.ClaveErrorGuardado]);

        ComprobarQueNoSeGuardoNada(resultado);
    }

    [Fact]
    public async Task DuplicadoConcurrente_EliminaElPdfNuevo()
    {
        _facturas.OtroLlegoPrimero = true;

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync();

        Assert.Null(resultado.Codigo);

        Assert.Equal(
            ValidarFacturaVenta.MensajeDuplicado,
            resultado.Errores["NumeroReal"]);

        Assert.Equal(
            new[] { AlmacenamientoFalso.Referencia },
            _almacenamiento.Eliminados);

        Assert.Empty(_facturas.Agregadas);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FallaSql_EliminaElPdfNoRegistrado(
        bool fallaAlNumerar)
    {
        var falla = new TimeoutException();

        if (fallaAlNumerar)
        {
            _facturas.FallaAlNumerar = falla;
        }
        else
        {
            _facturas.FallaAlAgregar = falla;
        }

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync();

        Assert.Null(resultado.Codigo);

        Assert.Equal(
            GuardarFacturaVenta.MensajeFallaAlRegistrar,
            resultado.Errores[GuardarFacturaVenta.ClaveErrorGuardado]);

        Assert.Equal(
            new[] { AlmacenamientoFalso.Referencia },
            _almacenamiento.Eliminados);

        Assert.Empty(_facturas.Agregadas);

        Assert.Null(resultado.ReferenciaSinAsociar);
    }

    [Fact]
    public async Task SqlFallaDespuesDeGuardar_ConservaElPdf()
    {
        _facturas.FallaAlAgregar = new TimeoutException();

        _facturas.GuardaAntesDeFallar = true;

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync();

        Assert.Empty(resultado.Errores);
        Assert.Equal("FV-0001", resultado.Codigo);
        Assert.Single(_facturas.Agregadas);
        Assert.Empty(_almacenamiento.Eliminados);
    }

    [Fact]
    public async Task SqlNoRespondeAlComprobar_ConservaElPdf()
    {
        _facturas.FallaAlAgregar = new TimeoutException();

        _facturas.FallaAlComprobar =
            new InvalidOperationException();

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync();

        Assert.Null(resultado.Codigo);

        Assert.Equal(
            GuardarFacturaVenta.MensajeSinConfirmar,
            resultado.Errores[GuardarFacturaVenta.ClaveErrorGuardado]);

        Assert.Equal(
            AlmacenamientoFalso.Referencia,
            resultado.ReferenciaSinAsociar);

        Assert.Empty(_almacenamiento.Eliminados);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FallaAlEliminarPdf_ConservaReferenciaParaLogs(
        bool duplicado)
    {
        _facturas.OtroLlegoPrimero = duplicado;

        if (!duplicado)
        {
            _facturas.FallaAlAgregar = new TimeoutException();
        }

        _almacenamiento.FallaAlEliminar =
            new AlmacenamientoNoDisponibleException(
                "Sin conexión",
                null);

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync();

        Assert.NotEmpty(resultado.Errores);

        Assert.Equal(
            AlmacenamientoFalso.Referencia,
            resultado.ReferenciaSinAsociar);

        Assert.Empty(_facturas.Agregadas);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelarDuranteLaSubida_CompletaElRegistro(
        bool alEmpezar)
    {
        using var cancelacion = new CancellationTokenSource();

        if (alEmpezar)
        {
            _almacenamiento.AlEmpezar = cancelacion.Cancel;
        }
        else
        {
            _almacenamiento.AlTerminar = cancelacion.Cancel;
        }

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync(cancelacion: cancelacion.Token);

        Assert.Empty(resultado.Errores);

        Assert.Equal("FV-0001", resultado.Codigo);

        Assert.Single(_facturas.Agregadas);

        Assert.Empty(_almacenamiento.Eliminados);
    }


    [Fact]
    public async Task VentaEnUyu_SeGuardaAunqueElServicioDeCotizacionesFalle()
    {
        // Simulamos una falla del servicio externo.
        _cotizaciones.Responder = _ =>
            throw new CotizacionNoDisponibleException(
                MotivoCotizacionNoDisponible.FallaDeConexion,
                null);

        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync(moneda: Moneda.UYU);

        Assert.Empty(resultado.Errores);

        FacturaVenta factura =
            Assert.Single(_facturas.Agregadas);

        Assert.Equal(Moneda.UYU, factura.Moneda);
        Assert.Equal(1500m, factura.Importe);

        Assert.Null(factura.CotizacionAplicada);
        Assert.Null(factura.FechaCotizacionAplicada);

        // Una venta en UYU no necesita consultar la cotización.
        Assert.Empty(_cotizaciones.FechasConsultadas);

        Assert.Single(_almacenamiento.Archivos);
    }

    private async Task ComprobarRechazoPorCotizacionAsync(
        string mensaje)
    {
        ResultadoGuardarFacturaVenta resultado =
            await GuardarAsync();

        Assert.Equal(
            mensaje,
            resultado.Errores[GuardarFacturaVenta.ClaveErrorCotizacion]);

        ComprobarQueNoSeGuardoNada(resultado);
    }

    private void ComprobarQueNoSeGuardoNada(
        ResultadoGuardarFacturaVenta resultado)
    {
        Assert.Null(resultado.Codigo);
        Assert.Empty(_almacenamiento.Archivos);
        Assert.Empty(_facturas.Agregadas);
    }

    private sealed class FacturasFalsas :
        IRepositorioFacturasVenta
    {
        public bool Existe { get; set; }

        public bool OtroLlegoPrimero { get; set; }

        public int SiguienteCorrelativo { get; set; } = 1;

        public Exception? FallaAlNumerar { get; set; }

        public Exception? FallaAlAgregar { get; set; }

        public Exception? FallaAlComprobar { get; set; }

        public bool GuardaAntesDeFallar { get; set; }

        public List<FacturaVenta> Agregadas { get; } = [];

        public Task<bool> ExisteComprobanteActivoAsync(
            string rutEmisor,
            TipoComprobante tipoComprobante,
            string serie,
            string numeroReal,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(Existe);
        }

        public Task<int> ObtenerSiguienteCorrelativoAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (FallaAlNumerar != null)
            {
                return Task.FromException<int>(FallaAlNumerar);
            }

            return Task.FromResult(SiguienteCorrelativo++);
        }

        public Task<bool> ExisteCorrelativoAsync(
            int numeroCorrelativo,
            CancellationToken cancellationToken = default)
        {
            if (FallaAlComprobar != null)
            {
                return Task.FromException<bool>(
                    FallaAlComprobar);
            }

            return Task.FromResult(
                Agregadas.Any(
                    f => f.NumeroCorrelativo == numeroCorrelativo));
        }

        public Task<FacturaVenta?> ObtenerActivaDelProyectoAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("El registro no consulta facturas guardadas.");

        public Task<bool> AgregarAsync(
            FacturaVenta factura,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!OtroLlegoPrimero &&
                (FallaAlAgregar == null || GuardaAntesDeFallar))
            {
                Agregadas.Add(factura);
            }

            if (FallaAlAgregar != null)
            {
                return Task.FromException<bool>(FallaAlAgregar);
            }

            return Task.FromResult(!OtroLlegoPrimero);
        }
    }

    private sealed class AlmacenamientoFalso :
        IServicioAlmacenamiento
    {
        public const string Referencia =
            "facturas-venta/0123456789abcdef0123456789abcdef.pdf";

        public List<ArchivoParaGuardar> Archivos { get; } = [];

        public List<string> Eliminados { get; } = [];

        public byte[] BytesRecibidos { get; private set; } = [];

        public Exception? Falla { get; set; }

        public Exception? FallaAlEliminar { get; set; }

        public Action? AlEmpezar { get; set; }

        public Action? AlTerminar { get; set; }

        public async Task<string> GuardarAsync(
            ArchivoParaGuardar archivo,
            CancellationToken cancellationToken = default)
        {
            if (Falla != null)
            {
                throw Falla;
            }

            AlEmpezar?.Invoke();

            using var copia = new MemoryStream();

            await archivo.Contenido.CopyToAsync(
                copia,
                cancellationToken);

            BytesRecibidos = copia.ToArray();

            Archivos.Add(archivo);

            AlTerminar?.Invoke();

            return Referencia;
        }

        public Task<ArchivoDescargado?> ObtenerAsync(
            string referencia,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task EliminarNoRegistradoAsync(
            string referencia,
            CancellationToken cancellationToken = default)
        {
            if (FallaAlEliminar != null)
            {
                throw FallaAlEliminar;
            }

            Eliminados.Add(referencia);

            return Task.CompletedTask;
        }
    }
}