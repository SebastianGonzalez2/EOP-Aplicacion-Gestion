using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T04: formulario de carga documental de la ficha (US-033, RF-59), por HTTP a la app entera.
public sealed class CargaDocumentosTests : IDisposable
{
    private const string AvisoSinGuardado = "la carga de documentos todavía no está disponible";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Documentos_OfreceElArchivoYLosTiposFijos(string rol)
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(rol);

        string ficha = await LeerHtmlAsync(await cliente.GetAsync(RutaDocumentos(id)));

        Assert.Matches($"<form [^>]*action=\"/Proyectos/CargarDocumento/{id}\"", ficha);
        Assert.Contains("enctype=\"multipart/form-data\"", ficha);
        Assert.Matches("<input [^>]*type=\"file\"[^>]*name=\"Archivo\"", ficha);
        Assert.Equal(
            ["Seleccioná un tipo", "Plano", "Contrato", "Informe", "Fotografía", "Otro"],
            Regex.Matches(ficha, "<option value=\"[^\"]*\">([^<]*)</option>").Select(opcion => opcion.Groups[1].Value)
                .Take(6));
    }

    [Fact]
    public async Task Cargar_SinElegirNada_PideElTipoYElArchivo()
    {
        int id = CrearProyecto();

        string ficha = await LeerHtmlAsync(await EnviarAsync(id, tipo: "", conArchivo: false));

        Assert.Contains("Seleccioná un tipo de documento.", ficha);
        Assert.Contains("Seleccioná un archivo.", ficha);
        // Vuelve a la misma sección, con el formulario listo para corregir.
        Assert.Contains("data-seccion=\"Documentos\"", ficha);
        Assert.Contains(">Plano</option>", ficha);
        Assert.DoesNotContain(AvisoSinGuardado, ficha);
    }

    [Theory]
    [InlineData("999")]
    [InlineData("0")]
    [InlineData("Plano")]
    public async Task Cargar_ConUnTipoInexistente_SeRechaza(string tipo)
    {
        int id = CrearProyecto();

        string ficha = await LeerHtmlAsync(await EnviarAsync(id, tipo, conArchivo: true));

        Assert.Matches("data-valmsg-for=\"TipoDocumentoId\"[^>]*>[^<]+<", ficha);
        Assert.DoesNotContain(AvisoSinGuardado, ficha);
    }

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Cargar_Completo_AvisaQueTodaviaNoSeGuarda(string rol)
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(rol);

        HttpResponseMessage respuesta = await EnviarAsync(cliente, id, tipo: "1", conArchivo: true);

        // Redirige, para que recargar la página no vuelva a enviar el archivo.
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(RutaDocumentos(id), respuesta.Headers.Location!.OriginalString);
        string ficha = await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location));
        Assert.Contains(AvisoSinGuardado, ficha);
    }

    [Fact]
    public async Task Cargar_EnUnProyectoInexistente_Devuelve404()
    {
        int id = CrearProyecto();

        HttpResponseMessage respuesta = await EnviarAsync(id, tipo: "1", conArchivo: true, idDelEnvio: 999);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task Cargar_SinTokenAntifalsificacion_SeRechaza()
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente("Administrador");
        using var formulario = new MultipartFormDataContent { { new StringContent("1"), "TipoDocumentoId" } };

        HttpResponseMessage respuesta = await cliente.PostAsync($"/Proyectos/CargarDocumento/{id}", formulario);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    private static string RutaDocumentos(int id) => $"/Proyectos/Detalle/{id}?seccion=Documentos";

    private async Task<HttpResponseMessage> EnviarAsync(int id, string tipo, bool conArchivo, int? idDelEnvio = null)
    {
        using HttpClient cliente = CrearCliente("Supervisor");

        return await EnviarAsync(cliente, id, tipo, conArchivo, idDelEnvio);
    }

    // Lee el formulario de la ficha para obtener el token y después lo envía como lo haría el navegador.
    private static async Task<HttpResponseMessage> EnviarAsync(
        HttpClient cliente, int id, string tipo, bool conArchivo, int? idDelEnvio = null)
    {
        string ficha = await LeerHtmlAsync(await cliente.GetAsync(RutaDocumentos(id)));
        string token = Regex.Match(ficha, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")
            .Groups[1].Value;

        using var formulario = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(tipo), "TipoDocumentoId" }
        };
        if (conArchivo)
        {
            formulario.Add(new ByteArrayContent([1, 2, 3]), "Archivo", "plano.pdf");
        }

        return await cliente.PostAsync($"/Proyectos/CargarDocumento/{idDelEnvio ?? id}", formulario);
    }

    private static async Task<string> LeerHtmlAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private HttpClient CrearCliente(string rol)
    {
        HttpClient cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);
        return cliente;
    }

    private int CrearProyecto()
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261219-DOCUMENTOS-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra",
            ClienteId = _fabrica.ClienteActivoId,
            TipoProyectoId = _fabrica.TipoProyectoId,
            ResponsableId = _fabrica.UsuarioActivoId,
            FechaInicio = new DateOnly(2026, 12, 20),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 19, 15, 0, 0)
        };
        proyecto.IncorporarParticipante(_fabrica.UsuarioActivoId);
        contexto.Proyectos.Add(proyecto);
        contexto.SaveChanges();

        return proyecto.Id;
    }
}
