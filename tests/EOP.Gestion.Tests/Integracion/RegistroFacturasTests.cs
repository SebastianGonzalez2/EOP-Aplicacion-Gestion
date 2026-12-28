using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T26: altas manuales de facturas (US-048 y US-068) que tienen que rechazarse, por HTTP a la app entera.
// Ninguna llega a guardar, así que alcanza con SQLite. Los caminos correctos, los códigos y los PDF guardados
// están en RegistroFacturasSqlServerTests.
public sealed class RegistroFacturasTests : IDisposable
{
    private const string RutEop = "214873040018";
    private const string MensajeRutEop = "El RUT de EOP no está configurado o no es válido.";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly CotizacionesHistoricasFalsas _cotizaciones = new();
    private readonly WebApplicationFactory<Program> _app;

    public RegistroFacturasTests() => _app = CrearApp(RutEop);

    public void Dispose()
    {
        _app.Dispose();
        _fabrica.Dispose();
    }

    // ---------- Campos obligatorios ----------

    [Fact]
    public async Task Venta_EnviadaVacia_PideTodosLosDatosYNoGuardaNada()
    {
        using HttpClient cliente = CrearCliente(_app, "Administrador");
        string ruta = Ruta("Venta", CrearProyecto());

        string html = await LeerRechazoAsync(await PublicarAsync(cliente, ruta, ruta, [], pdf: null));

        Assert.All(
            new[]
            {
                "Seleccioná un tipo de comprobante.", "Seleccioná el PDF original.", "Ingresá la fecha de emisión.",
                "Ingresá la serie.", "Ingresá el número del comprobante.", "Ingresá el importe.",
                "Seleccioná una moneda."
            },
            mensaje => Assert.Contains(mensaje, html));
        AssertNoSeGuardoNada();
    }

    [Theory]
    [InlineData("Venta", "TipoComprobante")]
    [InlineData("Venta", "FechaEmision")]
    [InlineData("Venta", "Serie")]
    [InlineData("Venta", "NumeroReal")]
    [InlineData("Venta", "Importe")]
    [InlineData("Venta", "Moneda")]
    [InlineData("Venta", "PdfOriginal")]
    [InlineData("Compra", "ProveedorId")]
    [InlineData("Compra", "TipoComprobante")]
    [InlineData("Compra", "FechaEmision")]
    [InlineData("Compra", "Serie")]
    [InlineData("Compra", "NumeroReal")]
    [InlineData("Compra", "Importe")]
    [InlineData("Compra", "Moneda")]
    [InlineData("Compra", "PdfOriginal")]
    public async Task FaltaUnSoloDato_MarcaEseCampoYNoGuardaNada(string categoria, string campo)
    {
        Dictionary<string, string> datos = DatosValidos(categoria);
        datos.Remove(campo);
        byte[]? pdf = campo == "PdfOriginal" ? null : PdfDePrueba.Crear();

        string html = await EnviarAsync(categoria, datos, pdf);

        Assert.Equal([campo], CamposConError(html));
        AssertNoSeGuardoNada();
    }

    // ---------- Datos mal formados ----------

    [Theory]
    [InlineData("Venta", "Importe", "abc")]
    [InlineData("Compra", "Importe", "abc")]
    // Con separador de miles es ambiguo, y con más de 10 decimales habría que redondear.
    [InlineData("Venta", "Importe", "1.500,50")]
    [InlineData("Compra", "Importe", "1,500.50")]
    [InlineData("Venta", "Importe", "1500.00000000001")]
    [InlineData("Venta", "FechaEmision", "2026-02-30")]
    [InlineData("Compra", "FechaEmision", "2026-02-30")]
    public async Task ValorQueNoSePuedeLeer_MarcaEseCampoYNoGuardaNada(string categoria, string campo, string valor)
    {
        Dictionary<string, string> datos = DatosValidos(categoria);
        datos[campo] = valor;

        string html = await EnviarAsync(categoria, datos, PdfDePrueba.Crear());

        Assert.Equal([campo], CamposConError(html));
        AssertNoSeGuardoNada();
    }

    // La compra ya tiene esta prueba sobre su validador (ValidarFacturaCompraTests).
    [Fact]
    public async Task Venta_NombreDePdfDemasiadoLargo_SeRechaza()
    {
        string html = await EnviarAsync(
            "Venta", DatosValidos("Venta"), PdfDePrueba.Crear(), new string('a', 247) + ".pdf");

        Assert.Contains("El nombre del archivo no puede superar los 250 caracteres.", html);
        AssertNoSeGuardoNada();
    }

    // ---------- Datos que pone el servidor ----------

    [Theory]
    [InlineData("Venta")]
    [InlineData("Compra")]
    public async Task SinElRutDeEopConfigurado_NoRegistra(string categoria)
    {
        using WebApplicationFactory<Program> sinRut = CrearApp(string.Empty);
        using HttpClient cliente = CrearCliente(sinRut, "Administrador");
        string ruta = Ruta(categoria, CrearProyecto());

        string html = await LeerRechazoAsync(
            await PublicarAsync(cliente, ruta, ruta, DatosValidos(categoria), PdfDePrueba.Crear()));

        Assert.Contains(MensajeRutEop, html);
        AssertNoSeGuardoNada();
    }

    [Fact]
    public async Task Venta_ConElRutDelClienteInvalido_NoRegistra()
    {
        // La base solo controla que sean 12 dígitos; el dígito verificador lo controla la aplicación (RNF-21).
        int clienteId = _fabrica.AgregarCliente("Cliente con RUT inválido", "215521750018", "+59899345678", activo: true);
        using HttpClient cliente = CrearCliente(_app, "Administrador");
        string ruta = Ruta("Venta", CrearProyecto(clienteId));

        string html = await LeerRechazoAsync(
            await PublicarAsync(cliente, ruta, ruta, DatosValidos("Venta"), PdfDePrueba.Crear()));

        Assert.Contains("El RUT del cliente no es válido.", html);
        AssertNoSeGuardoNada();
    }

    [Theory]
    [InlineData("Venta")]
    [InlineData("Compra")]
    public async Task EnvioAUnProyectoInexistente_Devuelve404SinSubirElPdf(string categoria)
    {
        using HttpClient cliente = CrearCliente(_app, "Supervisor");

        // El token se toma del formulario de un proyecto que sí existe.
        HttpResponseMessage respuesta = await PublicarAsync(
            cliente, Ruta(categoria, CrearProyecto()), Ruta(categoria, 999999),
            DatosValidos(categoria), PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        AssertNoSeGuardoNada();
    }

    // ---------- Sin permiso ----------

    [Theory]
    [InlineData("Venta")]
    [InlineData("Compra")]
    public async Task Operador_ConElFormularioCompletoYTokenValido_NoRegistra(string categoria)
    {
        using HttpClient cliente = CrearCliente(_app, "Operador");

        // Otra pantalla que el Operador sí puede abrir le da un token antifalsificación válido.
        HttpResponseMessage respuesta = await PublicarAsync(
            cliente, "/Clientes/Registrar", Ruta(categoria, CrearProyecto()),
            DatosValidos(categoria), PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        AssertNoSeGuardoNada();
    }

    // Con la autenticación real de la aplicación: sin cookie de sesión, todo pedido termina en Microsoft.
    [Theory]
    [InlineData("GET", "/FacturasVenta/Registrar/1")]
    [InlineData("POST", "/FacturasVenta/Registrar/1")]
    [InlineData("GET", "/FacturasCompra/Registrar/1")]
    [InlineData("POST", "/FacturasCompra/Registrar/1")]
    [InlineData("GET", "/PdfFacturas/VerVenta/1?facturaId=1")]
    [InlineData("GET", "/PdfFacturas/DescargarVenta/1?facturaId=1")]
    [InlineData("GET", "/PdfFacturas/VerCompra/1?facturaId=1")]
    [InlineData("GET", "/PdfFacturas/DescargarCompra/1?facturaId=1")]
    public async Task SinSesion_PideIniciarSesionYNoTocaElAlmacenamiento(string verbo, string ruta)
    {
        var azure = new AzureBlobSimulado();
        using var fabrica = new FabricaConEntraSimulado(
            configurarServiciosAdicionales: servicios =>
                servicios.AddSingleton<IServicioAlmacenamiento>(_ => azure.CrearServicio()));

        HttpResponseMessage respuesta =
            await fabrica.CrearNavegador().EnviarAsync(new HttpRequestMessage(new HttpMethod(verbo), ruta));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.NotEqual("localhost", respuesta.Headers.Location!.Host);
        Assert.Contains("authorize", respuesta.Headers.Location.AbsolutePath);
        Assert.Empty(azure.Pedidos);
    }

    // ---------- Envío del formulario (lo usa también RegistroFacturasSqlServerTests) ----------

    internal static Dictionary<string, string> DatosValidos(string categoria, int proveedorId = 1)
    {
        var datos = new Dictionary<string, string>
        {
            ["TipoComprobante"] = "111",
            ["FechaEmision"] = "2026-12-20",
            ["Serie"] = "a-01",
            ["NumeroReal"] = "12.345",
            ["Importe"] = "1500",
            ["Moneda"] = "1"
        };

        if (categoria == "Compra")
        {
            datos["ProveedorId"] = proveedorId.ToString();
        }

        return datos;
    }

    internal static string Ruta(string categoria, int proyectoId) => $"/Facturas{categoria}/Registrar/{proyectoId}";

    // Abre una pantalla para obtener el token antifalsificación y envía el formulario como multipart.
    internal static async Task<HttpResponseMessage> PublicarAsync(
        HttpClient cliente, string rutaDelToken, string ruta, Dictionary<string, string> datos, byte[]? pdf,
        string nombrePdf = "factura.pdf")
    {
        string token = Regex.Match(
            await cliente.GetStringAsync(rutaDelToken),
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);

        using var contenido = new MultipartFormDataContent();
        contenido.Add(new StringContent(token), "__RequestVerificationToken");

        foreach (var (nombre, valor) in datos)
        {
            contenido.Add(new StringContent(valor), nombre);
        }

        if (pdf != null)
        {
            contenido.Add(new ByteArrayContent(pdf), "PdfOriginal", nombrePdf);
        }

        return await cliente.PostAsync(ruta, contenido);
    }

    internal static HttpClient CrearCliente(WebApplicationFactory<Program> app, string rol)
    {
        HttpClient cliente = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);
        return cliente;
    }

    private async Task<string> EnviarAsync(
        string categoria, Dictionary<string, string> datos, byte[]? pdf, string nombrePdf = "factura.pdf")
    {
        using HttpClient cliente = CrearCliente(_app, "Administrador");
        string ruta = Ruta(categoria, CrearProyecto());

        return await LeerRechazoAsync(await PublicarAsync(cliente, ruta, ruta, datos, pdf, nombrePdf));
    }

    // Un envío rechazado vuelve a mostrar el formulario en lugar de redirigir a la ficha.
    private static async Task<string> LeerRechazoAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static string[] CamposConError(string html) =>
    [
        .. Regex.Matches(html, "<span[^>]*field-validation-error[^>]*data-valmsg-for=\"([^\"]+)\"")
            .Select(coincidencia => coincidencia.Groups[1].Value)
    ];

    private void AssertNoSeGuardoNada()
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        Assert.Empty(contexto.FacturasVenta);
        Assert.Empty(contexto.FacturasCompra);
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    private WebApplicationFactory<Program> CrearApp(string rutEop) =>
        _fabrica.WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration((_, configuracion) =>
                configuracion.AddInMemoryCollection(new Dictionary<string, string?> { ["Facturacion:RutEop"] = rutEop }))
            .ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton<IServicioCotizaciones>(_cotizaciones);
                servicios.AddSingleton<TimeProvider>(new RelojFijo(new DateTimeOffset(2026, 12, 23, 15, 0, 0, TimeSpan.Zero)));
            }));

    // Crea el proyecto y deja un proveedor con Id 1, el que usan los datos válidos de compra.
    private int CrearProyecto(int? clienteId = null)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        contexto.Proveedores.Add(DatosDePruebaProveedores.CrearProveedor());

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261222-REGISTRO-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra de prueba",
            ClienteId = clienteId ?? _fabrica.ClienteActivoId,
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
}
