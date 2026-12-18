using System.Net;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T34 (US-019, US-027, RF-35 y RF-52):
// Verificamos el recorrido completo de aprobación
// y creación derivada desde la aplicación web.
public partial class ConfirmarDatosSqlServerTests
{
    [TheoryConSqlServer]
    [InlineData(RolUsuario.Supervisor)]
    [InlineData(RolUsuario.Administrador)]
    public async Task CreacionDerivada_FormularioCompleto_CreaProyectoYAprueba(
        RolUsuario rol)
    {
        await PrepararRespuestaComercialAsync();

        Presupuesto antes =
            await LeerPresupuestoAsync(_presupuestoId);

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            rol);

        var formulario =
            await PrepararFormularioCreacionDerivadaAsync(navegador);

        // Abrir el formulario todavía no debe crear
        // el proyecto ni aprobar el presupuesto.
        Assert.Equal(0, await ContarProyectosAsync());

        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            (await LeerPresupuestoAsync(_presupuestoId)).Estado);

        // Intentamos enviar datos que no deberían
        // poder modificarse desde este formulario.
        formulario.Campos["Nombre"] = "Nombre manipulado";
        formulario.Campos["ClienteId"] = "999999";
        formulario.Campos["TipoProyectoId"] = "999999";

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
            EstadoPresupuesto.Aprobado,
            despues.Estado);

        Assert.NotNull(despues.ProyectoId);

        using EopDbContext contexto = CrearContexto();

        Proyecto proyecto = Assert.Single(
            await contexto.Proyectos
                .AsNoTracking()
                .Include(p => p.Participantes)
                .ToListAsync());

        // Los datos deben salir del presupuesto,
        // no de los valores manipulados del formulario.
        Assert.Equal(antes.NombreProyecto, proyecto.Nombre);
        Assert.Equal(antes.ClienteId, proyecto.ClienteId);
        Assert.Equal(antes.TipoProyectoId, proyecto.TipoProyectoId);

        Assert.Equal<int?>(
            proyecto.Id,
            despues.ProyectoId);

        Assert.Equal(
            EstadoProyecto.PendienteDeInicio,
            proyecto.Estado);

        Assert.Equal(
            int.Parse(formulario.Campos["ResponsableId"]),
            proyecto.ResponsableId);

        Assert.Equal(
            proyecto.ResponsableId,
            Assert.Single(proyecto.Participantes).UsuarioId);

        Assert.Equal(
            new DateOnly(2027, 1, 11),
            proyecto.FechaInicio);

        Assert.Equal(
            new DateOnly(2027, 3, 11),
            proyecto.FechaEstimadaFinalizacion);

        Assert.StartsWith("PRO-", proyecto.Codigo);

        Assert.Equal(
            antes.TotalUYUConfirmado,
            despues.TotalUYUConfirmado);

        Assert.Equal(
            antes.TotalUSDConfirmado,
            despues.TotalUSDConfirmado);

        Assert.Equal(
            antes.ReferenciaPdfComercial,
            despues.ReferenciaPdfComercial);

        string destino =
            respuesta.Headers.Location!.ToString();

        Assert.Equal(
            $"/Proyectos/Detalle/{proyecto.Id}",
            destino);

        string ficha = await LeerPaginaAsync(
            navegador,
            destino);

        Assert.Contains(proyecto.Nombre, ficha);
        Assert.Contains(proyecto.Codigo, ficha);

        // S5-T01 (RF-54): el medio del envío registrado sale del presupuesto.
        Assert.Contains("Medio de comunicación", ficha);
        Assert.Contains("bi-whatsapp", ficha);
    }

    [FactConSqlServer]
    public async Task CreacionDerivada_RepetirFormulario_NoDuplicaProyecto()
    {
        await PrepararRespuestaComercialAsync();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            RolUsuario.Supervisor);

        var formulario =
            await PrepararFormularioCreacionDerivadaAsync(navegador);

        HttpResponseMessage primeraRespuesta =
            await navegador.PostAsync(
                formulario.Ruta,
                formulario.Campos);

        Assert.Equal(
            HttpStatusCode.Redirect,
            primeraRespuesta.StatusCode);

        Presupuesto aprobado =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(
            EstadoPresupuesto.Aprobado,
            aprobado.Estado);

        Assert.NotNull(aprobado.ProyectoId);

        Assert.Equal(1, await ContarProyectosAsync());

        string antesDeRepetir =
            await FotoDelPresupuestoAsync();

        // Simulamos que se vuelve a enviar
        // el formulario que ya fue procesado.
        HttpResponseMessage segundaRespuesta =
            await navegador.PostAsync(
                formulario.Ruta,
                formulario.Campos);

        Assert.Equal(
            HttpStatusCode.Redirect,
            segundaRespuesta.StatusCode);

        Assert.Equal(1, await ContarProyectosAsync());

        Assert.Equal(
            antesDeRepetir,
            await FotoDelPresupuestoAsync());

        using EopDbContext contexto = CrearContexto();

        Assert.Equal(
            1,
            await contexto.ParticipantesProyecto.CountAsync());
    }

    [FactConSqlServer]
    public async Task CreacionDerivada_ClienteInactivadoConFormularioAbierto_NoGuardaNada()
    {
        await PrepararRespuestaComercialAsync();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            RolUsuario.Supervisor);

        var formulario =
            await PrepararFormularioCreacionDerivadaAsync(navegador);

        // El cliente estaba activo al abrir el formulario,
        // pero otro usuario lo inactiva antes de confirmar.
        await CambiarActivoDelClienteAsync(false);

        string antes = await FotoDelPresupuestoAsync();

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

        Assert.Equal(0, await ContarProyectosAsync());

        Assert.False(await ClienteEstaActivoAsync());

        using EopDbContext contexto = CrearContexto();

        Assert.Equal(
            0,
            await contexto.ParticipantesProyecto.CountAsync());
    }

    [FactConSqlServer]
    public async Task CreacionDerivada_ErrorAlAprobar_RevierteProyectoYPermiteReintentar()
    {
        await PrepararRespuestaComercialAsync();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica,
            RolUsuario.Administrador);

        var formulario =
            await PrepararFormularioCreacionDerivadaAsync(navegador);

        string antes = await FotoDelPresupuestoAsync();

        // Provocamos un error al actualizar el presupuesto.
        // El proyecto y su participante deben revertirse.
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.ExecuteSqlRawAsync(
                """
                CREATE TRIGGER TR_FallaAprobacionS4T34
                ON Presupuestos
                AFTER UPDATE
                AS
                THROW 50001, 'Error de prueba S4-T34', 1;
                """);
        }

        HttpResponseMessage respuesta =
            await navegador.PostAsync(
                formulario.Ruta,
                formulario.Campos);

        Assert.Equal(
            HttpStatusCode.OK,
            respuesta.StatusCode);

        string html = WebUtility.HtmlDecode(
            await respuesta.Content.ReadAsStringAsync());

        Assert.Contains(
            "No se pudo completar la operación",
            html);

        Assert.Equal(
            antes,
            await FotoDelPresupuestoAsync());

        Assert.Equal(0, await ContarProyectosAsync());

        using (EopDbContext contexto = CrearContexto())
        {
            Assert.Equal(
                0,
                await contexto.ParticipantesProyecto.CountAsync());

            // Quitamos el error simulado para comprobar
            // que la operación se puede reintentar.
            await contexto.Database.ExecuteSqlRawAsync(
                "DROP TRIGGER TR_FallaAprobacionS4T34;");
        }

        HttpResponseMessage reintento =
            await navegador.PostAsync(
                formulario.Ruta,
                formulario.Campos);

        Assert.Equal(
            HttpStatusCode.Redirect,
            reintento.StatusCode);

        Presupuesto aprobado =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(
            EstadoPresupuesto.Aprobado,
            aprobado.Estado);

        Assert.NotNull(aprobado.ProyectoId);

        Assert.Equal(1, await ContarProyectosAsync());

        using EopDbContext contextoFinal = CrearContexto();

        Assert.Equal(
            1,
            await contextoFinal.ParticipantesProyecto.CountAsync());
    }

    // Reutilizamos la aprobación y los métodos auxiliares
    // de las pruebas existentes del Sprint 4.
    private async Task<(
        string Ruta,
        Dictionary<string, string> Campos)>
        PrepararFormularioCreacionDerivadaAsync(
            FabricaConEntraSimulado.Navegador navegador)
    {
        HttpResponseMessage respuesta =
            await ConfirmarAprobacionAsync(navegador);

        Assert.Equal(
            HttpStatusCode.Redirect,
            respuesta.StatusCode);

        string ruta =
            respuesta.Headers.Location!.ToString();

        Assert.Equal(
            $"/Proyectos/CrearDesdePresupuesto/{_presupuestoId}",
            ruta);

        Dictionary<string, string> campos =
            await LeerFormularioAsync(
                navegador,
                ruta,
                "formulario-crear-proyecto");

        Presupuesto presupuesto =
            await LeerPresupuestoAsync(_presupuestoId);

        campos["ResponsableId"] =
            presupuesto.ResponsableId.ToString();

        campos["FechaInicio"] = "2027-01-11";

        campos["FechaEstimadaFinalizacion"] = "2027-03-11";

        Assert.True(
            campos.ContainsKey("__RequestVerificationToken"));

        return (ruta, campos);
    }
}