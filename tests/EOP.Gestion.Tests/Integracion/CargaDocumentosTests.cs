using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.CasosDeUso.Documentos;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Documentos;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.ServiciosDominio.Documentos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EOP.Gestion.Tests.Integracion;

// S5-T04 a S5-T06: carga documental de la ficha (US-033, RF-59), por HTTP a la app entera. El servicio de
// almacenamiento es el real; lo simulado es Azure, así que se ve exactamente qué se le mandaría.
public sealed class CargaDocumentosTests : IDisposable
{
    private const string MensajeExito = "El documento se cargó correctamente.";
    private const string MensajeFalla = "No se pudo guardar el documento. Intentá de nuevo más tarde.";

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
        AssertNadaGuardado();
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
        AssertNadaGuardado();
    }

    [Theory]
    [InlineData(Responsable)]
    [InlineData(Participante)]
    [InlineData(Supervisor)]
    [InlineData(Administrador)]
    public async Task Cargar_Completo_GuardaElArchivoPrivadoYLoAsocia(string identidad)
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(identidad);
        DateTime antes = DateTime.UtcNow;

        // El navegador podría mentir sobre el tipo de contenido: se guarda el que corresponde a la extensión.
        HttpResponseMessage respuesta = await EnviarAsync(cliente, id, "2", [1, 2, 3], "Contrato año 1.PDF", tipoContenido: "text/html");

        // Redirige, para que recargar la página no vuelva a enviar el archivo.
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(RutaDocumentos(id), respuesta.Headers.Location!.OriginalString);
        string ficha = await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location));
        Assert.Contains(MensajeExito, ficha);

        DocumentoProyecto documento = Assert.Single(LeerDocumentos());
        Assert.Equal(
            (id, 2, "Contrato año 1.PDF", 3L, _usuarios[identidad].Id),
            (documento.ProyectoId, documento.TipoDocumentoId, documento.NombreArchivo, documento.TamanioEnBytes, documento.SubidoPorId));
        Assert.InRange(documento.FechaSubida, antes, DateTime.UtcNow);
        Assert.Matches("^documentos-proyecto/[0-9a-f]{32}\\.pdf$", documento.ReferenciaArchivo);

        AzureBlobSimulado.PedidoRecibido pedido = Assert.Single(_fabrica.Azure.Pedidos);
        Assert.Equal("/documentos-eop/" + documento.ReferenciaArchivo, pedido.Direccion.AbsolutePath);
        Assert.Equal("application/pdf", pedido.Encabezados["x-ms-blob-content-type"]);
        Assert.Equal([1, 2, 3], pedido.Cuerpo);

        // RNF-5: a la pantalla no llega nada que permita encontrar el archivo en Azure.
        Assert.DoesNotContain(documento.ReferenciaArchivo, ficha);
        Assert.DoesNotContain("blob.core.windows.net", ficha);
    }

    [Fact]
    public async Task Cargar_ElMismoArchivoEnDosProyectos_CadaUnoTieneElSuyo()
    {
        int primero = CrearProyecto();
        int segundo = CrearProyecto(numero: 2);

        await EnviarAsync(primero, tipo: "1", conArchivo: true);
        await EnviarAsync(segundo, tipo: "3", conArchivo: true);

        List<DocumentoProyecto> documentos = LeerDocumentos();
        Assert.Equal([(primero, 1), (segundo, 3)], documentos.Select(d => (d.ProyectoId, d.TipoDocumentoId)));
        Assert.NotEqual(documentos[0].ReferenciaArchivo, documentos[1].ReferenciaArchivo);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "AuthorizationPermissionMismatch")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "ServerBusy")]
    public async Task Cargar_SiAzureFalla_LoInformaYNoQuedaNadaAsociado(HttpStatusCode estado, string codigo)
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(Supervisor);
        _fabrica.Azure.Responder = _ => AzureBlobSimulado.Respuesta(estado, codigo);

        await AssertInformaLaFallaAsync(cliente, id, await EnviarAsync(cliente, id, "1", conArchivo: true));

        Assert.Empty(LeerDocumentos());
        Assert.Contains(_fabrica.Logs.Entradas, e => e.Nivel == LogLevel.Error && e.Valores.Contains("Estado=AlmacenamientoNoDisponible"));

        // Cuando Azure vuelve, la carga funciona sin hacer nada más.
        _fabrica.Azure.Responder = _ => AzureBlobSimulado.Respuesta(HttpStatusCode.Created);
        await EnviarAsync(cliente, id, "1", conArchivo: true);
        Assert.Single(LeerDocumentos());
    }

    [Fact]
    public async Task Cargar_SinElAlmacenamientoConfigurado_LoInformaYLaFichaSigueFuncionando()
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(Supervisor);
        _fabrica.CrearAlmacenamiento = () => throw new InvalidOperationException("Falta 'AlmacenamientoBlob:NombreCuenta'");

        await AssertInformaLaFallaAsync(cliente, id, await EnviarAsync(cliente, id, "1", conArchivo: true));

        AssertNadaGuardado();
    }

    [Fact]
    public async Task Cargar_SiFallaLaBaseDespuesDeSubirElArchivo_LoInformaYRegistraLaReferencia()
    {
        int id = CrearProyecto();
        using HttpClient cliente = CrearCliente(Supervisor);
        // El tipo desaparece mientras se sube el archivo, así que la base rechaza el documento.
        _fabrica.Azure.Responder = _ =>
        {
            ConContexto(contexto => contexto.TiposDocumento.Where(t => t.Id == 1).ExecuteDelete());
            return AzureBlobSimulado.Respuesta(HttpStatusCode.Created);
        };

        await AssertInformaLaFallaAsync(cliente, id, await EnviarAsync(cliente, id, "1", conArchivo: true));

        Assert.Empty(LeerDocumentos());
        string referencia = Assert.Single(_fabrica.Azure.Pedidos).Direccion.AbsolutePath.Replace("/documentos-eop/", "");
        Assert.Contains(_fabrica.Logs.Entradas, e =>
            e.Nivel == LogLevel.Error && e.Valores.Contains("Estado=AsociacionNoCompletada") && e.Valores.Contains(referencia));
    }

    [Fact]
    public async Task Guardar_SiSeCancelaConElArchivoYaSubido_IgualLoAsociaYQuitaLasCarpetasDelNombre()
    {
        int id = CrearProyecto();
        using var cancelacion = new CancellationTokenSource();
        _fabrica.CrearAlmacenamiento = () => new AlmacenamientoQueCancelaAlTerminar(cancelacion);
        using IServiceScope alcance = _fabrica.Services.CreateScope();

        ResultadoGuardarDocumento resultado = await alcance.ServiceProvider.GetRequiredService<GuardarDocumentoProyecto>()
            .EjecutarAsync(id, Responsable, 1, @"C:\Obras\plano.pdf", new MemoryStream([1, 2, 3]), cancelacion.Token);

        Assert.Equal(EstadoGuardarDocumento.Guardado, resultado.Estado);
        Assert.Equal("plano.pdf", Assert.Single(LeerDocumentos()).NombreArchivo);
    }

    [Fact]
    public async Task Cargar_EnUnProyectoInexistente_Devuelve404()
    {
        int id = CrearProyecto();

        HttpResponseMessage respuesta = await EnviarAsync(id, tipo: "1", conArchivo: true, idDelEnvio: 999);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        AssertNadaGuardado();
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
        AssertNadaGuardado();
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
            Assert.Contains(MensajeExito, await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location)));
            Assert.Equal(Maximo, Assert.Single(LeerDocumentos()).TamanioEnBytes);
            Assert.Equal(Maximo, _fabrica.Azure.Pedidos.Where(EsUnBloque).Sum(pedido => (long)pedido.Cuerpo.Length));
            // La condición de no pisar otro archivo viaja en el pedido final, que es el que lo crea.
            AzureBlobSimulado.PedidoRecibido final = Assert.Single(_fabrica.Azure.Pedidos, pedido => !EsUnBloque(pedido));
            Assert.Equal("*", final.Encabezados["If-None-Match"]);
            Assert.Equal("image/vnd.dwg", final.Encabezados["x-ms-blob-content-type"]);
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
        AssertNadaGuardado();
    }

    // S5-T25: verificamos el recorrido completo de cada formato
    // admitido, desde la carga hasta su consulta y descarga.
    [Theory]
    [InlineData("pdf", "application/pdf", true)]
    [InlineData("doc", "application/msword", false)]
    [InlineData("docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", false)]
    [InlineData("xls", "application/vnd.ms-excel", false)]
    [InlineData("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", false)]
    [InlineData("ppt", "application/vnd.ms-powerpoint", false)]
    [InlineData("pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation", false)]
    [InlineData("csv", "text/csv", false)]
    [InlineData("txt", "text/plain", false)]
    [InlineData("jpg", "image/jpeg", true)]
    [InlineData("jpeg", "image/jpeg", true)]
    [InlineData("png", "image/png", true)]
    [InlineData("heic", "image/heic", false)]
    [InlineData("tif", "image/tiff", false)]
    [InlineData("tiff", "image/tiff", false)]
    [InlineData("dwg", "image/vnd.dwg", false)]
    [InlineData("dxf", "image/vnd.dxf", false)]
    public async Task QA_FormatoAdmitido_CargaConsultaYDescarga(
        string extension,
        string tipoContenido,
        bool permiteVistaPrevia)
    {
        int proyectoId = CrearProyecto();

        string nombre = $"documento-qa.{extension}";

        // Usamos un PDF válido para ese formato. En los demás
        // comprobamos el transporte del contenido original,
        // sin pretender validar su estructura interna.
        byte[] contenido = extension == "pdf"
            ? PdfDePrueba.Crear()
            : new byte[] { 10, 20, 30, 40, 50 };

        var archivos = new Dictionary<
            string,
            (byte[] Contenido, string Tipo)>();

        // Simulamos un almacenamiento que conserva los bytes
        // recibidos al subir y los devuelve al descargar.
        _fabrica.Azure.Responder = pedido =>
        {
            string ruta = pedido.Direccion.AbsolutePath;

            if (pedido.Metodo == HttpMethod.Put)
            {
                archivos.Add(
                    ruta,
                    (
                        pedido.Cuerpo,
                        pedido.Encabezados["x-ms-blob-content-type"]
                    ));

                return AzureBlobSimulado.Respuesta(
                    HttpStatusCode.Created);
            }

            if (pedido.Metodo == HttpMethod.Get &&
                archivos.TryGetValue(ruta, out var archivo))
            {
                return AzureBlobSimulado.RespuestaConArchivo(
                    archivo.Contenido,
                    archivo.Tipo);
            }

            return AzureBlobSimulado.Respuesta(
                HttpStatusCode.NotFound,
                "BlobNotFound");
        };

        using HttpClient supervisor = CrearCliente(Supervisor);

        HttpResponseMessage carga = await EnviarAsync(
            supervisor,
            proyectoId,
            "1",
            contenido,
            nombre);

        Assert.Equal(
            HttpStatusCode.Redirect,
            carga.StatusCode);

        DocumentoProyecto documento =
            Assert.Single(LeerDocumentos());

        Assert.Equal(proyectoId, documento.ProyectoId);
        Assert.Equal(nombre, documento.NombreArchivo);
        Assert.Equal(1, documento.TipoDocumentoId);

        Assert.Equal(
            (long)contenido.Length,
            documento.TamanioEnBytes);

        var archivoGuardado = Assert.Single(archivos);

        Assert.Equal(
            "/documentos-eop/" + documento.ReferenciaArchivo,
            archivoGuardado.Key);

        Assert.Equal(
            tipoContenido,
            archivoGuardado.Value.Tipo);

        Assert.Equal(
            contenido,
            archivoGuardado.Value.Contenido);

        // Un Operador que no participa del proyecto puede
        // consultar sus documentos, pero no cargarlos.
        using HttpClient operador = CrearCliente(Ajeno);

        string ficha = await LeerHtmlAsync(
            await operador.GetAsync(RutaDocumentos(proyectoId)));

        string rutaDescarga =
            $"/Proyectos/DescargarDocumento/{proyectoId}?documentoId={documento.Id}";

        string rutaVistaPrevia =
            $"/Proyectos/VerDocumento/{proyectoId}?documentoId={documento.Id}";

        Assert.Contains(nombre, ficha);

        Assert.Contains(
            $"href=\"{rutaDescarga}\"",
            ficha);

        Assert.DoesNotContain(
            documento.ReferenciaArchivo,
            ficha);

        Assert.DoesNotContain(
            "blob.core.windows.net",
            ficha);

        // Todos los formatos admitidos se pueden descargar.
        HttpResponseMessage descarga =
            await operador.GetAsync(rutaDescarga);

        Assert.Equal(
            HttpStatusCode.OK,
            descarga.StatusCode);

        Assert.Equal(
            "attachment",
            descarga.Content.Headers
                .ContentDisposition!.DispositionType);

        Assert.Equal(
            tipoContenido,
            descarga.Content.Headers.ContentType!.MediaType);

        Assert.Equal(
            nombre,
            descarga.Content.Headers.ContentDisposition.FileNameStar);

        Assert.Equal(
            contenido,
            await descarga.Content.ReadAsByteArrayAsync());

        if (permiteVistaPrevia)
        {
            Assert.Contains(
                $"href=\"{rutaVistaPrevia}\"",
                ficha);

            HttpResponseMessage vistaPrevia =
                await operador.GetAsync(rutaVistaPrevia);

            Assert.Equal(
                HttpStatusCode.OK,
                vistaPrevia.StatusCode);

            Assert.Equal(
                "inline",
                vistaPrevia.Content.Headers
                    .ContentDisposition!.DispositionType);

            Assert.Equal(
                tipoContenido,
                vistaPrevia.Content.Headers.ContentType!.MediaType);

            Assert.Equal(
                contenido,
                await vistaPrevia.Content.ReadAsByteArrayAsync());
        }
        else
        {
            Assert.DoesNotContain(
                $"href=\"{rutaVistaPrevia}\"",
                ficha);

            int pedidosAnteriores = _fabrica.Azure.Pedidos.Count;

            HttpResponseMessage vistaPrevia =
                await operador.GetAsync(rutaVistaPrevia);

            Assert.Equal(
                HttpStatusCode.Redirect,
                vistaPrevia.StatusCode);

            // Tampoco se permite previsualizar mediante una URL
            // directa un formato que no admite vista previa.
            Assert.Equal(
                pedidosAnteriores,
                _fabrica.Azure.Pedidos.Count);
        }
    }

    [Fact]
    public async Task QA_DocumentosCargados_FiltrosCombinados()
    {
        int primerProyecto = CrearProyecto();
        int segundoProyecto = CrearProyecto(numero: 2);

        using HttpClient supervisor = CrearCliente(Supervisor);

        await EnviarAsync(
            supervisor,
            primerProyecto,
            "3",
            PdfDePrueba.Crear(),
            "Informe QA objetivo.pdf");

        await EnviarAsync(
            supervisor,
            primerProyecto,
            "1",
            PdfDePrueba.Crear(),
            "Informe QA otro tipo.pdf");

        await EnviarAsync(
            supervisor,
            primerProyecto,
            "3",
            PdfDePrueba.Crear(),
            "Manual QA.pdf");

        await EnviarAsync(
            supervisor,
            segundoProyecto,
            "3",
            PdfDePrueba.Crear(),
            "Informe QA otro proyecto.pdf");

        List<DocumentoProyecto> documentosAntes =
            LeerDocumentos();

        Assert.Equal(4, documentosAntes.Count);

        DocumentoProyecto objetivo = documentosAntes.Single(
            d => d.NombreArchivo == "Informe QA objetivo.pdf");

        DateTime fechaUruguay =
            EOP.Gestion.Core.Comun.ZonaHorariaUruguay
                .ConvertirUtcALocal(objetivo.FechaSubida);

        string fecha = fechaUruguay.ToString(
            "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture);

        int pedidosAnteriores = _fabrica.Azure.Pedidos.Count;

        using HttpClient operador = CrearCliente(Ajeno);

        string ruta =
            RutaDocumentos(primerProyecto) +
            $"&nombre=Informe&tipoDocumento=3&fechaSubida={fecha}";

        string ficha = await LeerHtmlAsync(
            await operador.GetAsync(ruta));

        Assert.Contains("Informe QA objetivo.pdf", ficha);

        Assert.DoesNotContain("Informe QA otro tipo.pdf", ficha);

        Assert.DoesNotContain("Manual QA.pdf", ficha);

        Assert.DoesNotContain("Informe QA otro proyecto.pdf", ficha);

        // Aplicamos una fecha que no corresponde al documento.
        string fechaAnterior = fechaUruguay.AddDays(-1).ToString(
            "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture);

        string sinCoincidencias = await LeerHtmlAsync(
            await operador.GetAsync(
                RutaDocumentos(primerProyecto) +
                $"&nombre=Informe&tipoDocumento=3&fechaSubida={fechaAnterior}"));

        Assert.DoesNotContain(
            "Informe QA objetivo.pdf",
            sinCoincidencias);

        // Los filtros no modifican los registros ni acceden a Azure.
        Assert.Equivalent(
            documentosAntes,
            LeerDocumentos(),
            strict: true);

        Assert.Equal(
            pedidosAnteriores,
            _fabrica.Azure.Pedidos.Count);
    }

    // Azure recibe los archivos grandes en bloques y al final un pedido que los une.
    private static bool EsUnBloque(AzureBlobSimulado.PedidoRecibido pedido) =>
        pedido.Direccion.Query.Contains("comp=block") && !pedido.Direccion.Query.Contains("comp=blocklist");

    private void AssertNadaGuardado()
    {
        Assert.Empty(LeerDocumentos());
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    private static async Task AssertInformaLaFallaAsync(HttpClient cliente, int id, HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(RutaDocumentos(id), respuesta.Headers.Location!.OriginalString);
        string ficha = await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location));
        Assert.Contains(MensajeFalla, ficha);
        Assert.DoesNotContain(MensajeExito, ficha);
    }

    private List<DocumentoProyecto> LeerDocumentos()
    {
        List<DocumentoProyecto> documentos = [];
        ConContexto(contexto => documentos = contexto.DocumentosProyecto.AsNoTracking().OrderBy(d => d.Id).ToList());
        return documentos;
    }

    private void ConContexto(Action<EopDbContext> accion)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        accion(alcance.ServiceProvider.GetRequiredService<EopDbContext>());
    }

    private void AssertErrorDelArchivo(string mensaje, string ficha)
    {
        Assert.Matches($"data-valmsg-for=\"Archivo\"[^>]*>{Regex.Escape(mensaje)}<", ficha);
        AssertNadaGuardado();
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
        HttpClient cliente, int id, string tipo, byte[]? contenido, string nombre, int? idDelEnvio = null, string? tipoContenido = null)
    {
        string ficha = await LeerHtmlAsync(await cliente.GetAsync(RutaDocumentos(id)));

        using MultipartFormDataContent formulario = ArmarFormulario(LeerToken(ficha), tipo, contenido, nombre, tipoContenido);

        return await cliente.PostAsync($"/Proyectos/CargarDocumento/{idDelEnvio ?? id}", formulario);
    }

    private static MultipartFormDataContent ArmarFormulario(
        string token, string tipo, byte[]? contenido, string nombre, string? tipoContenido = null)
    {
        var formulario = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(tipo), "TipoDocumentoId" }
        };
        if (contenido != null)
        {
            var archivo = new ByteArrayContent(contenido);
            if (tipoContenido != null)
            {
                archivo.Headers.ContentType = new MediaTypeHeaderValue(tipoContenido);
            }

            formulario.Add(archivo, "Archivo", nombre);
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

    private int CrearProyecto(int numero = 1)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var proyecto = new Proyecto
        {
            Codigo = $"PRO-20261219-DOCUMENTOS-{numero:0000}",
            NumeroCorrelativo = numero,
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

    private sealed class AlmacenamientoQueCancelaAlTerminar(CancellationTokenSource cancelacion) : IServicioAlmacenamiento
    {
        public Task<string> GuardarAsync(ArchivoParaGuardar archivo, CancellationToken cancellationToken = default)
        {
            cancelacion.Cancel();
            return Task.FromResult($"{archivo.Carpeta}/{Guid.NewGuid():N}.pdf");
        }

        public Task<ArchivoDescargado?> ObtenerAsync(string referencia, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task EliminarNoRegistradoAsync(string referencia, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
