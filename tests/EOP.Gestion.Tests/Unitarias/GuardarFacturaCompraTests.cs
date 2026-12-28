using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

// S5-T16 y S5-T17 (US-068): guardado de una factura de compra y manejo de sus fallas. Las validaciones están en ValidarFacturaCompraTests.
public class GuardarFacturaCompraTests
{
    private const string RutProveedor = "215521750017";
    private static readonly DateOnly FechaEmision = new(2026, 12, 20);

    private readonly ValidarFacturaCompraTests.FacturasFalsas _facturas = new();
    private readonly ValidarFacturaCompraTests.ProveedoresFalsos _proveedores = new() { Rut = RutProveedor };
    private readonly CotizacionesHistoricasFalsas _cotizaciones = new();
    private readonly AlmacenamientoFalso _almacenamiento = new();

    // 23/12/2026 a las 22:00 en Uruguay, que en UTC ya es el día 24.
    private readonly RelojFijo _reloj = new(new DateTimeOffset(2026, 12, 24, 1, 0, 0, TimeSpan.Zero));

    private Task<ResultadoGuardarFacturaCompra> GuardarAsync(
        Moneda moneda = Moneda.USD, DateOnly? fechaEmision = null, decimal importe = 1500.25m, CancellationToken cancelacion = default) =>
        new GuardarFacturaCompra(
            new ValidarFacturaCompra(_facturas, _proveedores, new ValidarFacturaCompraTests.EstructuraFalsa()),
            _facturas, _proveedores, _cotizaciones, () => _almacenamiento, _reloj)
        .EjecutarAsync(
            new DatosFacturaCompraDto
            {
                ProyectoId = 3,
                RutReceptor = "214873040018",
                ProveedorId = ValidarFacturaCompraTests.ProveedorId,
                TipoComprobante = TipoComprobante.NotaCreditoEFactura,
                FechaEmision = fechaEmision ?? FechaEmision,
                Serie = "a-01",
                NumeroReal = "00.123",
                Importe = importe,
                Moneda = moneda,
                NombrePdf = @"C:\compras\Factura Fivisa.pdf",
                ContenidoPdf = new MemoryStream(PdfDePrueba.Crear())
            },
            cancelacion);

    [Theory]
    [InlineData(Moneda.UYU)]
    [InlineData(Moneda.USD)]
    public async Task DatosValidos_GuardaLaFacturaCompletaConSuCotizacion(Moneda moneda)
    {
        var publicacion = new DateOnly(2026, 12, 18);
        _cotizaciones.Responder = fecha => new CotizacionUsd(40.123456m, publicacion, fecha);
        _proveedores.Rut = "21.552.175-0017";
        _facturas.SiguienteCorrelativo = 10000;

        ResultadoGuardarFacturaCompra resultado = await GuardarAsync(moneda);

        Assert.Empty(resultado.Errores);
        Assert.Equal("FC-10000", resultado.Codigo);
        FacturaCompra factura = Assert.Single(_facturas.Agregadas);
        Assert.Equal(("FC-10000", 10000), (factura.Codigo, factura.NumeroCorrelativo));
        Assert.Equal((3, ValidarFacturaCompraTests.ProveedorId), (factura.ProyectoId, factura.ProveedorId));
        Assert.Equal((TipoComprobante.NotaCreditoEFactura, FechaEmision), (factura.TipoComprobante, factura.FechaEmision));
        Assert.Equal((RutProveedor, "A01", "00123"), (factura.RutEmisor, factura.Serie, factura.NumeroReal));
        Assert.Equal((1500.25m, moneda), (factura.Importe, factura.Moneda));
        Assert.Equal((40.123456m, publicacion), (factura.CotizacionAplicada, factura.FechaCotizacionAplicada));
        Assert.Equal((AlmacenamientoFalso.Referencia, "Factura Fivisa.pdf"), (factura.ReferenciaPdf, factura.NombrePdf));
        Assert.Equal([FechaEmision], _cotizaciones.FechasConsultadas);
    }

    [Fact]
    public async Task Pdf_SeSubeCompletoALaCarpetaDeCompras()
    {
        await GuardarAsync();

        ArchivoParaGuardar archivo = Assert.Single(_almacenamiento.Archivos);
        Assert.Equal(("facturas-compra", "application/pdf"), (archivo.Carpeta, archivo.TipoContenido));
        Assert.Equal(PdfDePrueba.Crear().Length, _almacenamiento.BytesRecibidos);
    }

    [Fact]
    public async Task DatosInvalidos_NoConsultaLaCotizacionNiGuardaNada()
    {
        ResultadoGuardarFacturaCompra resultado = await GuardarAsync(importe: 0);

        Assert.Equal("Importe", Assert.Single(resultado.Errores).Key);
        Assert.Empty(_cotizaciones.FechasConsultadas);
        ComprobarQueNoSeGuardoNada(resultado);
    }

    [Fact]
    public async Task SinPublicacion_SeRechaza()
    {
        _cotizaciones.Responder = _ => null;

        await ComprobarRechazoPorCotizacionAsync(GuardarFacturaCompra.MensajeSinCotizacion);
    }

    [Fact]
    public async Task FallaDelServicioDeCotizaciones_SeRechazaConElMotivo()
    {
        var falla = new CotizacionNoDisponibleException(MotivoCotizacionNoDisponible.TiempoDeEsperaAgotado, null);
        _cotizaciones.Responder = _ => throw falla;

        await ComprobarRechazoPorCotizacionAsync("No se guardó la factura. " + falla.Message);
    }

    [Theory]
    [InlineData("40.12345678901", false)]
    [InlineData("40.5", true)]
    public async Task CotizacionQueNoSePuedeGuardarExacta_SeRechaza(string valor, bool perdioPrecision)
    {
        decimal cotizacion = decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);
        _cotizaciones.Responder = fecha => new CotizacionUsd(cotizacion, fecha, fecha, perdioPrecision);

        await ComprobarRechazoPorCotizacionAsync(GuardarFacturaCompra.MensajeCotizacionNoGuardable);
    }

    [Theory]
    [InlineData(23, true)]
    [InlineData(24, false)]
    public async Task FechaDeEmision_SeComparaConElDiaDeUruguay(int dia, bool seGuarda)
    {
        ResultadoGuardarFacturaCompra resultado = await GuardarAsync(fechaEmision: new DateOnly(2026, 12, dia));

        if (seGuarda)
        {
            Assert.Empty(resultado.Errores);
            return;
        }

        Assert.Equal(GuardarFacturaCompra.MensajeFechaFutura, resultado.Errores["FechaEmision"]);
        ComprobarQueNoSeGuardoNada(resultado);
    }

    [Fact]
    public async Task ComprobanteRegistradoALaVezPorOtraPersona_SeInformaComoDuplicado()
    {
        _facturas.OtroLlegoPrimero = true;

        ResultadoGuardarFacturaCompra resultado = await GuardarAsync();

        Assert.Null(resultado.Codigo);
        Assert.Equal(ValidarFacturaCompra.MensajeDuplicado, resultado.Errores["NumeroReal"]);
        Assert.Equal([AlmacenamientoFalso.Referencia], _almacenamiento.Eliminados);
        Assert.Null(resultado.ReferenciaSinAsociar);
    }

    // ---------- Fallas técnicas (S5-T17) ----------

    public static TheoryData<Exception> FallasDelAlmacenamiento => new()
    {
        new AlmacenamientoNoDisponibleException("sin conexión", null),
        new InvalidOperationException("falta configurar el almacenamiento")
    };

    [Theory]
    [MemberData(nameof(FallasDelAlmacenamiento))]
    public async Task FallaElAlmacenamiento_LoInformaYNoGuardaLaFactura(Exception falla)
    {
        _almacenamiento.Falla = falla;

        ResultadoGuardarFacturaCompra resultado = await GuardarAsync();

        ComprobarFalla(resultado, GuardarFacturaCompra.MensajeAlmacenamientoNoDisponible, falla);
        ComprobarQueNoSeGuardoNada(resultado);
        Assert.Equal(1, _facturas.SiguienteCorrelativo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FallaLaBase_LoInformaYBorraElPdfSubido(bool alNumerar)
    {
        var falla = new TimeoutException();
        if (alNumerar)
        {
            _facturas.FallaAlNumerar = falla;
        }
        else
        {
            _facturas.FallaAlAgregar = falla;
        }

        ResultadoGuardarFacturaCompra resultado = await GuardarAsync();

        ComprobarFalla(resultado, GuardarFacturaCompra.MensajeFallaAlRegistrar, falla);
        Assert.Equal([AlmacenamientoFalso.Referencia], _almacenamiento.Eliminados);
        Assert.Null(resultado.ReferenciaSinAsociar);
    }

    [Fact]
    public async Task LaBaseFallaDespuesDeGuardar_ConservaElPdfEInformaElCodigo()
    {
        _facturas.FallaAlAgregar = new TimeoutException();
        _facturas.GuardaAntesDeFallar = true;

        ResultadoGuardarFacturaCompra resultado = await GuardarAsync();

        Assert.Empty(resultado.Errores);
        Assert.Equal("FC-0001", resultado.Codigo);
        Assert.Empty(_almacenamiento.Eliminados);
    }

    [Fact]
    public async Task LaBaseNoRespondeAlComprobar_ConservaElPdfYDevuelveSuReferencia()
    {
        var falla = new TimeoutException();
        _facturas.FallaAlAgregar = falla;
        _facturas.FallaAlComprobar = new InvalidOperationException();

        ResultadoGuardarFacturaCompra resultado = await GuardarAsync();

        ComprobarFalla(resultado, GuardarFacturaCompra.MensajeSinConfirmar, falla);
        Assert.Empty(_almacenamiento.Eliminados);
        Assert.Equal(AlmacenamientoFalso.Referencia, resultado.ReferenciaSinAsociar);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NoSePuedeBorrarElPdf_ConservaElMotivoYDevuelveLaReferencia(bool duplicado)
    {
        _facturas.OtroLlegoPrimero = duplicado;
        _facturas.FallaAlAgregar = duplicado ? null : new TimeoutException();
        _almacenamiento.FallaAlEliminar = new AlmacenamientoNoDisponibleException("sin conexión", null);

        ResultadoGuardarFacturaCompra resultado = await GuardarAsync();

        Assert.Equal(
            duplicado ? ValidarFacturaCompra.MensajeDuplicado : GuardarFacturaCompra.MensajeFallaAlRegistrar,
            Assert.Single(resultado.Errores).Value);
        Assert.Equal(AlmacenamientoFalso.Referencia, resultado.ReferenciaSinAsociar);
    }

    [Fact]
    public async Task LaSubidaNoSeCancelaAMitadDeCamino()
    {
        using var cancelacion = new CancellationTokenSource();
        _almacenamiento.AlEmpezar = cancelacion.Cancel;

        Assert.Equal("FC-0001", (await GuardarAsync(cancelacion: cancelacion.Token)).Codigo);
    }

    private static void ComprobarFalla(ResultadoGuardarFacturaCompra resultado, string mensaje, Exception falla)
    {
        Assert.Null(resultado.Codigo);
        Assert.Equal((GuardarFacturaCompra.ClaveErrorGuardado, mensaje), (Assert.Single(resultado.Errores).Key, resultado.Errores.Values.Single()));
        Assert.Equal(falla.GetType().Name, resultado.TipoDeFalla);
    }

    [Fact]
    public async Task CancelarDespuesDeSubirElPdf_TerminaElRegistro()
    {
        using var cancelacion = new CancellationTokenSource();
        _almacenamiento.AlTerminar = cancelacion.Cancel;

        Assert.Equal("FC-0001", (await GuardarAsync(cancelacion: cancelacion.Token)).Codigo);
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompraEnUyu_SinCotizacionHistorica_NoSeGuarda(
    bool fallaServicio)
    {
        var falla = new CotizacionNoDisponibleException(
            MotivoCotizacionNoDisponible.FallaDeConexion,
            null);

        // Probamos tanto la ausencia de publicación
        // como una falla del servicio externo.
        _cotizaciones.Responder = _ =>
        {
            if (fallaServicio)
            {
                throw falla;
            }

            return null;
        };

        ResultadoGuardarFacturaCompra resultado =
            await GuardarAsync(moneda: Moneda.UYU);

        string mensajeEsperado = fallaServicio
            ? "No se guardó la factura. " + falla.Message
            : GuardarFacturaCompra.MensajeSinCotizacion;

        Assert.Equal(
            mensajeEsperado,
            resultado.Errores[GuardarFacturaCompra.ClaveErrorCotizacion]);

        Assert.Equal(
            new[] { FechaEmision },
            _cotizaciones.FechasConsultadas);

        ComprobarQueNoSeGuardoNada(resultado);
    }


    private async Task ComprobarRechazoPorCotizacionAsync(string mensaje)
    {
        ResultadoGuardarFacturaCompra resultado = await GuardarAsync();

        Assert.Equal(mensaje, resultado.Errores[GuardarFacturaCompra.ClaveErrorCotizacion]);
        ComprobarQueNoSeGuardoNada(resultado);
    }

    private void ComprobarQueNoSeGuardoNada(ResultadoGuardarFacturaCompra resultado)
    {
        Assert.Null(resultado.Codigo);
        Assert.Empty(_almacenamiento.Archivos);
        Assert.Empty(_facturas.Agregadas);
    }

    private sealed class AlmacenamientoFalso : IServicioAlmacenamiento
    {
        public const string Referencia = "facturas-compra/0123456789abcdef0123456789abcdef.pdf";

        public List<ArchivoParaGuardar> Archivos { get; } = [];
        public long BytesRecibidos { get; private set; }
        public Exception? Falla { get; set; }
        public Action? AlEmpezar { get; set; }
        public Action? AlTerminar { get; set; }
        public Exception? FallaAlEliminar { get; set; }
        public List<string> Eliminados { get; } = [];

        public async Task<string> GuardarAsync(ArchivoParaGuardar archivo, CancellationToken cancellationToken = default)
        {
            if (Falla != null)
            {
                throw Falla;
            }

            AlEmpezar?.Invoke();
            using var copia = new MemoryStream();
            await archivo.Contenido.CopyToAsync(copia, cancellationToken);
            BytesRecibidos = copia.Length;
            Archivos.Add(archivo);
            AlTerminar?.Invoke();
            return Referencia;
        }

        public Task<ArchivoDescargado?> ObtenerAsync(string referencia, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task EliminarNoRegistradoAsync(string referencia, CancellationToken cancellationToken = default)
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
