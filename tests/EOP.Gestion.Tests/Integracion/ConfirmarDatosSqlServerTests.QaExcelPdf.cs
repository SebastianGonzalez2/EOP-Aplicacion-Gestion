using System.Net;
using System.Net.Http.Headers;
using System.Text;
using ClosedXML.Excel;
using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Infrastructure.Excel;
using EOP.Gestion.Infrastructure.Integraciones.DatosUruguay;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EOP.Gestion.Tests.Integracion;

// S4-T32 (QA de US-014 y US-016; RF-37, RF-38, RF-44; RNF-4, RNF-5, RNF-10, RNF-13): escenarios
// de Excel y PDF comercial por HTTP, con la aplicación real y SQL Server, que no cubrían las
// pruebas de S4-T10 a S4-T17. Azure Blob Storage se reemplaza por AlmacenamientoPdfDePrueba.
public partial class ConfirmarDatosSqlServerTests
{
    private const string NombrePdfComercial = "Pres. 20261130 - Proyecto Confirmación.pdf";

    // ----- Excel -----

    // US-014, «nueva publicación de la cotización»: con la DI real (servicio de cotizaciones incluido).
    [FactConSqlServer]
    public async Task DescargarExcel_TrasOtraPublicacionDeLaCotizacion_DescargaLoConfirmado()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await ConfirmarDesdeElResumenAsync(navegador);
        PublicarNuevaCotizacion(fabrica, 45m);

        Assert.False(BotonExcelDeshabilitado(await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId))));

        HttpResponseMessage respuesta = await navegador.GetAsync(RutaExcel(_presupuestoId));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using var libro = new XLWorkbook(await respuesta.Content.ReadAsStreamAsync());
        Assert.Equal("PRES-20261130-CONFIRMA-0001", ValorExcel(libro.Worksheet(GeneradorExcelPresupuesto.HojaResumen), "Código").GetString());
        var margen = libro.Worksheet(GeneradorExcelPresupuesto.HojaMargen);
        Assert.Equal(155, ValorExcel(margen, "Importe total del presupuesto expresado en USD").GetDouble());
        Assert.Equal(6200, ValorExcel(margen, "Importe total del presupuesto expresado en UYU").GetDouble());
        Assert.Equal(40, ValorExcel(margen, "Cotización aplicada (UYU por USD)").GetDouble());
        Assert.Equal(
            _fechaPublicacion.ToDateTime(TimeOnly.MinValue),
            ValorExcel(margen, "Fecha de publicación de la cotización").GetDateTime());
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).ConfirmacionDesactualizada);
    }

    // RF-38: el rechazo por falta de confirmación actualizada no escribe nada en el presupuesto.
    [FactConSqlServer]
    public async Task DescargarExcel_SolicitudesDirectasRechazadas_NoModificanElPresupuesto()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        string sinConfirmar = await FotoDelPresupuestoAsync();
        await AssertRechazoAsync(
            await navegador.GetAsync(RutaExcel(_presupuestoId)),
            HttpStatusCode.Conflict,
            GenerarExcelPresupuesto.MensajeSinDatosConfirmados);
        Assert.Equal(sinConfirmar, await FotoDelPresupuestoAsync());

        await ConfirmarDesdeElResumenAsync(navegador);
        await AgregarTrasladoPendienteAsync(navegador);
        await GuardarBorradorAsync(navegador);

        string desactualizado = await FotoDelPresupuestoAsync();
        await AssertRechazoAsync(
            await navegador.GetAsync(RutaExcel(_presupuestoId)),
            HttpStatusCode.Conflict,
            GenerarExcelPresupuesto.MensajeConfirmacionDesactualizada);
        Assert.Equal(desactualizado, await FotoDelPresupuestoAsync());
    }

    // RNF-4: un usuario que se inactiva con la sesión abierta deja de poder descargar.
    [FactConSqlServer]
    public async Task DescargarExcel_UsuarioInactivadoConLaSesionAbierta_NoDescarga()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await ConfirmarDesdeElResumenAsync(navegador);
        Assert.Equal(HttpStatusCode.OK, (await navegador.GetAsync(RutaExcel(_presupuestoId))).StatusCode);

        Usuario supervisor = await LeerUsuarioDeLaSesionAsync(RolUsuario.Supervisor);
        await fabrica.ModificarUsuarioAsync(supervisor.Id, usuario => usuario.Activo = false);

        HttpResponseMessage respuesta = await navegador.GetAsync(RutaExcel(_presupuestoId));

        Assert.NotEqual(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.NotEqual(TipoExcel, respuesta.Content.Headers.ContentType?.MediaType);
    }

    // ----- PDF comercial: consulta, previsualización y descarga (S4-T17, RF-34, RF-44, RNF-5) -----

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Supervisor)]
    [InlineData(RolUsuario.Administrador)]
    public async Task ConsultarPdf_UsuarioAutorizado_LoPrevisualizaYLoDescargaSinExponerLaReferencia(RolUsuario rol)
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarConPdfVigenteAsync(fabrica, rol);
        byte[] pdf = _almacenamientoPdf.ContenidoGuardado!;
        await CambiarEstadoAsync(EstadoPresupuesto.ParaRevisionInterna);
        string antes = await FotoDelPresupuestoAsync();
        string referencia = (await LeerPresupuestoAsync(_presupuestoId)).ReferenciaPdfComercial!;

        HttpResponseMessage vista = await navegador.GetAsync(RutaConsultarPdf(_presupuestoId));

        Assert.Equal(HttpStatusCode.OK, vista.StatusCode);
        Assert.Equal("application/pdf", vista.Content.Headers.ContentType!.MediaType);
        Assert.Null(vista.Content.Headers.ContentDisposition);
        Assert.Equal(pdf, await vista.Content.ReadAsByteArrayAsync());
        AssertRespuestaPrivada(vista, referencia);

        HttpResponseMessage descarga = await navegador.GetAsync(RutaConsultarPdf(_presupuestoId, descargar: true));

        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal("application/pdf", descarga.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", descarga.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(NombrePdfComercial, descarga.Content.Headers.ContentDisposition.FileNameStar);
        Assert.Equal(pdf, await descarga.Content.ReadAsByteArrayAsync());
        AssertRespuestaPrivada(descarga, referencia);

        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // Tras sustituir el PDF, la consulta entrega el último cargado (RF-44: una sola versión vigente).
    [FactConSqlServer]
    public async Task ConsultarPdf_TrasSustituirlo_EntregaElPdfNuevo()
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarConPdfVigenteAsync(fabrica, RolUsuario.Supervisor);
        byte[] primero = _almacenamientoPdf.ContenidoGuardado!;
        byte[] segundo = PdfDePrueba.Crear().Concat(Encoding.ASCII.GetBytes("\n")).ToArray();

        await LeerDestinoDelEnvioAsync(navegador, "Segunda.pdf", segundo);
        await CambiarEstadoAsync(EstadoPresupuesto.ParaRevisionInterna);

        HttpResponseMessage descarga = await navegador.GetAsync(RutaConsultarPdf(_presupuestoId, descargar: true));

        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        byte[] descargado = await descarga.Content.ReadAsByteArrayAsync();
        Assert.Equal(segundo, descargado);
        Assert.NotEqual(primero, descargado);
        Assert.Equal(NombrePdfComercial, descarga.Content.Headers.ContentDisposition!.FileNameStar);
    }

    // RF-73 / RNF-4: el Operador no accede, aunque sea el Responsable, y no se lee el almacenamiento.
    [FactConSqlServer]
    public async Task ConsultarPdf_Operador_AccesoDenegadoSinLeerElAlmacenamiento()
    {
        await using var fabrica = CrearFabricaPdf();
        var operador = await IniciarConPdfVigenteAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await CambiarEstadoAsync(EstadoPresupuesto.ParaRevisionInterna);

        foreach (bool descargar in new[] { false, true })
        {
            HttpResponseMessage respuesta = await operador.GetAsync(RutaConsultarPdf(_presupuestoId, descargar));

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
        }

        Assert.Equal(0, _almacenamientoPdf.CantidadLecturas);
    }

    // Solicitudes directas cuando no se cumplen las condiciones: no se entrega el archivo.
    [TheoryConSqlServer]
    [InlineData("borrador", "El presupuesto debe estar en revisión interna.")]
    [InlineData("desactualizado", "El presupuesto debe tener un PDF comercial vigente.")]
    public async Task ConsultarPdf_SolicitudDirectaSinCondiciones_SeRechazaSinLeerElAlmacenamiento(
        string caso, string mensaje)
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarConPdfVigenteAsync(fabrica, RolUsuario.Supervisor);

        if (caso == "desactualizado")
        {
            await GuardarModificacionTecnicaAsync(navegador);
            await CambiarEstadoAsync(EstadoPresupuesto.ParaRevisionInterna);
        }

        string antes = await FotoDelPresupuestoAsync();

        HttpResponseMessage respuesta = await navegador.GetAsync(RutaConsultarPdf(_presupuestoId, descargar: true));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal(mensaje, await respuesta.Content.ReadAsStringAsync());
        Assert.Equal(0, _almacenamientoPdf.CantidadLecturas);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task ConsultarPdf_SinPdfOPresupuestoInexistente_NoEntregaNada()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        await ConfirmarDesdeElResumenAsync(navegador);
        await CambiarEstadoAsync(EstadoPresupuesto.ParaRevisionInterna);

        HttpResponseMessage sinPdf = await navegador.GetAsync(RutaConsultarPdf(_presupuestoId));
        HttpResponseMessage inexistente = await navegador.GetAsync(RutaConsultarPdf(999999));

        Assert.Equal(HttpStatusCode.Conflict, sinPdf.StatusCode);
        Assert.Equal("El presupuesto debe tener un PDF comercial vigente.", await sinPdf.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal(0, _almacenamientoPdf.CantidadLecturas);
    }

    // RNF-13 / RNF-5: si el archivo falta o el almacenamiento falla, se informa sin detalles internos.
    [TheoryConSqlServer]
    [InlineData(false, HttpStatusCode.NotFound, "No se encontró el PDF comercial en el almacenamiento.")]
    [InlineData(true, HttpStatusCode.InternalServerError, "No se pudo recuperar la propuesta comercial. Intentá nuevamente.")]
    public async Task ConsultarPdf_ArchivoFaltanteOAlmacenamientoCaido_InformaSinExponerDetalles(
        bool almacenamientoCaido, HttpStatusCode estadoEsperado, string mensaje)
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarConPdfVigenteAsync(fabrica, RolUsuario.Supervisor);
        await CambiarEstadoAsync(EstadoPresupuesto.ParaRevisionInterna);
        Presupuesto presupuesto = await LeerPresupuestoAsync(_presupuestoId);
        string antes = await FotoDelPresupuestoAsync();

        if (almacenamientoCaido)
        {
            _almacenamientoPdf.DebeFallarAlLeer = true;
        }
        else
        {
            _almacenamientoPdf.Archivos.Clear();
        }

        HttpResponseMessage respuesta = await navegador.GetAsync(RutaConsultarPdf(_presupuestoId, descargar: true));
        string cuerpo = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(estadoEsperado, respuesta.StatusCode);
        Assert.Equal(mensaje, cuerpo);
        Assert.DoesNotContain(presupuesto.ReferenciaPdfComercial!, cuerpo);
        Assert.DoesNotContain("simulado", cuerpo);
        Assert.Equal(1, _almacenamientoPdf.CantidadLecturas);

        // El PDF sigue asociado y vigente: un error al leer no cambia la base.
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // ----- PDF comercial: carga por solicitudes directas (S4-T13 a S4-T15, RNF-10) -----

    // Archivos que no pasan alguna de las validaciones del servidor. El último tiene cabecera y
    // marcador final, así que solo lo rechaza el validador de estructura registrado en la app.
    [TheoryConSqlServer]
    [InlineData("sin-archivo", "Seleccioná un archivo PDF.")]
    [InlineData("vacio", "El archivo seleccionado está vacío.")]
    [InlineData("extension", "La propuesta comercial debe estar en formato PDF.")]
    [InlineData("sin-marcador-final", "El archivo PDF está incompleto o tiene un formato incorrecto.")]
    [InlineData("estructura", "No se pudo abrir el documento. Seleccioná un PDF válido que se pueda leer.")]
    public async Task ValidarPdf_SolicitudDirectaConArchivoInvalido_NoLlegaAlAlmacenamiento(
        string caso, string mensaje)
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await ConfirmarDesdeElResumenAsync(navegador);
        string antes = await FotoDelPresupuestoAsync();

        (string? nombre, byte[]? bytes) = caso switch
        {
            "sin-archivo" => ((string?)null, (byte[]?)null),
            "vacio" => ("Propuesta.pdf", Array.Empty<byte>()),
            "extension" => ("Propuesta.docx", PdfDePrueba.Crear()),
            "sin-marcador-final" => ("Propuesta.pdf", PdfDePrueba.Crear()[..^8]),
            _ => ("Propuesta.pdf", Encoding.ASCII.GetBytes("%PDF-1.4\nEste documento es falso.\n%%EOF"))
        };

        using var respuesta = await EnviarArchivoAsync(navegador, _presupuestoId, nombre, bytes);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains(mensaje, await LeerPaginaAsync(navegador, respuesta.Headers.Location!.ToString()));
        await ComprobarQueNoSeGuardoPdfAsync();
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task ValidarPdf_PresupuestoInexistente_NoEncontradoSinGuardarArchivos()
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);

        using var respuesta = await EnviarArchivoAsync(navegador, 999999, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal(0, _almacenamientoPdf.CantidadIntentos);
    }

    // RNF-13: sin configuración de Azure (el servicio no se puede crear) la carga se informa y no
    // deja una referencia en la base; el resto de Documentos y el Excel siguen funcionando.
    [FactConSqlServer]
    public async Task ValidarPdf_AlmacenamientoSinConfigurar_InformaYLaAplicacionSigueFuncionando()
    {
        PublicarCotizacion();
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion, servicios =>
        {
            servicios.AddHttpClient<ClienteDatosUruguay>().ConfigurePrimaryHttpMessageHandler(() => _datosUruguay);
            servicios.RemoveAll<IServicioAlmacenamiento>();
            servicios.AddSingleton<IServicioAlmacenamiento>(_ =>
                throw new InvalidOperationException("Falta 'AlmacenamientoBlob:NombreCuenta'."));
        });
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await ConfirmarDesdeElResumenAsync(navegador);
        string antes = await FotoDelPresupuestoAsync();

        using var respuesta = await EnviarArchivoAsync(navegador, _presupuestoId, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        string pagina = await LeerPaginaAsync(navegador, respuesta.Headers.Location!.ToString());
        Assert.Contains("El almacenamiento de archivos no está disponible.", pagina);
        Assert.DoesNotContain("AlmacenamientoBlob", pagina);
        Assert.Contains("id=\"formulario-pdf\"", pagina);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(HttpStatusCode.OK, (await navegador.GetAsync(RutaExcel(_presupuestoId))).StatusCode);
    }

    // ----- Ayudas -----

    private static string RutaConsultarPdf(int presupuestoId, bool descargar = false) =>
        $"/ConceptosPresupuesto/ConsultarPdfComercial/{presupuestoId}" + (descargar ? "?descargar=true" : "");

    private static IXLCell ValorExcel(IXLWorksheet hoja, string etiqueta)
    {
        var celda = hoja.CellsUsed().First(c => c.DataType == XLDataType.Text && c.GetString() == etiqueta);
        int ultimaColumna = celda.IsMerged() ? celda.MergedRange().LastColumn().ColumnNumber() : celda.Address.ColumnNumber;
        return hoja.Cell(celda.Address.RowNumber, ultimaColumna + 1);
    }

    private static void AssertRespuestaPrivada(HttpResponseMessage respuesta, string referencia)
    {
        Assert.Equal("nosniff", respuesta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.True(respuesta.Headers.CacheControl!.NoStore);
        Assert.DoesNotContain(referencia, respuesta.Headers.ToString() + respuesta.Content.Headers);
    }

    // Como EnviarPdfAsync, pero permite omitir el archivo o elegir el presupuesto.
    private static async Task<HttpResponseMessage> EnviarArchivoAsync(
        FabricaConEntraSimulado.Navegador navegador, int presupuestoId, string? nombreArchivo, byte[]? bytes)
    {
        using var formulario = new MultipartFormDataContent
        {
            { new StringContent(await navegador.ObtenerTokenAntifalsificacionAsync()), "__RequestVerificationToken" }
        };

        if (nombreArchivo != null && bytes != null)
        {
            var archivo = new ByteArrayContent(bytes);
            archivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            formulario.Add(archivo, "archivoPdf", nombreArchivo);
        }

        using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"/ConceptosPresupuesto/ValidarPdf/{presupuestoId}")
        {
            Content = formulario
        };

        return await navegador.EnviarAsync(solicitud);
    }
}
