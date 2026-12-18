using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Formulario = EOP.Gestion.Tests.Integracion.FormularioCrearProyectoTests;

namespace EOP.Gestion.Tests.Integracion;

// S4-T25 y S4-T27: formulario del proyecto que nace de un presupuesto (US-027, RF-35 y RF-52).
// Usa la misma aplicación de prueba que el formulario de alta manual. La transacción y los envíos
// simultáneos se prueban con SQL Server en AprobarPresupuestoCreandoProyectoSqlServerTests.
public class FormularioCreacionDerivadaTests(Formulario.FabricaDePrueba fabrica)
    : IClassFixture<Formulario.FabricaDePrueba>
{
    private const string NombreProyecto = "Planta solar del presupuesto";

    private static int _ultimoNumero;

    [Theory]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Formulario_MuestraLosDatosDelPresupuestoYPideSoloResponsableYFechas(string rol)
    {
        int id = CrearPresupuesto();

        string html = await LeerHtmlAsync(await CrearCliente(rol).GetAsync(Ruta(id)));

        foreach (string dato in new[] { NombreProyecto, "Cliente activo", "Obra" })
        {
            Assert.Matches($"<dd>{dato}</dd>", html);
        }

        // Los únicos datos que se envían son estos. Los que empiezan con "__" los agrega ASP.NET Core.
        Assert.Equal(
            ["FechaEstimadaFinalizacion", "FechaInicio", "ResponsableId"],
            Regex.Matches(ObtenerFormulario(html), "<(?:input|select|textarea)[^>]*\\bname=\"([^\"]+)\"")
                .Select(campo => campo.Groups[1].Value)
                .Where(nombre => !nombre.StartsWith("__", StringComparison.Ordinal))
                .Order(StringComparer.Ordinal));
        string responsables = Regex.Match(html, "<select[^>]*id=\"ResponsableId\".*?</select>", RegexOptions.Singleline).Value;
        Assert.Contains("Usuario activo", responsables);
        Assert.DoesNotContain("Usuario inactivo", responsables);
        Assert.Contains("href=\"/Presupuestos\">Cancelar</a>", html);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Operador_NoPuedeAcceder(string verbo)
    {
        var pedido = new HttpRequestMessage(new HttpMethod(verbo), Ruta(CrearPresupuesto()));

        HttpResponseMessage respuesta = await CrearCliente("Operador").SendAsync(pedido);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task PresupuestoInexistente_Devuelve404()
    {
        HttpResponseMessage respuesta = await CrearCliente("Administrador").GetAsync(Ruta(999999));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(EstadoPresupuesto.Borrador)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public async Task PresupuestoQueNoEsperaRespuesta_NoAbreElFormulario(EstadoPresupuesto estado)
    {
        int id = CrearPresupuesto(estado);

        HttpClient cliente = CrearCliente("Supervisor");

        await ComprobarQueVuelveAlPresupuestoAsync(
            cliente, await cliente.GetAsync(Ruta(id)), id, "Enviado / pendiente de respuesta del cliente");
    }

    [Fact]
    public async Task PresupuestoConProyecto_NoPideLosDatosDeOtro()
    {
        int id = CrearPresupuesto();
        AsociarProyecto(id);

        HttpClient cliente = CrearCliente("Supervisor");

        await ComprobarQueVuelveAlPresupuestoAsync(
            cliente, await cliente.GetAsync(Ruta(id)), id, "ya tiene un proyecto asociado");
    }

    [Fact]
    public async Task ClienteInactivo_PideReactivarloYDespuesPermiteContinuar()
    {
        int clienteId = CrearClienteDeEop(activo: false);
        int id = CrearPresupuesto(clienteId: clienteId);
        HttpClient cliente = CrearCliente("Supervisor");

        await ComprobarQueVuelveAlPresupuestoAsync(cliente, await cliente.GetAsync(Ruta(id)), id, "Hay que reactivarlo");

        CambiarCliente(clienteId, activo: true);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(Ruta(id))).StatusCode);
    }

    [Fact]
    public async Task Enviar_Vacio_IndicaLosTresCamposPendientes()
    {
        int id = CrearPresupuesto();

        string html = await EnviarAsync(id, new Dictionary<string, string>());

        foreach (string campo in new[] { "ResponsableId", "FechaInicio", "FechaEstimadaFinalizacion" })
        {
            Assert.Matches(PatronDeError(campo), html);
        }

        ComprobarQueSiguePendiente(id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Enviar_ResponsableInactivoOInexistente_LoRechaza(bool inactivo)
    {
        Dictionary<string, string> datos = DatosCompletos();
        datos["ResponsableId"] = inactivo ? fabrica.UsuarioInactivoId.ToString() : "999999";

        int id = CrearPresupuesto();

        string html = await EnviarAsync(id, datos);

        Assert.Matches(PatronDeError("ResponsableId"), html);
        ComprobarQueSiguePendiente(id);
    }

    [Theory]
    [InlineData("2026-12-09", true)]
    [InlineData("2026-12-10", false)]
    [InlineData("2026-12-11", false)]
    public async Task Enviar_RechazaSoloUnaFinalizacionAnteriorAlInicio(string finalizacion, bool seRechaza)
    {
        Dictionary<string, string> datos = DatosCompletos();
        datos["FechaEstimadaFinalizacion"] = finalizacion;

        int id = CrearPresupuesto();
        HttpClient cliente = CrearCliente("Supervisor");
        await AgregarTokenAsync(cliente, id, datos);

        HttpResponseMessage respuesta = await cliente.PostAsync(Ruta(id), new FormUrlEncodedContent(datos));

        if (seRechaza)
        {
            string html = await LeerHtmlAsync(respuesta);
            Assert.Matches(PatronDeError("FechaEstimadaFinalizacion"), html);
            Assert.Contains($"value=\"{finalizacion}\"", html);
            ComprobarQueSiguePendiente(id);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal(EstadoPresupuesto.Aprobado, ObtenerPresupuesto(id).Estado);
        }
    }

    [Fact]
    public async Task Enviar_Completo_CreaElProyectoConLosDatosDelPresupuestoLoApruebaYAbreLaFicha()
    {
        int id = CrearPresupuesto();
        int proyectosAntes = fabrica.ContarProyectos();
        Dictionary<string, string> datos = DatosCompletos();
        // Aunque alguien los mande a mano, estos datos salen del presupuesto guardado.
        datos["Nombre"] = datos["NombreProyecto"] = datos["Presupuesto.NombreProyecto"] = "Nombre cambiado a mano";
        datos["ClienteId"] = fabrica.ClienteInactivoId.ToString();
        datos["TipoProyectoId"] = "999999";
        datos["Estado"] = "4";
        HttpClient cliente = CrearCliente("Supervisor");
        await AgregarTokenAsync(cliente, id, datos);

        HttpResponseMessage respuesta = await cliente.PostAsync(Ruta(id), new FormUrlEncodedContent(datos));

        Assert.Equal(proyectosAntes + 1, fabrica.ContarProyectos());
        Proyecto proyecto = fabrica.ObtenerUltimoProyecto();
        Assert.Equal(
            (NombreProyecto, fabrica.ClienteActivoId, fabrica.TipoProyectoId, EstadoProyecto.PendienteDeInicio),
            (proyecto.Nombre, proyecto.ClienteId, proyecto.TipoProyectoId, proyecto.Estado));
        Assert.Equal(fabrica.UsuarioActivoId, Assert.Single(proyecto.Participantes).UsuarioId);
        Presupuesto presupuesto = ObtenerPresupuesto(id);
        Assert.Equal((EstadoPresupuesto.Aprobado, (int?)proyecto.Id), (presupuesto.Estado, presupuesto.ProyectoId));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal($"/Proyectos/Detalle/{proyecto.Id}", respuesta.Headers.Location!.OriginalString);
        string ficha = await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location));
        Assert.Contains("El proyecto se creó y el presupuesto quedó Aprobado", ficha);
        Assert.Contains(proyecto.Codigo, ficha);

        // Un segundo envío del mismo formulario no crea otro.
        await ComprobarQueVuelveAlPresupuestoAsync(
            cliente, await cliente.PostAsync(Ruta(id), new FormUrlEncodedContent(datos)), id, "ya tiene un proyecto asociado");
        Assert.Equal(proyectosAntes + 1, fabrica.ContarProyectos());
    }

    // El rol de la sesión puede haber quedado viejo: el servidor usa el que está guardado.
    [Fact]
    public async Task Enviar_SiElUsuarioYaNoTieneElRol_DevuelveAccesoDenegado()
    {
        int id = CrearPresupuesto();
        HttpClient cliente = CrearCliente("Supervisor", rolGuardado: "Operador");
        Dictionary<string, string> datos = DatosCompletos();
        await AgregarTokenAsync(cliente, id, datos);

        HttpResponseMessage respuesta = await cliente.PostAsync(Ruta(id), new FormUrlEncodedContent(datos));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        ComprobarQueSiguePendiente(id);
    }

    [Fact]
    public async Task Enviar_SiFallaElGuardado_LoInformaConservaLoCargadoYNoAprueba()
    {
        using var fabricaConFalla = fabrica.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicios => servicios.AddScoped<IRepositorioProyectos, Formulario.RepositorioQueFalla>()));
        int id = CrearPresupuesto();
        HttpClient cliente = CrearCliente("Supervisor", aplicacion: fabricaConFalla);
        Dictionary<string, string> datos = DatosCompletos();
        await AgregarTokenAsync(cliente, id, datos);

        string html = await LeerHtmlAsync(await cliente.PostAsync(Ruta(id), new FormUrlEncodedContent(datos)));

        Assert.Contains("No se pudo completar la operación por un error inesperado", html);
        Assert.DoesNotContain("detalle interno de la base", html);
        Assert.Contains($"<dd>{NombreProyecto}</dd>", html);
        Assert.Contains("value=\"2027-01-20\"", html);
        ComprobarQueSiguePendiente(id);
    }

    [Theory]
    [InlineData("cliente", "Hay que reactivarlo")]
    [InlineData("estado", "Enviado / pendiente de respuesta del cliente")]
    [InlineData("proyecto", "ya tiene un proyecto asociado")]
    public async Task Enviar_SiLaSituacionCambioMientrasSeCompletaba_LoRechaza(string cambio, string mensaje)
    {
        int clienteId = CrearClienteDeEop(activo: true);
        int id = CrearPresupuesto(clienteId: clienteId);
        HttpClient cliente = CrearCliente("Supervisor");
        Dictionary<string, string> datos = DatosCompletos();
        await AgregarTokenAsync(cliente, id, datos);

        if (cambio == "cliente")
        {
            CambiarCliente(clienteId, activo: false);
        }
        else if (cambio == "estado")
        {
            using var alcance = fabrica.Services.CreateScope();
            EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
            contexto.Presupuestos.Where(p => p.Id == id)
                .ExecuteUpdate(cambios => cambios.SetProperty(p => p.Estado, EstadoPresupuesto.Cancelado));
        }
        else
        {
            AsociarProyecto(id);
        }

        int proyectosAntes = fabrica.ContarProyectos();

        await ComprobarQueVuelveAlPresupuestoAsync(
            cliente, await cliente.PostAsync(Ruta(id), new FormUrlEncodedContent(datos)), id, mensaje);
        Assert.Equal(proyectosAntes, fabrica.ContarProyectos());
    }

    [Fact]
    public async Task Enviar_SinTokenAntifalsificacion_SeRechaza()
    {
        HttpResponseMessage respuesta = await CrearCliente("Supervisor")
            .PostAsync(Ruta(CrearPresupuesto()), new FormUrlEncodedContent(DatosCompletos()));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // S5-T01 (US-028, RF-54): la ficha muestra el medio del envío del presupuesto asociado.
    [Theory]
    [InlineData(MedioEnvioPresupuesto.CorreoElectronico, "Correo electrónico")]
    [InlineData(MedioEnvioPresupuesto.WhatsApp, "WhatsApp")]
    public async Task Ficha_ConElPresupuestoEnviado_MuestraElMedioDeComunicacion(
        MedioEnvioPresupuesto medio, string nombreEsperado)
    {
        int presupuestoId = CrearPresupuesto();
        RegistrarMedioDeEnvio(presupuestoId, medio);
        int proyectoId = AsociarProyecto(presupuestoId);

        string ficha = await LeerHtmlAsync(await CrearCliente("Operador").GetAsync($"/Proyectos/Detalle/{proyectoId}"));

        Assert.Matches($"<dt>Medio de comunicación</dt>\\s*<dd><i [^>]*></i>{nombreEsperado}</dd>", ficha);
    }

    // Que otro proyecto tenga un envío registrado no alcanza: cada ficha mira solo su presupuesto.
    [Fact]
    public async Task Ficha_SinEnvioRegistrado_NoMuestraElMedioDeComunicacion()
    {
        int enviadoId = CrearPresupuesto();
        RegistrarMedioDeEnvio(enviadoId, MedioEnvioPresupuesto.WhatsApp);
        AsociarProyecto(enviadoId);
        int proyectoId = AsociarProyecto(CrearPresupuesto());

        string ficha = await LeerHtmlAsync(await CrearCliente("Operador").GetAsync($"/Proyectos/Detalle/{proyectoId}"));

        Assert.DoesNotContain("Medio de comunicación", ficha);
    }

    // S5-T03: la sección Presupuesto lleva al presupuesto de este proyecto y no al de otro.
    [Fact]
    public async Task Ficha_SeccionPresupuesto_EnlazaElPresupuestoDelProyecto()
    {
        int otroId = CrearPresupuesto();
        AsociarProyecto(otroId);
        int presupuestoId = CrearPresupuesto();
        int proyectoId = AsociarProyecto(presupuestoId);

        string ficha = await LeerHtmlAsync(await CrearCliente("Operador")
            .GetAsync($"/Proyectos/Detalle/{proyectoId}?seccion=Presupuesto"));

        Assert.Contains($"href=\"/ConceptosPresupuesto/Index/{presupuestoId}\"", ficha);
        Assert.DoesNotContain($"href=\"/ConceptosPresupuesto/Index/{otroId}\"", ficha);
    }

    private static string Ruta(int presupuestoId) => $"/Proyectos/CrearDesdePresupuesto/{presupuestoId}";

    private static string PatronDeError(string campo) =>
        $"<span[^>]*field-validation-error[^>]*data-valmsg-for=\"{campo}\"";

    private static string ObtenerFormulario(string html) =>
        Regex.Match(html, "<form[^>]*id=\"formulario-crear-proyecto\".*?</form>", RegexOptions.Singleline).Value;

    private static async Task<string> LeerHtmlAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private Dictionary<string, string> DatosCompletos() => new()
    {
        ["ResponsableId"] = fabrica.UsuarioActivoId.ToString(),
        ["FechaInicio"] = "2026-12-10",
        ["FechaEstimadaFinalizacion"] = "2027-01-20"
    };

    private async Task<string> EnviarAsync(int presupuestoId, Dictionary<string, string> datos)
    {
        HttpClient cliente = CrearCliente("Supervisor");
        await AgregarTokenAsync(cliente, presupuestoId, datos);

        return await LeerHtmlAsync(await cliente.PostAsync(Ruta(presupuestoId), new FormUrlEncodedContent(datos)));
    }

    private static async Task AgregarTokenAsync(HttpClient cliente, int presupuestoId, Dictionary<string, string> datos)
    {
        string formulario = await LeerHtmlAsync(await cliente.GetAsync(Ruta(presupuestoId)));

        datos["__RequestVerificationToken"] = Regex.Match(
            formulario,
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    }

    // El mensaje viaja en TempData (una cookie), así que hay que leerlo con el mismo cliente.
    private static async Task ComprobarQueVuelveAlPresupuestoAsync(
        HttpClient cliente, HttpResponseMessage respuesta, int presupuestoId, string mensaje)
    {
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal($"/ConceptosPresupuesto/Index/{presupuestoId}", respuesta.Headers.Location!.OriginalString);
        Assert.Contains(mensaje, await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location)));
    }

    private void ComprobarQueSiguePendiente(int presupuestoId)
    {
        Presupuesto presupuesto = ObtenerPresupuesto(presupuestoId);

        Assert.Equal(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, presupuesto.Estado);
        Assert.Null(presupuesto.ProyectoId);
    }

    private HttpClient CrearCliente(
        string rol, string? rolGuardado = null, WebApplicationFactory<Program>? aplicacion = null)
    {
        HttpClient cliente = (aplicacion ?? fabrica).CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        cliente.DefaultRequestHeaders.Add(Formulario.EsquemaDePrueba.EncabezadoRol, rol);
        cliente.DefaultRequestHeaders.Add(Formulario.EsquemaDePrueba.EncabezadoIdentidad, CrearUsuarioDeEop(rolGuardado ?? rol));

        return cliente;
    }

    private string CrearUsuarioDeEop(string rol)
    {
        string objectId = Guid.NewGuid().ToString();
        using var alcance = fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        contexto.Usuarios.Add(new Usuario
        {
            NombreCompleto = $"{rol} que entra",
            CorreoCorporativo = $"{objectId}@eop.com.uy",
            EntraObjectId = objectId,
            Rol = Enum.Parse<RolUsuario>(rol),
            Activo = true
        });
        contexto.SaveChanges();

        return objectId;
    }

    private int CrearPresupuesto(
        EstadoPresupuesto estado = EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, int? clienteId = null)
    {
        using var alcance = fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
        int numero = Interlocked.Increment(ref _ultimoNumero);

        var presupuesto = new Presupuesto
        {
            Codigo = $"PRES-20261201-PLANTA-{numero:D4}",
            NumeroCorrelativo = numero,
            NombreProyecto = NombreProyecto,
            ClienteId = clienteId ?? fabrica.ClienteActivoId,
            TipoProyectoId = fabrica.TipoProyectoId,
            ResponsableId = fabrica.UsuarioActivoId,
            PlazoVigenciaDias = 30,
            Estado = estado,
            FechaCreacion = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)
        };
        contexto.Presupuestos.Add(presupuesto);
        contexto.SaveChanges();

        return presupuesto.Id;
    }

    private Presupuesto ObtenerPresupuesto(int id)
    {
        using var alcance = fabrica.Services.CreateScope();

        return alcance.ServiceProvider.GetRequiredService<EopDbContext>().Presupuestos.AsNoTracking().Single(p => p.Id == id);
    }

    // Carga los datos del envío directo, sin recorrer la revisión interna ni subir un PDF.
    private void RegistrarMedioDeEnvio(int presupuestoId, MedioEnvioPresupuesto medio)
    {
        using var alcance = fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
        Presupuesto presupuesto = contexto.Presupuestos.Single(p => p.Id == presupuestoId);
        contexto.Entry(presupuesto).Property(p => p.MedioEnvio).CurrentValue = medio;
        contexto.Entry(presupuesto).Property(p => p.FechaEnvio).CurrentValue = new DateOnly(2026, 12, 2);
        contexto.Entry(presupuesto).Property(p => p.FechaVencimiento).CurrentValue = new DateOnly(2027, 1, 1);
        contexto.SaveChanges();
    }

    private int AsociarProyecto(int presupuestoId)
    {
        using var alcance = fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
        // Lejos de los números que asigna RepositorioProyectosSinSecuencia, para no chocar con ellos.
        int numero = 5000 + Interlocked.Increment(ref _ultimoNumero);

        var proyecto = new Proyecto
        {
            Codigo = $"PRO-20261201-PLANTA-{numero:D4}",
            NumeroCorrelativo = numero,
            Nombre = NombreProyecto,
            ClienteId = fabrica.ClienteActivoId,
            TipoProyectoId = fabrica.TipoProyectoId,
            ResponsableId = fabrica.UsuarioActivoId
        };
        contexto.Proyectos.Add(proyecto);
        contexto.SaveChanges();

        // AprobarConProyectoNuevo también aprobaría el presupuesto, y acá lo necesitamos pendiente.
        Presupuesto presupuesto = contexto.Presupuestos.Single(p => p.Id == presupuestoId);
        contexto.Entry(presupuesto).Property(p => p.ProyectoId).CurrentValue = proyecto.Id;
        contexto.SaveChanges();

        return proyecto.Id;
    }

    // Cada prueba que cambia un cliente usa uno propio, para no afectar a las demás.
    private int CrearClienteDeEop(bool activo)
    {
        int numero = Interlocked.Increment(ref _ultimoNumero);
        using var alcance = fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var cliente = new Cliente
        {
            Nombre = $"Cliente {numero}",
            Rut = $"{numero:D12}",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456",
            Activo = activo
        };
        contexto.Clientes.Add(cliente);
        contexto.SaveChanges();

        return cliente.Id;
    }

    private void CambiarCliente(int clienteId, bool activo)
    {
        using var alcance = fabrica.Services.CreateScope();
        alcance.ServiceProvider.GetRequiredService<EopDbContext>().Clientes
            .Where(c => c.Id == clienteId)
            .ExecuteUpdate(cambios => cambios.SetProperty(c => c.Activo, activo));
    }
}
