using System.Net;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EOP.Gestion.Tests.Integracion;

// S5-T08: descarga de los documentos de la ficha (US-034, RF-60 y RF-73), por HTTP a la app entera. El servicio
// de almacenamiento es el real; lo simulado es Azure, así que se ve si se le llegó a pedir el archivo.
public sealed class DescargaDocumentosTests : IDisposable
{
    private const string MensajeFalla = "No se pudo descargar el documento. Intentá de nuevo más tarde.";

    private const string Responsable = "operador-responsable";
    private const string Ajeno = "operador-ajeno";
    private const string Supervisor = "supervisor";
    private const string Administrador = "administrador";
    private const string Inactivo = "supervisor-inactivo";

    private static readonly byte[] Contenido = [0x25, 0x50, 0x44, 0x46, 0x00, 0xFF, 0x0A];

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly Dictionary<string, Usuario> _usuarios = new();
    private readonly int _proyectoId;
    private readonly int _otroProyectoId;

    public DescargaDocumentosTests()
    {
        foreach (var (identidad, rol, activo) in new[]
        {
            (Responsable, RolUsuario.Operador, true), (Ajeno, RolUsuario.Operador, true),
            (Supervisor, RolUsuario.Supervisor, true), (Administrador, RolUsuario.Administrador, true),
            (Inactivo, RolUsuario.Supervisor, false)
        })
        {
            _usuarios[identidad] = Guardar(new Usuario
            {
                NombreCompleto = identidad,
                CorreoCorporativo = identidad + "@eop.com.uy",
                EntraObjectId = identidad,
                Rol = rol,
                Activo = activo
            });
        }

        _proyectoId = CrearProyecto(1);
        _otroProyectoId = CrearProyecto(2);
        _fabrica.Azure.Responder = _ => AzureBlobSimulado.RespuestaConArchivo(Contenido, "application/pdf");
    }

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData(Responsable)]
    // RF-73: el Operador descarga aunque no participe en el proyecto.
    [InlineData(Ajeno)]
    [InlineData(Supervisor)]
    [InlineData(Administrador)]
    public async Task LosTresRolesDescarganElArchivoOriginal(string identidad)
    {
        DocumentoProyecto documento = AgregarDocumento(_proyectoId, "Contrato \"año 1\".pdf");
        using HttpClient cliente = CrearCliente(identidad);

        HttpResponseMessage respuesta = await cliente.GetAsync(Ruta(_proyectoId, documento.Id));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(Contenido, await respuesta.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", respuesta.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", respuesta.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("Contrato \"año 1\".pdf", respuesta.Content.Headers.ContentDisposition.FileNameStar);
        Assert.Equal("nosniff", Assert.Single(respuesta.Headers.GetValues("X-Content-Type-Options")));
        Assert.True(respuesta.Headers.CacheControl!.NoStore);

        AzureBlobSimulado.PedidoRecibido pedido = Assert.Single(_fabrica.Azure.Pedidos);
        Assert.Equal(HttpMethod.Get, pedido.Metodo);
        Assert.Equal("/documentos-eop/" + documento.ReferenciaArchivo, pedido.Direccion.AbsolutePath);

        // RNF-5: en la respuesta no viaja nada que permita encontrar el archivo en Azure.
        string encabezados = respuesta.Headers.ToString() + respuesta.Content.Headers;
        Assert.DoesNotContain(documento.ReferenciaArchivo, encabezados);
        Assert.DoesNotContain("blob.core.windows.net", encabezados);
        Assert.DoesNotContain("x-ms-", encabezados);
    }

    [Theory]
    [InlineData("plano.dwg", "image/vnd.dwg")]
    [InlineData("planilla.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("notas.txt", "text/plain")]
    [InlineData("foto.png", "image/png")]
    public async Task CualquierFormatoAdmitido_SeDescargaComoAdjuntoConSuTipo(string nombre, string tipoContenido)
    {
        DocumentoProyecto documento = AgregarDocumento(_proyectoId, nombre);
        _fabrica.Azure.Responder = _ => AzureBlobSimulado.RespuestaConArchivo(Contenido, tipoContenido);
        using HttpClient cliente = CrearCliente(Responsable);

        HttpResponseMessage respuesta = await cliente.GetAsync(Ruta(_proyectoId, documento.Id));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(tipoContenido, respuesta.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", respuesta.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(nombre, respuesta.Content.Headers.ContentDisposition.FileNameStar);
    }

    [Theory]
    // La sesión puede traer un rol válido, pero el usuario tiene que existir y estar activo en EOP.
    [InlineData(Inactivo, "Supervisor")]
    [InlineData("no-existe-en-eop", "Administrador")]
    [InlineData(null, "Administrador")]
    [InlineData(Supervisor, "RolInventado")]
    public async Task SinAutorizacion_SeRechazaSinPedirElArchivo(string? identidad, string rolDeLaSesion)
    {
        DocumentoProyecto documento = AgregarDocumento(_proyectoId, "plano.pdf");
        using HttpClient cliente = CrearCliente(identidad, rolDeLaSesion);

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Ruta(_proyectoId, documento.Id))).StatusCode);
        // Tampoco se entera de si un documento existe.
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Ruta(_proyectoId, 999))).StatusCode);
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    [Fact]
    public async Task UnDocumentoDeOtroProyecto_RespondeIgualQueUnoInexistente()
    {
        DocumentoProyecto deOtroProyecto = AgregarDocumento(_otroProyectoId, "ajeno.pdf");
        using HttpClient cliente = CrearCliente(Administrador);

        HttpResponseMessage ajeno = await cliente.GetAsync(Ruta(_proyectoId, deOtroProyecto.Id));
        HttpResponseMessage inexistente = await cliente.GetAsync(Ruta(_proyectoId, 999));

        Assert.Equal(HttpStatusCode.NotFound, ajeno.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal(await inexistente.Content.ReadAsStringAsync(), await ajeno.Content.ReadAsStringAsync());
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?documentoId=")]
    [InlineData("?documentoId=-1")]
    [InlineData("?documentoId=abc")]
    [InlineData("?documentoId=1 OR 1=1")]
    [InlineData("?documentoId=../documentos-proyecto/1.pdf")]
    public async Task UnIdInvalido_DaNoEncontrado(string consulta)
    {
        AgregarDocumento(_proyectoId, "plano.pdf");
        using HttpClient cliente = CrearCliente(Supervisor);

        HttpResponseMessage respuesta = await cliente.GetAsync($"/Proyectos/DescargarDocumento/{_proyectoId}{consulta}");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "BlobNotFound", "ArchivoNoEncontrado")]
    [InlineData(HttpStatusCode.Forbidden, "AuthorizationPermissionMismatch", "AlmacenamientoNoDisponible")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "ServerBusy", "AlmacenamientoNoDisponible")]
    public async Task SiAzureNoEntregaElArchivo_VuelveALaPestaniaYLoInforma(
        HttpStatusCode estado, string codigo, string estadoRegistrado)
    {
        DocumentoProyecto documento = AgregarDocumento(_proyectoId, "plano.pdf");
        _fabrica.Azure.Responder = _ => AzureBlobSimulado.Respuesta(estado, codigo);

        await AssertInformaLaFallaAsync(documento);

        Assert.Contains(_fabrica.Logs.Entradas, e =>
            e.Nivel == LogLevel.Error && e.Valores.Contains("Estado=" + estadoRegistrado));
    }

    [Fact]
    public async Task SinElAlmacenamientoConfigurado_LoInformaYLaFichaSigueFuncionando()
    {
        DocumentoProyecto documento = AgregarDocumento(_proyectoId, "plano.pdf");
        _fabrica.CrearAlmacenamiento = () => throw new InvalidOperationException("Falta 'AlmacenamientoBlob:NombreCuenta'");

        await AssertInformaLaFallaAsync(documento);
    }

    [Fact]
    public async Task UnaReferenciaConFormatoInesperado_NoLlegaAAzureNiSeMuestra()
    {
        DocumentoProyecto documento = AgregarDocumento(_proyectoId, "plano.pdf", "../otro-contenedor/secreto.pdf");

        await AssertInformaLaFallaAsync(documento);

        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    [Fact]
    public async Task ElListadoOfreceDescargarCadaDocumentoSinExponerSuReferencia()
    {
        DocumentoProyecto plano = AgregarDocumento(_proyectoId, "plano.pdf");
        DocumentoProyecto planilla = AgregarDocumento(_proyectoId, "costos.xlsx");
        // Un Operador que no participa no puede subir, pero sí descargar.
        using HttpClient cliente = CrearCliente(Ajeno);

        string ficha = WebUtility.HtmlDecode(await cliente.GetStringAsync(RutaDocumentos));

        foreach (DocumentoProyecto documento in new[] { plano, planilla })
        {
            Assert.Matches(
                $"<a [^>]*href=\"/Proyectos/DescargarDocumento/{_proyectoId}\\?documentoId={documento.Id}\"[^>]*>", ficha);
            Assert.Contains($"aria-label=\"Descargar {documento.NombreArchivo}\"", ficha);
            Assert.DoesNotContain(documento.ReferenciaArchivo, ficha);
        }
    }

    private string RutaDocumentos => $"/Proyectos/Detalle/{_proyectoId}?seccion=Documentos";

    private static string Ruta(int proyectoId, int documentoId) =>
        $"/Proyectos/DescargarDocumento/{proyectoId}?documentoId={documentoId}";

    private async Task AssertInformaLaFallaAsync(DocumentoProyecto documento)
    {
        using HttpClient cliente = CrearCliente(Supervisor);

        HttpResponseMessage respuesta = await cliente.GetAsync(Ruta(_proyectoId, documento.Id));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(RutaDocumentos, respuesta.Headers.Location!.OriginalString);

        string ficha = WebUtility.HtmlDecode(await cliente.GetStringAsync(respuesta.Headers.Location));
        Assert.Contains(MensajeFalla, ficha);
        Assert.DoesNotContain(documento.ReferenciaArchivo, ficha);
        Assert.DoesNotContain("AlmacenamientoBlob", ficha);
    }

    private HttpClient CrearCliente(string? identidad, string? rolDeLaSesion = null)
    {
        HttpClient cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        cliente.DefaultRequestHeaders.Add(
            FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rolDeLaSesion ?? _usuarios[identidad!].Rol.ToString());
        if (identidad != null)
        {
            cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad, identidad);
        }

        return cliente;
    }

    private int CrearProyecto(int numero) => Guardar(new Proyecto
    {
        Codigo = $"PRO-20261221-DESCARGAS-{numero:0000}",
        NumeroCorrelativo = numero,
        Nombre = $"Obra {numero}",
        ClienteId = _fabrica.ClienteActivoId,
        TipoProyectoId = _fabrica.TipoProyectoId,
        ResponsableId = _usuarios[Responsable].Id,
        FechaInicio = new DateOnly(2026, 12, 20),
        FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
        FechaCreacion = new DateTime(2026, 12, 19, 15, 0, 0)
    }).Id;

    private DocumentoProyecto AgregarDocumento(int proyectoId, string nombre, string? referencia = null) =>
        Guardar(new DocumentoProyecto
        {
            ProyectoId = proyectoId,
            TipoDocumentoId = 1,
            NombreArchivo = nombre,
            ReferenciaArchivo = referencia ?? $"documentos-proyecto/{Guid.NewGuid():N}{Path.GetExtension(nombre)}",
            TamanioEnBytes = Contenido.Length,
            FechaSubida = new DateTime(2026, 12, 20, 15, 0, 0),
            SubidoPorId = _usuarios[Responsable].Id
        });

    private T Guardar<T>(T entidad) where T : class
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
        contexto.Add(entidad);
        contexto.SaveChanges();

        return entidad;
    }
}
