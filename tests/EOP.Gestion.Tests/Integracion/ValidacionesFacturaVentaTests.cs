using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Facturacion;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EOP.Gestion.Tests.Integracion;

public class ValidacionesFacturaVentaTests : IDisposable
{
    // RUT utilizado exclusivamente en las pruebas.
    private const string RutEmisorPrueba = "010000010011";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba
        _fabrica = new();

    private readonly CotizacionesHistoricasFalsas _cotizaciones = new();

    private readonly FallasDeLaBase _fallas = new();

    private readonly WebApplicationFactory<Program>
        _fabricaConfigurada;

    public ValidacionesFacturaVentaTests()
    {
        _fabricaConfigurada = _fabrica.WithWebHostBuilder(
            builder => builder
                .ConfigureAppConfiguration(
                    (_, configuracion) =>
                    {
                        configuracion.AddInMemoryCollection(
                            new Dictionary<string, string?>
                            {
                                ["Facturacion:RutEop"] = RutEmisorPrueba
                            });
                    })
                .ConfigureTestServices(servicios =>
                {
                    servicios.AddSingleton<IServicioCotizaciones>(
                        _cotizaciones);

                    servicios.AddSingleton(_fallas);

                    servicios.AddScoped<
                        IRepositorioFacturasVenta,
                        RepositorioSinSecuencia>();

                    servicios.AddSingleton<TimeProvider>(
                        new RelojFijo(
                            new DateTimeOffset(
                                2026, 12, 23, 15, 0, 0,
                                TimeSpan.Zero)));
                }));
    }

    public void Dispose()
    {
        _fabricaConfigurada.Dispose();
        _fabrica.Dispose();
    }

    [Theory]
    [InlineData("Importe", "0")]
    [InlineData("Importe", "-1500")]
    [InlineData("Moneda", "999")]
    [InlineData("TipoComprobante", "999")]
    [InlineData("Serie", "---")]
    [InlineData("NumeroReal", "...")]
    public async Task DatosInvalidos_ElServidorLosRechaza(
        string campo, string valor)
    {
        int proyectoId = CrearProyecto();

        Dictionary<string, string> datos = DatosValidos();
        datos[campo] = valor;

        string html = await EnviarAsync(
            proyectoId, datos, PdfDePrueba.Crear());

        Assert.Matches(
            $"<span[^>]*field-validation-error[^>]*data-valmsg-for=\"{campo}\"",
            html);

        Assert.Equal(0, ContarFacturas());
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    [Fact]
    public async Task SinPdf_ElServidorLoRechaza()
    {
        int proyectoId = CrearProyecto();

        string html = await EnviarAsync(
            proyectoId, DatosValidos(), null);

        Assert.Contains("Seleccioná el PDF original.", html);
        Assert.Equal(0, ContarFacturas());
    }

    [Fact]
    public async Task PdfFalso_ElServidorLoRechaza()
    {
        int proyectoId = CrearProyecto();

        byte[] archivoFalso = Encoding.ASCII.GetBytes(
            "%PDF-1.4\nDocumento falso\n%%EOF");

        string html = await EnviarAsync(
            proyectoId, DatosValidos(), archivoFalso);

        Assert.Contains("Seleccioná un PDF válido", html);
        Assert.Equal(0, ContarFacturas());
    }

    [Fact]
    public async Task ExtensionIncorrecta_ElServidorLaRechaza()
    {
        int proyectoId = CrearProyecto();

        string html = await EnviarAsync(
            proyectoId,
            DatosValidos(),
            PdfDePrueba.Crear(),
            "factura.txt");

        Assert.Contains(
            "El archivo debe estar en formato PDF.", html);

        Assert.Equal(0, ContarFacturas());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ComprobanteDuplicado_SeControlaSoloEntreActivas(
        bool eliminada)
    {
        int primerProyecto = CrearProyecto(1);
        int segundoProyecto = CrearProyecto(2);

        AgregarFacturaExistente(primerProyecto, eliminada);

        using HttpClient cliente = CrearCliente("Administrador");

        HttpResponseMessage respuesta = await PublicarAsync(
            cliente,
            segundoProyecto,
            DatosValidos(),
            PdfDePrueba.Crear());

        if (eliminada)
        {
            Assert.Equal(
                HttpStatusCode.Redirect,
                respuesta.StatusCode);

            Assert.Equal(2, ContarFacturas());

            Assert.Equal(
                new[] { "FV-0001", "FV-0002" },
                ObtenerFacturas().Select(f => f.Codigo));

            Assert.Single(_fabrica.Azure.Pedidos);
        }
        else
        {
            string html = WebUtility.HtmlDecode(
                await respuesta.Content.ReadAsStringAsync());

            Assert.Contains(
                "Ya existe una factura de venta activa con ese comprobante.",
                html);

            Assert.Equal(1, ContarFacturas());

            Assert.Empty(_fabrica.Azure.Pedidos);
        }
    }

    // S5-T13: el formulario válido guarda la factura completa,
    // conserva los datos originales y vuelve a la ficha del proyecto.
    [Theory]
    [InlineData("Administrador", Moneda.UYU)]
    [InlineData("Supervisor", Moneda.USD)]
    public async Task DatosValidos_GuardanLaFacturaCompleta(
        string rol, Moneda moneda)
    {
        int proyectoId = CrearProyecto();

        var fechaPublicacion = new DateOnly(2026, 12, 18);

        _cotizaciones.Responder = fecha =>
            new CotizacionUsd(
                40.123456m,
                fechaPublicacion,
                fecha);

        Dictionary<string, string> datos = DatosValidos();

        datos["Moneda"] = ((int)moneda).ToString();

        // Intentamos modificar datos automáticos desde el navegador.
        // El servidor no debe aceptar ninguno de estos cambios.
        datos["ProyectoId"] = "999999";
        datos["ClienteId"] = _fabrica.ClienteInactivoId.ToString();
        datos["RutEmisor"] = "000000000000";
        datos["RutReceptor"] = "000000000000";

        byte[] pdf = PdfDePrueba.Crear();

        using HttpClient cliente = CrearCliente(rol);

        HttpResponseMessage respuesta = await PublicarAsync(
            cliente,
            proyectoId,
            datos,
            pdf);

        Assert.Equal(
            HttpStatusCode.Redirect,
            respuesta.StatusCode);

        string destino = respuesta.Headers.Location!.ToString();

        Assert.Equal(
            $"/Proyectos/Detalle/{proyectoId}?seccion=FacturasDeVenta",
            destino);

        string html = WebUtility.HtmlDecode(
            await cliente.GetStringAsync(destino));

        Assert.Contains(
            "La factura de venta FV-0001 se registró correctamente.",
            html);

        FacturaVenta factura = Assert.Single(ObtenerFacturas());

        Assert.Equal("FV-0001", factura.Codigo);
        Assert.Equal(proyectoId, factura.ProyectoId);
        Assert.Equal(_fabrica.ClienteActivoId, factura.ClienteId);
        Assert.Equal(RutEmisorPrueba, factura.RutEmisor);
        Assert.Equal("215521750017", factura.RutReceptor);
        Assert.Equal(TipoComprobante.EFactura, factura.TipoComprobante);
        Assert.Equal(new DateOnly(2026, 12, 22), factura.FechaEmision);
        Assert.Equal("A01", factura.Serie);
        Assert.Equal("12345", factura.NumeroReal);
        Assert.Equal(1500m, factura.Importe);
        Assert.Equal(moneda, factura.Moneda);
        Assert.Equal("factura.pdf", factura.NombrePdf);
        Assert.False(factura.Eliminada);

        Assert.Matches(
            "^facturas-venta/[0-9a-f]{32}\\.pdf$",
            factura.ReferenciaPdf);

        if (moneda == Moneda.USD)
        {
            Assert.Equal(40.123456m, factura.CotizacionAplicada);

            Assert.Equal(
                fechaPublicacion,
                factura.FechaCotizacionAplicada);

            Assert.Equal(
                new[] { new DateOnly(2026, 12, 22) },
                _cotizaciones.FechasConsultadas);
        }
        else
        {
            Assert.Null(factura.CotizacionAplicada);
            Assert.Null(factura.FechaCotizacionAplicada);
            Assert.Empty(_cotizaciones.FechasConsultadas);
        }

        var pedido = Assert.Single(_fabrica.Azure.Pedidos);

        Assert.Equal(HttpMethod.Put, pedido.Metodo);

        Assert.Equal(pdf, pedido.Cuerpo);
    }

    [Fact]
    public async Task FacturaEnUsdSinCotizacion_NoGuardaNada()
    {
        int proyectoId = CrearProyecto();

        _cotizaciones.Responder = _ => null;

        Dictionary<string, string> datos = DatosValidos();

        datos["Moneda"] = "2";

        string html = await EnviarAsync(
            proyectoId,
            datos,
            PdfDePrueba.Crear());

        Assert.Contains(
            GuardarFacturaVenta.MensajeSinCotizacion,
            html);

        Assert.Equal(0, ContarFacturas());

        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    [Fact]
    public async Task AzureNoDisponible_NoRegistraLaFactura()
    {
        int proyectoId = CrearProyecto();

        _fabrica.Azure.Responder = _ =>
            AzureBlobSimulado.Respuesta(
                HttpStatusCode.ServiceUnavailable,
                "ServerBusy");

        string html = await EnviarAsync(
            proyectoId,
            DatosValidos(),
            PdfDePrueba.Crear());

        Assert.Contains(
            GuardarFacturaVenta.MensajeAlmacenamientoNoDisponible,
            html);

        Assert.Equal(0, ContarFacturas());
    }

    [Fact]
    public async Task FallaAlGuardarEnSql_EliminaElPdfNoRegistrado()
    {
        int proyectoId = CrearProyecto();

        _fallas.AlAgregar =
            new TimeoutException("detalle interno de la base");

        _fabrica.Azure.Responder = pedido =>
            AzureBlobSimulado.Respuesta(
                pedido.Metodo == HttpMethod.Delete
                    ? HttpStatusCode.Accepted
                    : HttpStatusCode.Created);

        string html = await EnviarAsync(
            proyectoId,
            DatosValidos(),
            PdfDePrueba.Crear());

        Assert.Contains(
            GuardarFacturaVenta.MensajeFallaAlRegistrar,
            html);

        Assert.DoesNotContain(
            "detalle interno de la base",
            html);

        Assert.Equal(0, ContarFacturas());

        Assert.Equal(
            new[] { HttpMethod.Put, HttpMethod.Delete },
            _fabrica.Azure.Pedidos.Select(p => p.Metodo));

        Assert.Equal(
            _fabrica.Azure.Pedidos[0].Direccion.AbsolutePath,
            _fabrica.Azure.Pedidos[1].Direccion.AbsolutePath);

        Assert.Contains(
            _fabrica.Logs.Entradas,
            entrada =>
                entrada.Nivel == LogLevel.Error &&
                entrada.Valores.Contains("TipoError=TimeoutException"));
    }

    private static Dictionary<string, string> DatosValidos()
    {
        return new Dictionary<string, string>
        {
            ["TipoComprobante"] = "111",
            ["FechaEmision"] = "2026-12-22",
            ["Serie"] = "a-01",
            ["NumeroReal"] = "12.345",
            ["Importe"] = "1500",
            ["Moneda"] = "1"
        };
    }

    private HttpClient CrearCliente(string rol)
    {
        HttpClient cliente =
            _fabricaConfigurada.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false,
                    BaseAddress = new Uri("https://localhost")
                });

        cliente.DefaultRequestHeaders.Add(
            FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol,
            rol);

        return cliente;
    }

    private async Task<string> EnviarAsync(
        int proyectoId,
        Dictionary<string, string> datos,
        byte[]? pdf,
        string nombreArchivo = "factura.pdf")
    {
        using HttpClient cliente = CrearCliente("Administrador");

        HttpResponseMessage respuesta = await PublicarAsync(
            cliente,
            proyectoId,
            datos,
            pdf,
            nombreArchivo);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(
            await respuesta.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> PublicarAsync(
        HttpClient cliente,
        int proyectoId,
        Dictionary<string, string> datos,
        byte[]? pdf,
        string nombreArchivo = "factura.pdf")
    {
        string ruta = $"/FacturasVenta/Registrar/{proyectoId}";

        string formulario = await cliente.GetStringAsync(ruta);

        string token = Regex.Match(
            formulario,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")
            .Groups[1].Value;

        Assert.NotEmpty(token);

        using var contenido = new MultipartFormDataContent();

        contenido.Add(
            new StringContent(token),
            "__RequestVerificationToken");

        foreach (var dato in datos)
        {
            contenido.Add(
                new StringContent(dato.Value),
                dato.Key);
        }

        if (pdf != null)
        {
            contenido.Add(
                new ByteArrayContent(pdf),
                "PdfOriginal",
                nombreArchivo);
        }

        return await cliente.PostAsync(ruta, contenido);
    }

    private int CrearProyecto(int correlativo = 1)
    {
        using IServiceScope alcance =
            _fabricaConfigurada.Services.CreateScope();

        EopDbContext contexto =
            alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var proyecto = new Proyecto
        {
            Codigo = $"PRO-20261222-FACTURAS-{correlativo:D4}",
            NumeroCorrelativo = correlativo,
            Nombre = $"Obra de prueba {correlativo}",
            ClienteId = _fabrica.ClienteActivoId,
            TipoProyectoId = _fabrica.TipoProyectoId,
            ResponsableId = _fabrica.UsuarioActivoId,
            FechaInicio = new DateOnly(2026, 12, 22),
            FechaEstimadaFinalizacion = new DateOnly(2027, 2, 20),
            FechaCreacion = new DateTime(2026, 12, 22)
        };

        proyecto.IncorporarParticipante(_fabrica.UsuarioActivoId);

        contexto.Proyectos.Add(proyecto);
        contexto.SaveChanges();

        return proyecto.Id;
    }

    private void AgregarFacturaExistente(
        int proyectoId, bool eliminada)
    {
        using IServiceScope alcance =
            _fabricaConfigurada.Services.CreateScope();

        EopDbContext contexto =
            alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var factura = new FacturaVenta(
            1,
            proyectoId,
            _fabrica.ClienteActivoId,
            TipoComprobante.EFactura,
            new DateOnly(2026, 12, 22),
            "A01",
            "12345",
            1500m,
            Moneda.UYU,
            RutEmisorPrueba,
            "215521750017",
            null,
            null,
            "facturas/prueba.pdf",
            "factura.pdf");

        contexto.FacturasVenta.Add(factura);

        contexto.Entry(factura)
            .Property(f => f.Eliminada)
            .CurrentValue = eliminada;

        contexto.SaveChanges();
    }

    private int ContarFacturas()
    {
        return ObtenerFacturas().Count;
    }

    private List<FacturaVenta> ObtenerFacturas()
    {
        using IServiceScope alcance =
            _fabricaConfigurada.Services.CreateScope();

        EopDbContext contexto =
            alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        return contexto.FacturasVenta
            .OrderBy(f => f.Id)
            .ToList();
    }

    private sealed class FallasDeLaBase
    {
        public Exception? AlAgregar { get; set; }
    }

    // SQLite no tiene secuencias de SQL Server.
    // Reemplazamos únicamente la numeración en estas pruebas.
    // La secuencia real se comprueba en las pruebas de SQL Server.
    private sealed class RepositorioSinSecuencia(
        EopDbContext contexto,
        FallasDeLaBase fallas) : IRepositorioFacturasVenta
    {
        private readonly RepositorioFacturasVenta _real =
            new(contexto);

        public Task<int> ObtenerSiguienteCorrelativoAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                contexto.FacturasVenta.Count() + 1);
        }

        public Task<bool> ExisteComprobanteActivoAsync(
            string rutEmisor,
            TipoComprobante tipoComprobante,
            string serie,
            string numeroReal,
            CancellationToken cancellationToken = default)
        {
            return _real.ExisteComprobanteActivoAsync(
                rutEmisor,
                tipoComprobante,
                serie,
                numeroReal,
                cancellationToken);
        }

        public Task<bool> ExisteCorrelativoAsync(
            int numeroCorrelativo,
            CancellationToken cancellationToken = default)
        {
            return _real.ExisteCorrelativoAsync(
                numeroCorrelativo,
                cancellationToken);
        }

        public Task<FacturaVenta?> ObtenerActivaDelProyectoAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default) =>
            _real.ObtenerActivaDelProyectoAsync(proyectoId, facturaId, cancellationToken);

        public Task<bool> AgregarAsync(
            FacturaVenta factura,
            CancellationToken cancellationToken = default)
        {
            if (fallas.AlAgregar != null)
            {
                return Task.FromException<bool>(
                    fallas.AlAgregar);
            }

            return _real.AgregarAsync(
                factura,
                cancellationToken);
        }
    }
}