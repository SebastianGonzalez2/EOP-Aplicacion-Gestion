using System.Net;
using System.Text;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Integracion;

public partial class ConfirmarDatosSqlServerTests
{
    [FactConSqlServer]
    public async Task ValidarPdf_OperadorResponsable_PuedeValidar()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Operador, esResponsable: true);

        await ConfirmarDesdeElResumenAsync(navegador);

        string antes = await FotoDelPresupuestoAsync();

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.Contains("id=\"formulario-pdf\"", pagina);

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        pagina = await LeerPaginaAsync(
            navegador, respuesta.Headers.Location!.ToString());

        Assert.Contains(
            "El archivo superó las comprobaciones de formato PDF",
            pagina);

        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task ValidarPdf_ArchivoIncorrecto_SeRechaza()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Supervisor);

        await ConfirmarDesdeElResumenAsync(navegador);

        byte[] archivoIncorrecto = Encoding.UTF8.GetBytes(
            "Este archivo no es un PDF.");

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", archivoIncorrecto);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        string pagina = await LeerPaginaAsync(
            navegador, respuesta.Headers.Location!.ToString());

        Assert.Contains(
            "El archivo seleccionado no tiene un formato PDF válido.",
            pagina);
    }

    [FactConSqlServer]
    public async Task ValidarPdf_OperadorNoResponsable_AccesoDenegado()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabrica();

        var supervisor = await IniciarSesionAsync(
            fabrica, RolUsuario.Supervisor);

        await ConfirmarDesdeElResumenAsync(supervisor);

        var operador = await IniciarSesionAsync(
            fabrica, RolUsuario.Operador);

        using var respuesta = await EnviarPdfAsync(
            operador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        Assert.Contains(
            "/Cuenta/AccesoDenegado",
            respuesta.Headers.Location!.ToString());
    }

    [FactConSqlServer]
    public async Task ValidarPdf_PresupuestoAprobado_AccesoDenegado()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Administrador);

        await ConfirmarDesdeElResumenAsync(navegador);

        await CambiarEstadoAsync(EstadoPresupuesto.Aprobado);

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.DoesNotContain("id=\"formulario-pdf\"", pagina);

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        Assert.Contains(
            "/Cuenta/AccesoDenegado",
            respuesta.Headers.Location!.ToString());
    }

    [FactConSqlServer]
    public async Task ValidarPdf_SinConfirmacion_NoPermiteValidar()
    {
        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Supervisor);

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        Assert.Equal(
            RutaResumen(_presupuestoId),
            respuesta.Headers.Location!.ToString());
    }

    [FactConSqlServer]
    public async Task ValidarPdf_ConfirmacionDesactualizada_SeRechaza()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Operador, esResponsable: true);

        await ConfirmarDesdeElResumenAsync(navegador);

        await AgregarTrasladoPendienteAsync(navegador);

        await GuardarBorradorAsync(navegador);

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.DoesNotContain("id=\"formulario-pdf\"", pagina);

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        pagina = await LeerPaginaAsync(
            navegador, respuesta.Headers.Location!.ToString());

        Assert.Contains(
            "Confirmá nuevamente los datos del presupuesto antes de cargar el PDF.",
            pagina);
    }

    private async Task<HttpResponseMessage> EnviarPdfAsync(
        FabricaConEntraSimulado.Navegador navegador,
        string nombreArchivo,
        byte[] bytes)
    {
        string token = await navegador.ObtenerTokenAntifalsificacionAsync();

        using var formulario = new MultipartFormDataContent();

        formulario.Add(
            new StringContent(token),
            "__RequestVerificationToken");

        var archivo = new ByteArrayContent(bytes);

        archivo.Headers.ContentType =
            new System.Net.Http.Headers.MediaTypeHeaderValue(
                "application/pdf");

        formulario.Add(archivo, "archivoPdf", nombreArchivo);

        using var solicitud = new HttpRequestMessage(
            HttpMethod.Post,
            $"/ConceptosPresupuesto/ValidarPdf/{_presupuestoId}");

        solicitud.Content = formulario;

        return await navegador.EnviarAsync(solicitud);
    }
}