using System.Net;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T23 (US-019, US-027, RF-35, RF-52 y RF-73):
// la acción Aprobar de punta a punta (aplicación web y SQL Server real).
// Crear el proyecto y aprobar en una sola operación es de S4-T27, así que acá un presupuesto
// sin proyecto solo llega hasta el formulario de creación derivada y no cambia.
public partial class ConfirmarDatosSqlServerTests
{
    [TheoryConSqlServer]
    [InlineData(RolUsuario.Supervisor, true)]
    [InlineData(RolUsuario.Supervisor, false)]
    [InlineData(RolUsuario.Administrador, false)]
    public async Task Aprobar_ConProyecto_RegistraLaAprobacionSinCrearOtroProyecto(RolUsuario rol, bool clienteActivo)
    {
        await PrepararRespuestaComercialAsync();
        int proyectoId = await AsociarProyectoAlPresupuestoAsync();
        await CambiarActivoDelClienteAsync(clienteActivo);

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, rol);

        HttpResponseMessage respuesta = await ConfirmarAprobacionAsync(navegador);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal("/Presupuestos", respuesta.Headers.Location!.ToString());

        Presupuesto presupuesto = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(EstadoPresupuesto.Aprobado, presupuesto.Estado);
        Assert.Equal<int?>(proyectoId, presupuesto.ProyectoId);
        Assert.Null(presupuesto.MotivoRechazo);

        // No se creó otro proyecto y un cliente inactivo no se reactivó solo (RF-35 y RF-87).
        Assert.Equal(1, await ContarProyectosAsync());
        Assert.Equal(clienteActivo, await ClienteEstaActivoAsync());

        // Ya no queda pendiente: el listado deja de ofrecer las respuestas.
        Assert.DoesNotContain("RegistrarRespuesta", await LeerPaginaAsync(navegador, "/Presupuestos"));
    }

    [FactConSqlServer]
    public async Task Aprobar_SinProyectoConClienteInactivo_NoRegistraLaAprobacionNiReactivaAlCliente()
    {
        await PrepararRespuestaComercialAsync();
        await CambiarActivoDelClienteAsync(false);

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        string antes = await FotoDelPresupuestoAsync();

        HttpResponseMessage respuesta = await ConfirmarAprobacionAsync(navegador);

        // Vuelve a la confirmación y explica que primero hay que reactivar al cliente (US-019).
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(
            $"/ConceptosPresupuesto/RegistrarRespuesta/{_presupuestoId}?respuesta=Aprobar",
            respuesta.Headers.Location!.ToString());
        Assert.Contains("reactivado", await LeerPaginaAsync(navegador, respuesta.Headers.Location.ToString()));

        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(0, await ContarProyectosAsync());
        Assert.False(await ClienteEstaActivoAsync());
    }

    [FactConSqlServer]
    public async Task Aprobar_SinProyecto_ConElClienteReactivadoPermiteUnNuevoIntento()
    {
        await PrepararRespuestaComercialAsync();
        await CambiarActivoDelClienteAsync(false);

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        HttpResponseMessage rechazada = await ConfirmarAprobacionAsync(navegador);
        Assert.Contains("RegistrarRespuesta", rechazada.Headers.Location!.ToString());

        await CambiarActivoDelClienteAsync(true);

        HttpResponseMessage permitida = await ConfirmarAprobacionAsync(navegador);

        Assert.Equal(HttpStatusCode.Redirect, permitida.StatusCode);
        Assert.Equal($"/Proyectos/CrearDesdePresupuesto/{_presupuestoId}", permitida.Headers.Location!.ToString());
        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    [FactConSqlServer]
    public async Task Aprobar_SinProyecto_CancelarEnElFormularioConservaElPresupuestoPendiente()
    {
        await PrepararRespuestaComercialAsync();

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        string antes = await FotoDelPresupuestoAsync();

        HttpResponseMessage respuesta = await ConfirmarAprobacionAsync(navegador);
        string formulario = await LeerPaginaAsync(navegador, respuesta.Headers.Location!.ToString());

        // Es el formulario de S4-T25 y la salida es un enlace «Cancelar» que no envía nada.
        Assert.Contains("Crear proyecto", formulario);
        Assert.Contains("href=\"/Presupuestos\">Cancelar</a>", formulario);

        string listado = await LeerPaginaAsync(navegador, "/Presupuestos");

        Assert.Contains("respuesta=Aprobar", listado);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(0, await ContarProyectosAsync());
    }

    [TheoryConSqlServer]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Aprobar_SinLaConfirmacionExplicita_NoGuardaNada(bool conProyecto)
    {
        await PrepararRespuestaComercialAsync();

        if (conProyecto)
        {
            await AsociarProyectoAlPresupuestoAsync();
        }

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        string antes = await FotoDelPresupuestoAsync();

        HttpResponseMessage respuesta = await ConfirmarAprobacionAsync(navegador, confirmada: false);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    public async Task Aprobar_SiElPresupuestoDejoDeEstarPendiente_NoLoModifica(EstadoPresupuesto estadoActual)
    {
        await PrepararRespuestaComercialAsync();
        await AsociarProyectoAlPresupuestoAsync();

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        // Con la confirmación abierta, otro usuario cambia el estado del presupuesto.
        var formulario = await LeerFormularioRespuestaAsync(navegador, RespuestaClientePresupuesto.Aprobar);
        await CambiarEstadoAsync(estadoActual);
        string antes = await FotoDelPresupuestoAsync();

        formulario.Campos["respuestaConfirmada"] = "true";
        HttpResponseMessage respuesta = await navegador.PostAsync(formulario.Ruta, formulario.Campos);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(estadoActual, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    // ----- Ayudas -----

    // Abre la confirmación de Aprobar y envía el formulario como lo haría el navegador.
    private async Task<HttpResponseMessage> ConfirmarAprobacionAsync(
        FabricaConEntraSimulado.Navegador navegador, bool confirmada = true)
    {
        var formulario = await LeerFormularioRespuestaAsync(navegador, RespuestaClientePresupuesto.Aprobar);

        if (confirmada)
        {
            formulario.Campos["respuestaConfirmada"] = "true";
        }
        else
        {
            formulario.Campos.Remove("respuestaConfirmada");
        }

        return await navegador.PostAsync(formulario.Ruta, formulario.Campos);
    }

    private async Task<int> AsociarProyectoAlPresupuestoAsync()
    {
        using EopDbContext contexto = CrearContexto();
        Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
        Usuario responsable = await contexto.Usuarios.FirstAsync();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261215-PROYECTO-0001",
            NumeroCorrelativo = 1,
            Nombre = presupuesto.NombreProyecto,
            ClienteId = presupuesto.ClienteId,
            TipoProyectoId = presupuesto.TipoProyectoId,
            ResponsableId = responsable.Id,
            FechaInicio = new DateOnly(2026, 12, 15),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 15),
            FechaCreacion = DateTime.UtcNow,
            Estado = EstadoProyecto.PendienteDeInicio
        };
        contexto.Proyectos.Add(proyecto);
        await contexto.SaveChangesAsync();

        // ProyectoId todavía no tiene un método que lo asigne (lo va a agregar S4-T27).
        contexto.Entry(presupuesto).Property(p => p.ProyectoId).CurrentValue = proyecto.Id;
        await contexto.SaveChangesAsync();

        return proyecto.Id;
    }

    private async Task CambiarActivoDelClienteAsync(bool activo)
    {
        using EopDbContext contexto = CrearContexto();
        int clienteId = (await contexto.Presupuestos.AsNoTracking().SingleAsync(p => p.Id == _presupuestoId)).ClienteId;

        await contexto.Clientes.Where(c => c.Id == clienteId).ExecuteUpdateAsync(c => c.SetProperty(x => x.Activo, activo));
    }

    private async Task<bool> ClienteEstaActivoAsync()
    {
        using EopDbContext contexto = CrearContexto();
        int clienteId = (await contexto.Presupuestos.AsNoTracking().SingleAsync(p => p.Id == _presupuestoId)).ClienteId;

        return await contexto.Clientes.AsNoTracking().Where(c => c.Id == clienteId).Select(c => c.Activo).SingleAsync();
    }

    private async Task<int> ContarProyectosAsync()
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.Proyectos.CountAsync();
    }
}
