using System.Net;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S4-T11 (US-014, RF-38, RF-73): descarga del Excel desde Documentos, por HTTP con la aplicación real.
public partial class ConfirmarDatosSqlServerTests
{
    private const string TipoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [FactConSqlServer]
    public async Task DescargarExcel_ConConfirmacionVigente_DescargaLasVecesQueHagaFaltaSinModificarElPresupuesto()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await ConfirmarDesdeElResumenAsync(navegador);
        Presupuesto antes = await LeerPresupuestoAsync(_presupuestoId);

        Assert.False(BotonExcelDeshabilitado(await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId))));

        for (int intento = 0; intento < 2; intento++)
        {
            HttpResponseMessage respuesta = await navegador.GetAsync(RutaExcel(_presupuestoId));

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Equal(TipoExcel, respuesta.Content.Headers.ContentType!.MediaType);
            Assert.Equal("attachment", respuesta.Content.Headers.ContentDisposition!.DispositionType);
            Assert.Equal(
                GenerarExcelPresupuesto.ArmarNombreArchivo(antes.Codigo),
                respuesta.Content.Headers.ContentDisposition.FileNameStar);
            Assert.True(respuesta.Headers.CacheControl!.NoStore);
            using var libro = new XLWorkbook(await respuesta.Content.ReadAsStreamAsync());
            Assert.Equal(4, libro.Worksheets.Count);
        }

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(
            (antes.Estado, antes.TotalUYUConfirmado, antes.TotalUSDConfirmado, antes.CotizacionConfirmada, antes.FechaConfirmacion, antes.ConfirmacionDesactualizada),
            (despues.Estado, despues.TotalUYUConfirmado, despues.TotalUSDConfirmado, despues.CotizacionConfirmada, despues.FechaConfirmacion, despues.ConfirmacionDesactualizada));
        Assert.Equal(4, await ContarConceptosAsync());
    }

    [FactConSqlServer]
    public async Task DescargarExcel_SinConfirmar_ElServidorLoRechazaConElMotivo()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        HttpResponseMessage respuesta = await navegador.GetAsync(RutaExcel(_presupuestoId));

        await AssertRechazoAsync(respuesta, HttpStatusCode.Conflict, GenerarExcelPresupuesto.MensajeSinDatosConfirmados);
    }

    [FactConSqlServer]
    public async Task DescargarExcel_ConConfirmacionDesactualizada_SeDeshabilitaHastaVolverAConfirmar()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await ConfirmarDesdeElResumenAsync(navegador);
        await AgregarTrasladoPendienteAsync(navegador);

        // Los cambios sin guardar no desactualizan la confirmación ni se pierden al descargar.
        Assert.Equal(HttpStatusCode.OK, (await navegador.GetAsync(RutaExcel(_presupuestoId))).StatusCode);
        Assert.Contains(
            "data-cambios-pendientes=\"true\"",
            await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId) + "?esperabaCambiosPendientes=true"));

        await GuardarBorradorAsync(navegador);

        string documentos = await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId));
        Assert.True(BotonExcelDeshabilitado(documentos));
        Assert.Contains(GenerarExcelPresupuesto.MensajeConfirmacionDesactualizada, documentos);
        await AssertRechazoAsync(
            await navegador.GetAsync(RutaExcel(_presupuestoId)),
            HttpStatusCode.Conflict,
            GenerarExcelPresupuesto.MensajeConfirmacionDesactualizada);

        await ConfirmarDesdeElResumenAsync(navegador);

        Assert.False(BotonExcelDeshabilitado(await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId))));
        Assert.Equal(HttpStatusCode.OK, (await navegador.GetAsync(RutaExcel(_presupuestoId))).StatusCode);
    }

    [FactConSqlServer]
    public async Task DescargarExcel_ExigeAccesoDeConsultaYNoPermisoDeEdicion()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var supervisor = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await ConfirmarDesdeElResumenAsync(supervisor);
        var operadorAjeno = await IniciarSesionAsync(fabrica, RolUsuario.Operador);

        HttpResponseMessage rechazo = await operadorAjeno.GetAsync(RutaExcel(_presupuestoId));

        Assert.Equal(HttpStatusCode.Redirect, rechazo.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", rechazo.Headers.Location!.ToString());

        await CambiarEstadoAsync(EstadoPresupuesto.Aprobado);

        Assert.Equal(HttpStatusCode.OK, (await supervisor.GetAsync(RutaExcel(_presupuestoId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await supervisor.GetAsync(RutaExcel(999999))).StatusCode);
    }

    [FactConSqlServer]
    public async Task DescargarExcel_SiFallaLaGeneracion_InformaSinExponerDetalles()
    {
        PublicarCotizacion();
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion, servicios =>
        {
            servicios.AddHttpClient<EOP.Gestion.Infrastructure.Integraciones.DatosUruguay.ClienteDatosUruguay>()
                .ConfigurePrimaryHttpMessageHandler(() => _datosUruguay);
            servicios.AddScoped<IGeneradorExcelPresupuesto, GeneradorQueFalla>();
        });
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await ConfirmarDesdeElResumenAsync(navegador);

        HttpResponseMessage respuesta = await navegador.GetAsync(RutaExcel(_presupuestoId));

        await AssertRechazoAsync(respuesta, HttpStatusCode.InternalServerError, "No se pudo generar el Excel");
        Assert.DoesNotContain("detalle interno", await respuesta.Content.ReadAsStringAsync());
    }

    private static string RutaExcel(int presupuestoId) => $"/ConceptosPresupuesto/DescargarExcel/{presupuestoId}";

    private static bool BotonExcelDeshabilitado(string pagina)
    {
        Match boton = Regex.Match(pagina, "<button[^>]*id=\"boton-generar-excel\"[^>]*>");
        Assert.True(boton.Success, "Documentos no tiene el botón Generar Excel.");
        return boton.Value.Contains("disabled");
    }

    private static async Task AssertRechazoAsync(HttpResponseMessage respuesta, HttpStatusCode estado, string mensaje)
    {
        Assert.Equal(estado, respuesta.StatusCode);
        Assert.Equal("text/plain", respuesta.Content.Headers.ContentType!.MediaType);
        Assert.Contains(mensaje, await respuesta.Content.ReadAsStringAsync());
    }

    private sealed class GeneradorQueFalla : IGeneradorExcelPresupuesto
    {
        public byte[] Generar(ContenidoExcelPresupuesto contenido) => throw new InvalidOperationException("detalle interno");
    }
}
