using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Documentos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T04 y S5-T05: formulario de carga documental de la ficha (US-033, RF-59), por HTTP a la app entera.
public sealed class CargaDocumentosTests : IDisposable
{
    private const string AvisoSinGuardado = "la carga de documentos todavía no está disponible";

    private const string Responsable = "operador-responsable";
    private const string Participante = "operador-participante";
    private const string Ajeno = "operador-ajeno";
    private const string Supervisor = "supervisor";
    private const string Administrador = "administrador";
    private const int Maximo = 100 * 1024 * 1024;

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly Dictionary<string, (int Id, RolUsuario Rol)> _usuarios = new();

    public CargaDocumentosTests()
    {
        // Kestrel de verdad y no el servidor en memoria: es el que aplica los límites de tamaño.
        _fabrica.UseKestrel(0);
        _fabrica.StartServer();

        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        foreach (var (identidad, rol) in new[]
        {
            (Responsable, RolUsuario.Operador), (Participante, RolUsuario.Operador), (Ajeno, RolUsuario.Operador),
            (Supervisor, RolUsuario.Supervisor), (Administrador, RolUsuario.Administrador)
        })
        {
            var usuario = new Usuario
            {
                NombreCompleto = identidad,
                CorreoCorporativo = identidad + "@eop.com.uy",
                EntraObjectId = identidad,
                Rol = rol,
                Activo = true
            };
            contexto.Usuarios.Add(usuario);
            contexto.SaveChanges();
            _usuarios[identidad] = (usuario.Id, rol);
        }
    }

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData(Responsable)]
    [InlineData(Participante)]
    [InlineData(Supervisor)]
    [InlineData(Administrador)]
    public async Task Documentos_OfreceElArchivoYLosTiposFijos(string identidad)
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(identidad);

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
    [InlineData(Responsable)]
    [InlineData(Participante)]
    [InlineData(Supervisor)]
    [InlineData(Administrador)]
    public async Task Cargar_Completo_AvisaQueTodaviaNoSeGuarda(string identidad)
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(identidad);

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
        using HttpClient cliente = CrearCliente(Administrador);
        using var formulario = new MultipartFormDataContent { { new StringContent("1"), "TipoDocumentoId" } };

        HttpResponseMessage respuesta = await cliente.PostAsync($"/Proyectos/CargarDocumento/{id}", formulario);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Documentos_AUnOperadorAjeno_NoLeOfreceElFormulario()
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(Ajeno);

        string ficha = await LeerHtmlAsync(await cliente.GetAsync(RutaDocumentos(id)));

        Assert.DoesNotContain("formulario-cargar-documento", ficha);
        Assert.Contains("Solo podés subir documentos en los proyectos donde sos Responsable o participante.", ficha);
    }

    [Theory]
    [InlineData(Ajeno, "Operador")]
    // El rol que vale es el de la base, no el que traiga la sesión.
    [InlineData(Ajeno, "Administrador")]
    [InlineData("no-existe-en-eop", "Supervisor")]
    public async Task Cargar_SinPermiso_SeRechazaEnElServidor(string identidad, string rolDeLaSesion)
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(identidad, rolDeLaSesion);
        // No ve el formulario, así que sacamos el token de otra pantalla y armamos el pedido a mano.
        string pagina = await (await cliente.GetAsync("/Cuenta/AccesoDenegado")).Content.ReadAsStringAsync();

        using MultipartFormDataContent formulario = ArmarFormulario(LeerToken(pagina), "1", [1, 2, 3], "plano.pdf");
        HttpResponseMessage respuesta = await cliente.PostAsync($"/Proyectos/CargarDocumento/{id}", formulario);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("programa.exe", 3, ValidadorArchivoDocumento.MensajeFormatoNoAdmitido)]
    [InlineData("plano.pdf.zip", 3, ValidadorArchivoDocumento.MensajeFormatoNoAdmitido)]
    [InlineData("plano.pdf", 0, ValidadorArchivoDocumento.MensajeArchivoVacio)]
    public async Task Cargar_UnArchivoInvalido_MuestraElMotivoJuntoAlCampo(string nombre, int tamanio, string mensaje)
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(Supervisor);

        HttpResponseMessage respuesta = await EnviarAsync(cliente, id, "1", new byte[tamanio], nombre);

        AssertErrorDelArchivo(mensaje, await LeerHtmlAsync(respuesta));
    }

    [Theory]
    [InlineData(Maximo)]
    [InlineData(Maximo + 1)]
    public async Task Cargar_EnElLimiteDe100MB_ElServidorLoRecibeYSoloRechazaElQueSePasa(int tamanio)
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(Responsable);

        HttpResponseMessage respuesta = await EnviarAsync(cliente, id, "1", new byte[tamanio], "plano.dwg");

        if (tamanio <= Maximo)
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Contains(AvisoSinGuardado, await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location)));
        }
        else
        {
            AssertErrorDelArchivo(ValidadorArchivoDocumento.MensajeTamanioExcedido, await LeerHtmlAsync(respuesta));
        }
    }

    [Fact]
    public async Task Cargar_UnEnvioQueElServidorNoVaALeer_VuelveALaPestaniaConElMensaje()
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(Supervisor);
        // El navegador pregunta antes de mandar el contenido y así recibe la respuesta sin subirlo.
        cliente.DefaultRequestHeaders.ExpectContinue = true;

        HttpResponseMessage respuesta = await EnviarAsync(cliente, id, "1", new byte[Maximo + 2 * 1024 * 1024], "plano.dwg");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(RutaDocumentos(id), respuesta.Headers.Location!.OriginalString);
        string ficha = await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location));
        Assert.Contains(ValidadorArchivoDocumento.MensajeTamanioExcedido, ficha);
    }

    private static void AssertErrorDelArchivo(string mensaje, string ficha)
    {
        Assert.Matches($"data-valmsg-for=\"Archivo\"[^>]*>{Regex.Escape(mensaje)}<", ficha);
        Assert.DoesNotContain(AvisoSinGuardado, ficha);
    }

    private static string RutaDocumentos(int id) => $"/Proyectos/Detalle/{id}?seccion=Documentos";

    private async Task<HttpResponseMessage> EnviarAsync(int id, string tipo, bool conArchivo, int? idDelEnvio = null)
    {
        using HttpClient cliente = CrearCliente(Supervisor);

        return await EnviarAsync(cliente, id, tipo, conArchivo, idDelEnvio);
    }

    private static Task<HttpResponseMessage> EnviarAsync(
        HttpClient cliente, int id, string tipo, bool conArchivo, int? idDelEnvio = null) =>
        EnviarAsync(cliente, id, tipo, conArchivo ? [1, 2, 3] : null, "plano.pdf", idDelEnvio);

    // Lee el formulario de la ficha para obtener el token y después lo envía como lo haría el navegador.
    private static async Task<HttpResponseMessage> EnviarAsync(
        HttpClient cliente, int id, string tipo, byte[]? contenido, string nombre, int? idDelEnvio = null)
    {
        string ficha = await LeerHtmlAsync(await cliente.GetAsync(RutaDocumentos(id)));

        using MultipartFormDataContent formulario = ArmarFormulario(LeerToken(ficha), tipo, contenido, nombre);

        return await cliente.PostAsync($"/Proyectos/CargarDocumento/{idDelEnvio ?? id}", formulario);
    }

    private static MultipartFormDataContent ArmarFormulario(string token, string tipo, byte[]? contenido, string nombre)
    {
        var formulario = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(tipo), "TipoDocumentoId" }
        };
        if (contenido != null)
        {
            formulario.Add(new ByteArrayContent(contenido), "Archivo", nombre);
        }

        return formulario;
    }

    private static string LeerToken(string html) =>
        Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

    private static async Task<string> LeerHtmlAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private HttpClient CrearCliente(string identidad, string? rolDeLaSesion = null)
    {
        // Con Kestrel, CreateClient sigue las redirecciones aunque se le pida que no, así que
        // armamos el cliente nosotros para poder mirar la respuesta de cada envío.
        var cliente = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = _fabrica.ClientOptions.BaseAddress
        };
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol,
            rolDeLaSesion ?? _usuarios[identidad].Rol.ToString());
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad, identidad);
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
            ResponsableId = _usuarios[Responsable].Id,
            FechaInicio = new DateOnly(2026, 12, 20),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 19, 15, 0, 0)
        };
        proyecto.IncorporarParticipante(_usuarios[Responsable].Id);
        proyecto.IncorporarParticipante(_usuarios[Participante].Id);
        contexto.Proyectos.Add(proyecto);
        contexto.SaveChanges();

        return proyecto.Id;
    }
}
