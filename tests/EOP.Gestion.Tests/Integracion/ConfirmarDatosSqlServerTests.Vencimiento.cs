using System.Net;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Integraciones.DatosUruguay;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S4-T24 (US-019, RF-35 y RF-36):
// Verificamos el vencimiento desde la aplicación web
// hasta la persistencia en SQL Server.
public partial class ConfirmarDatosSqlServerTests
{
    [TheoryConSqlServer]
    [InlineData(RespuestaClientePresupuesto.Aprobar)]
    [InlineData(RespuestaClientePresupuesto.Rechazar)]
    [InlineData(RespuestaClientePresupuesto.SolicitudDeModificacion)]
    public async Task ConfirmarRespuestaVencida_BloqueaOperacionYActualizaEstado(
        RespuestaClientePresupuesto accion)
    {
        await PrepararRespuestaComercialAsync();

        Presupuesto antes =
            await LeerPresupuestoAsync(_presupuestoId);

        DateOnly fechaVencimiento =
            antes.FechaVencimiento!.Value;

        // Simulamos la medianoche del día del vencimiento
        // en Uruguay utilizando un reloj fijo.
        var fechaActual = new DateTimeOffset(
            fechaVencimiento.Year,
            fechaVencimiento.Month,
            fechaVencimiento.Day,
            3, 0, 0,
            TimeSpan.Zero);

        await using var fabrica = new FabricaConEntraSimulado(
            _cadenaConexion,
            servicios =>
            {
                servicios.AddSingleton<TimeProvider>(
                    new RelojFijo(fechaActual));

                servicios.AddHttpClient<ClienteDatosUruguay>()
                    .ConfigurePrimaryHttpMessageHandler(
                        () => _datosUruguay);
            });

        var navegador = await IniciarSesionAsync(
            fabrica,
            RolUsuario.Supervisor);

        var formulario = await LeerFormularioRespuestaAsync(
            navegador,
            accion);

        formulario.Campos["respuestaConfirmada"] = "true";

        if (accion == RespuestaClientePresupuesto.Rechazar)
        {
            formulario.Campos["MotivoRechazo"] = "Otro";
        }

        HttpResponseMessage respuesta =
            await navegador.PostAsync(
                formulario.Ruta,
                formulario.Campos);

        // El usuario vuelve al listado de presupuestos.
        Assert.Equal(
            HttpStatusCode.Redirect,
            respuesta.StatusCode);

        Assert.Equal(
            "/Presupuestos",
            respuesta.Headers.Location!.ToString());

        Presupuesto despues =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(
            EstadoPresupuesto.Vencido,
            despues.Estado);

        Assert.Null(despues.MotivoRechazo);

        Assert.Null(despues.ProyectoId);

        Assert.True(despues.PdfComercialVigente);

        Assert.Equal(0, await ContarProyectosAsync());

        Assert.Equal(
            antes.FechaVencimiento,
            despues.FechaVencimiento);

        Assert.Equal(
            antes.TotalUYUConfirmado,
            despues.TotalUYUConfirmado);

        Assert.Equal(
            antes.TotalUSDConfirmado,
            despues.TotalUSDConfirmado);

        // Una vez vencido, el listado ya no debe
        // ofrecer las acciones de respuesta comercial.
        string listado = await LeerPaginaAsync(
            navegador,
            "/Presupuestos");

        Assert.DoesNotContain(
            "RegistrarRespuesta",
            listado);
    }
}