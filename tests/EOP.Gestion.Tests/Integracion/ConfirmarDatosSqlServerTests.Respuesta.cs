using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T20 (US-019, RF-35 y RF-73):
// Comprobamos las acciones de respuesta desde
// la aplicación web hasta SQL Server.
public partial class ConfirmarDatosSqlServerTests
{
    [TheoryConSqlServer]
    [InlineData(RolUsuario.Supervisor, 3)]
    [InlineData(RolUsuario.Administrador, 3)]
    [InlineData(RolUsuario.Operador, 0)]
    public async Task AccionesRespuesta_ListadoRespetaPermisos(
        RolUsuario rol,
        int cantidadEsperada)
    {
        await PrepararRespuestaComercialAsync();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            rol,
            esResponsable: true);

        string html = await LeerPaginaAsync(
            navegador,
            "/Presupuestos");

        // Solo contamos los enlaces que permiten
        // registrar una respuesta comercial.
        int cantidad = Regex.Matches(
            html,
            "href=\"[^\"]*RegistrarRespuesta[^\"]*\"")
            .Count;

        Assert.Equal(cantidadEsperada, cantidad);

        if (cantidadEsperada == 3)
        {
            Assert.Contains("respuesta=Aprobar", html);
            Assert.Contains("respuesta=Rechazar", html);
            Assert.Contains(
                "respuesta=SolicitudDeModificacion",
                html);
        }
    }

    [FactConSqlServer]
    public async Task AccionesRespuesta_PresupuestoVencidoNoOfreceAcciones()
    {
        await PrepararRespuestaComercialAsync();

        await CambiarEstadoAsync(
            EstadoPresupuesto.Vencido);

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            RolUsuario.Supervisor);

        string html = await LeerPaginaAsync(
            navegador,
            "/Presupuestos");

        Assert.DoesNotContain(
            "RegistrarRespuesta",
            html);

        // Tampoco se permite acceder directamente
        // escribiendo la dirección en el navegador.
        HttpResponseMessage respuesta =
            await navegador.GetAsync(
                $"/ConceptosPresupuesto/RegistrarRespuesta/{_presupuestoId}?respuesta=Rechazar");

        Assert.Equal(
            HttpStatusCode.Redirect,
            respuesta.StatusCode);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(
            EstadoPresupuesto.Vencido,
            presupuesto.Estado);
    }

    [FactConSqlServer]
    public async Task ConfirmarRechazo_DesdeFormularioGuardaEstadoYMotivo()
    {
        await PrepararRespuestaComercialAsync();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            RolUsuario.Supervisor);

        var formulario =
            await LeerFormularioRespuestaAsync(
                navegador,
                RespuestaClientePresupuesto.Rechazar);

        // Abrir el formulario todavía no cambia el estado.
        Presupuesto antes =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            antes.Estado);

        Assert.Null(antes.MotivoRechazo);

        formulario.Campos["MotivoRechazo"] = "Otro";

        formulario.Campos["respuestaConfirmada"] = "true";

        HttpResponseMessage respuesta =
            await navegador.PostAsync(
                formulario.Ruta,
                formulario.Campos);

        Assert.Equal(
            HttpStatusCode.Redirect,
            respuesta.StatusCode);

        Presupuesto despues =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(
            EstadoPresupuesto.Rechazado,
            despues.Estado);

        Assert.Equal<MotivoRechazoPresupuesto?>(
            MotivoRechazoPresupuesto.Otro,
            despues.MotivoRechazo);

        Assert.Null(despues.ProyectoId);
    }

    [TheoryConSqlServer]
    [InlineData(false, "Otro")]
    [InlineData(true, "")]
    public async Task ConfirmarRechazo_SinConfirmacionOMotivoNoGuarda(
        bool confirmado,
        string motivo)
    {
        await PrepararRespuestaComercialAsync();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            RolUsuario.Supervisor);

        var formulario =
            await LeerFormularioRespuestaAsync(
                navegador,
                RespuestaClientePresupuesto.Rechazar);

        string antes = await FotoDelPresupuestoAsync();

        formulario.Campos["MotivoRechazo"] = motivo;

        if (confirmado)
        {
            formulario.Campos["respuestaConfirmada"] = "true";
        }

        HttpResponseMessage respuesta =
            await navegador.PostAsync(
                formulario.Ruta,
                formulario.Campos);

        Assert.Equal(
            HttpStatusCode.Redirect,
            respuesta.StatusCode);

        Assert.Equal(
            antes,
            await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task ConfirmarSolicitudModificacion_DesdeFormularioGuardaEstado()
    {
        await PrepararRespuestaComercialAsync();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            RolUsuario.Supervisor);

        var formulario =
            await LeerFormularioRespuestaAsync(
                navegador,
                RespuestaClientePresupuesto.SolicitudDeModificacion);

        formulario.Campos["respuestaConfirmada"] = "true";

        HttpResponseMessage respuesta =
            await navegador.PostAsync(
                formulario.Ruta,
                formulario.Campos);

        Assert.Equal(
            HttpStatusCode.Redirect,
            respuesta.StatusCode);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(
            EstadoPresupuesto.SolicitudDeModificacionDelCliente,
            presupuesto.Estado);

        Assert.True(
            presupuesto.PdfComercialDesactualizado);

        Assert.False(
            presupuesto.ConfirmacionDesactualizada);
    }

    [FactConSqlServer]
    public async Task ConfirmarAprobacionSinProyecto_RedirigeACreacion()
    {
        await PrepararRespuestaComercialAsync();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            RolUsuario.Supervisor);

        var formulario =
            await LeerFormularioRespuestaAsync(
                navegador,
                RespuestaClientePresupuesto.Aprobar);

        formulario.Campos["respuestaConfirmada"] = "true";

        string antes = await FotoDelPresupuestoAsync();

        HttpResponseMessage respuesta =
            await navegador.PostAsync(
                formulario.Ruta,
                formulario.Campos);

        Assert.Equal(
            HttpStatusCode.Redirect,
            respuesta.StatusCode);

        Assert.Equal(
            $"/Proyectos/CrearDesdePresupuesto/{_presupuestoId}",
            respuesta.Headers.Location!.ToString());

        // La aprobación todavía no queda registrada.
        Assert.Equal(
            antes,
            await FotoDelPresupuestoAsync());
    }

    // ----- Métodos auxiliares -----

    private async Task PrepararRespuestaComercialAsync()
    {
        using EopDbContext contexto = CrearContexto();

        Presupuesto presupuesto =
            await contexto.Presupuestos.SingleAsync(
                p => p.Id == _presupuestoId);

        DateTime ahora = DateTime.UtcNow;

        DateOnly hoy = DateOnly.FromDateTime(
            ZonaHorariaUruguay.ConvertirUtcALocal(ahora));

        presupuesto.Estado =
            EstadoPresupuesto.ParaRevisionInterna;

        presupuesto.ConfirmarDatosEconomicos(
            6200m,
            155m,
            40m,
            hoy.AddDays(-1),
            ahora);

        presupuesto.AsociarPdfComercial(
            "propuestas-comerciales/respuesta-prueba.pdf",
            "Propuesta comercial.pdf",
            ahora);

        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.WhatsApp,
            hoy,
            hoy);

        await contexto.SaveChangesAsync();
    }

    private async Task<(
        string Ruta,
        Dictionary<string, string> Campos)>
        LeerFormularioRespuestaAsync(
            FabricaConEntraSimulado.Navegador navegador,
            RespuestaClientePresupuesto respuesta)
    {
        string html = await LeerPaginaAsync(
            navegador,
            $"/ConceptosPresupuesto/RegistrarRespuesta/{_presupuestoId}?respuesta={respuesta}");

        Match formulario = Regex.Match(
            html,
            "<form\\b[^>]*\\baction=\"([^\"]*ConfirmarRespuesta[^\"]*)\"[^>]*>(.*?)</form>",
            RegexOptions.Singleline);

        Assert.True(formulario.Success);

        var campos = new Dictionary<string, string>();

        // Recuperamos los campos reales generados por Razor,
        // incluido el token de protección antifalsificación.
        foreach (Match campo in Regex.Matches(
            formulario.Groups[2].Value,
            "<input[^>]*>"))
        {
            string nombre = Regex.Match(
                campo.Value,
                "name=\"([^\"]+)\"").Groups[1].Value;

            string valor = Regex.Match(
                campo.Value,
                "value=\"([^\"]*)\"").Groups[1].Value;

            if (!string.IsNullOrEmpty(nombre))
            {
                campos[nombre] = valor;
            }
        }

        Assert.True(
            campos.ContainsKey("__RequestVerificationToken"));

        Assert.True(
            campos.ContainsKey("Respuesta"));

        Assert.NotEmpty(
            campos["__RequestVerificationToken"]);

        Assert.Matches(
            "name=\"respuestaConfirmada\"[^>]*value=\"true\"",
            formulario.Groups[2].Value);

        return (
            formulario.Groups[1].Value,
            campos);
    }
}