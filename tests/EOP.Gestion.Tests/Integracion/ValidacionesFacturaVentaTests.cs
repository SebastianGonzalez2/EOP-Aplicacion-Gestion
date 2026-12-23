using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

public class ValidacionesFacturaVentaTests : IDisposable
{
    // RUT utilizado exclusivamente en las pruebas.
    private const string RutEmisorPrueba = "010000010011";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba
        _fabrica = new();

    private readonly WebApplicationFactory<Program>
        _fabricaConfigurada;

    public ValidacionesFacturaVentaTests()
    {
        _fabricaConfigurada = _fabrica.WithWebHostBuilder(
            builder => builder.ConfigureAppConfiguration(
                (_, configuracion) =>
                {
                    configuracion.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Facturacion:RutEop"] = RutEmisorPrueba
                        });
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

        string html = await EnviarAsync(
            segundoProyecto,
            DatosValidos(),
            PdfDePrueba.Crear());

        if (eliminada)
        {
            Assert.DoesNotContain(
                "Ya existe una factura de venta activa", html);

            Assert.Contains(
                "El guardado de facturas todavía no está disponible.",
                html);
        }
        else
        {
            Assert.Contains(
                "Ya existe una factura de venta activa con ese comprobante.",
                html);
        }

        // No se crean nuevas facturas durante la validación.
        Assert.Equal(1, ContarFacturas());
    }

    [Fact]
    public async Task DatosValidos_SuperanLasValidaciones()
    {
        int proyectoId = CrearProyecto();

        string html = await EnviarAsync(
            proyectoId,
            DatosValidos(),
            PdfDePrueba.Crear());

        // Mensaje provisional de la S5-T13.
        Assert.Contains(
            "El guardado de facturas todavía no está disponible.",
            html);

        Assert.Equal(0, ContarFacturas());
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

    private async Task<string> EnviarAsync(
        int proyectoId,
        Dictionary<string, string> datos,
        byte[]? pdf,
        string nombreArchivo = "factura.pdf")
    {
        using HttpClient cliente =
            _fabricaConfigurada.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false,
                    BaseAddress = new Uri("https://localhost")
                });

        cliente.DefaultRequestHeaders.Add(
            FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol,
            "Administrador");

        string ruta = $"/FacturasVenta/Registrar/{proyectoId}";

        string formulario = await cliente.GetStringAsync(ruta);

        string token = Regex.Match(
            formulario,
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")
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

        HttpResponseMessage respuesta =
            await cliente.PostAsync(ruta, contenido);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(
            await respuesta.Content.ReadAsStringAsync());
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
        using IServiceScope alcance =
            _fabricaConfigurada.Services.CreateScope();

        EopDbContext contexto =
            alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        return contexto.FacturasVenta.Count();
    }
}