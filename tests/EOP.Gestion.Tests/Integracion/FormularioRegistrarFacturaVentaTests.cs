using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T11: pruebas del formulario de registro manual
// de facturas de venta (US-048).
public class FormularioRegistrarFacturaVentaTests : IDisposable
{
    private readonly FormularioCrearProyectoTests.FabricaDePrueba
        _fabrica = new();

    public void Dispose()
    {
        _fabrica.Dispose();
    }

    [Theory]
    [InlineData("Administrador")]
    [InlineData("Supervisor")]
    public async Task Formulario_MuestraDatosAutomaticos(string rol)
    {
        int proyectoId = CrearProyecto();

        using HttpClient cliente = CrearCliente(rol);

        HttpResponseMessage respuesta = await cliente.GetAsync(
            $"/FacturasVenta/Registrar/{proyectoId}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        string html = WebUtility.HtmlDecode(
            await respuesta.Content.ReadAsStringAsync());

        Assert.Contains("Registrar factura de venta", html);
        Assert.Contains("value=\"Obra de prueba\"", html);
        Assert.Contains("value=\"Cliente activo\"", html);
        Assert.Contains("value=\"215521750017\"", html);
        Assert.Contains("value=\"EOP\"", html);
    }

    [Fact]
    public async Task Formulario_OfreceLosSeisTiposDeComprobante()
    {
        int proyectoId = CrearProyecto();

        using HttpClient cliente = CrearCliente("Administrador");

        string html = await cliente.GetStringAsync(
            $"/FacturasVenta/Registrar/{proyectoId}");

        string selector = Regex.Match(
            html,
            "<select[^>]*id=\"TipoComprobante\".*?</select>",
            RegexOptions.Singleline).Value;

        Assert.NotEmpty(selector);

        foreach (int tipo in new[] { 101, 102, 103, 111, 112, 113 })
        {
            Assert.Contains($"value=\"{tipo}\"", selector);
        }
    }

    [Fact]
    public async Task Formulario_PermiteAdjuntarPdf()
    {
        int proyectoId = CrearProyecto();

        using HttpClient cliente = CrearCliente("Administrador");

        string html = await cliente.GetStringAsync(
            $"/FacturasVenta/Registrar/{proyectoId}");

        Assert.Contains("multipart/form-data", html);
        Assert.Contains("type=\"file\"", html);
        Assert.Contains("name=\"PdfOriginal\"", html);
        Assert.Contains("registrar-factura-venta.js", html);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Operador_NoPuedeRegistrarFacturas(string verbo)
    {
        int proyectoId = CrearProyecto();

        using HttpClient cliente = CrearCliente("Operador");

        using var solicitud = new HttpRequestMessage(
            new HttpMethod(verbo),
            $"/FacturasVenta/Registrar/{proyectoId}");

        HttpResponseMessage respuesta =
            await cliente.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task ProyectoInexistente_Devuelve404()
    {
        using HttpClient cliente = CrearCliente("Administrador");

        HttpResponseMessage respuesta = await cliente.GetAsync(
            "/FacturasVenta/Registrar/999999");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task RegistrarPost_SinTokenEsRechazado()
    {
        int proyectoId = CrearProyecto();

        using HttpClient cliente = CrearCliente("Supervisor");

        using var contenido = new FormUrlEncodedContent(
            new Dictionary<string, string>());

        HttpResponseMessage respuesta = await cliente.PostAsync(
            $"/FacturasVenta/Registrar/{proyectoId}",
            contenido);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // Utilizamos la fábrica de pruebas existente para trabajar
    // con una base temporal, sin modificar la base de desarrollo.
    private HttpClient CrearCliente(string rol)
    {
        HttpClient cliente = _fabrica.CreateClient(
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

    private int CrearProyecto()
    {
        using IServiceScope alcance =
            _fabrica.Services.CreateScope();

        EopDbContext contexto =
            alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261222-FACTURAS-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra de prueba",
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
}