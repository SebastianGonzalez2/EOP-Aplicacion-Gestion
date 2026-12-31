using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S4-T09: cambio manual de estado desde la ficha (US-030, RF-51 y RF-73), pedido por HTTP a la app entera.
public sealed class CambiarEstadoProyectoTests : IDisposable
{
    private const string Responsable = "operador-responsable";
    private const string Participante = "operador-participante";
    private const string Ajeno = "operador-ajeno";
    private const string Supervisor = "supervisor";
    private const string Administrador = "administrador";
    private const string Inactivo = "administrador-inactivo";
    private const string BotonCambiar = "data-bs-target=\"#modal-cambiar-estado\"";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly int _proyectoId;

    public CambiarEstadoProyectoTests()
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        Usuario responsable = CrearUsuario(Responsable, RolUsuario.Operador);
        Usuario participante = CrearUsuario(Participante, RolUsuario.Operador);

        contexto.Usuarios.AddRange(
            responsable,
            participante,
            CrearUsuario(Ajeno, RolUsuario.Operador),
            CrearUsuario(Supervisor, RolUsuario.Supervisor),
            CrearUsuario(Administrador, RolUsuario.Administrador),
            CrearUsuario(Inactivo, RolUsuario.Administrador, activo: false));
        contexto.SaveChanges();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261207-PRUEBA-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra de prueba",
            ClienteId = _fabrica.ClienteActivoId,
            TipoProyectoId = _fabrica.TipoProyectoId,
            ResponsableId = responsable.Id,
            FechaInicio = new DateOnly(2026, 12, 10),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 7, 15, 0, 0)
        };
        proyecto.IncorporarParticipante(responsable.Id);
        proyecto.IncorporarParticipante(participante.Id);

        contexto.Proyectos.Add(proyecto);
        contexto.SaveChanges();

        _proyectoId = proyecto.Id;
    }

    public void Dispose() => _fabrica.Dispose();

    private string RutaFicha => $"/Proyectos/Detalle/{_proyectoId}";

    private string RutaCambiar => $"/Proyectos/CambiarEstado/{_proyectoId}";

    [Theory]
    [InlineData(Responsable, "Operador")]
    [InlineData(Supervisor, "Supervisor")]
    [InlineData(Administrador, "Administrador")]
    public async Task UsuarioAutorizado_CambiaElEstadoYLaFichaLoReflejaEnseguida(string identidad, string rol)
    {
        using HttpClient cliente = CrearCliente(identidad, rol);

        HttpResponseMessage respuesta = await CambiarAsync(cliente, "2");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(RutaFicha, respuesta.Headers.Location!.OriginalString);
        Assert.Equal(EstadoProyecto.EnEjecucion, LeerProyecto().Estado);

        string ficha = await LeerAsync(cliente, RutaFicha);

        Assert.Contains("El estado del proyecto cambió a En ejecución.", ficha);
        Assert.Matches("<span class=\"estado estado-exito[^\"]*\">En ejecución</span>", ficha);
    }

    [Fact]
    public async Task CualquierEstado_PuedePasarACualquierOtro()
    {
        using HttpClient cliente = CrearCliente(Responsable, "Operador");

        foreach (EstadoProyecto origen in Enum.GetValues<EstadoProyecto>())
        {
            foreach (EstadoProyecto destino in Enum.GetValues<EstadoProyecto>().Where(estado => estado != origen))
            {
                PonerEstado(origen);

                await CambiarAsync(cliente, ((int)destino).ToString());

                Assert.Equal(destino, LeerProyecto().Estado);
            }
        }
    }

    [Fact]
    public async Task ElCambio_SoloModificaElEstado()
    {
        Proyecto antes = LeerProyecto();

        await CambiarAsync(CrearCliente(Administrador, "Administrador"), "5");

        Proyecto despues = LeerProyecto();

        Assert.Equal(EstadoProyecto.Cancelado, despues.Estado);
        Assert.Equal(
            (antes.Codigo, antes.Nombre, antes.ClienteId, antes.TipoProyectoId, antes.ResponsableId,
                antes.FechaInicio, antes.FechaEstimadaFinalizacion, antes.FechaCreacion),
            (despues.Codigo, despues.Nombre, despues.ClienteId, despues.TipoProyectoId, despues.ResponsableId,
                despues.FechaInicio, despues.FechaEstimadaFinalizacion, despues.FechaCreacion));
        Assert.Equal(
            antes.Participantes.Select(p => p.UsuarioId).Order(),
            despues.Participantes.Select(p => p.UsuarioId).Order());
    }

    // El rol del encabezado simula el claim; el que vale es el guardado en la base.
    [Theory]
    [InlineData(Participante, "Operador")]
    [InlineData(Ajeno, "Operador")]
    [InlineData(Ajeno, "Administrador")]
    [InlineData(Inactivo, "Administrador")]
    [InlineData("identidad-sin-usuario", "Administrador")]
    [InlineData(Administrador, "Invitado")]
    public async Task UsuarioSinAutorizacion_RecibeAccesoDenegadoYNoCambiaNada(string identidad, string rol)
    {
        // El token se pide con la misma identidad, así el rechazo no es por antifalsificación.
        HttpResponseMessage respuesta = await CambiarAsync(
            CrearCliente(identidad, rol), "2", rutaDelToken: "/Cuenta/AccesoDenegado");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, LeerProyecto().Estado);
    }

    [Theory]
    [InlineData(Responsable, "Operador", true)]
    [InlineData(Supervisor, "Supervisor", true)]
    [InlineData(Administrador, "Administrador", true)]
    [InlineData(Participante, "Operador", false)]
    [InlineData(Ajeno, "Operador", false)]
    public async Task Ficha_OfreceCambiarElEstadoSoloAQuienPuede(string identidad, string rol, bool puede)
    {
        string ficha = await LeerAsync(CrearCliente(identidad, rol), RutaFicha);

        Assert.Equal(puede, ficha.Contains(BotonCambiar));
        Assert.Equal(puede, ficha.Contains("id=\"formulario-cambiar-estado\""));
        Assert.Contains("Pendiente de inicio", ficha);
    }

    [Fact]
    public async Task Dialogo_OfreceLosOtrosCuatroEstadosYPideElegirUno()
    {
        PonerEstado(EstadoProyecto.EnPausa);

        string ficha = await LeerAsync(CrearCliente(Supervisor, "Supervisor"), RutaFicha);

        string desplegable = Regex.Match(ficha, "<select id=\"nuevo-estado\".*?</select>", RegexOptions.Singleline).Value;
        IEnumerable<string> opciones = Regex.Matches(desplegable, "<option value=\"([^\"]*)\">")
            .Select(opcion => opcion.Groups[1].Value);

        Assert.Equal(["", "1", "2", "4", "5"], opciones);
        Assert.Contains("required", desplegable);
        Assert.Matches($"<form[^>]*method=\"post\"[^>]*action=\"{RutaCambiar}\"", ficha);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("6")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("EnEjecucion")]
    [InlineData("1,2")]
    [InlineData("02")]
    [InlineData("99999999999999999999")]
    public async Task ValorInvalido_SeRechazaSinCambiarElEstado(string? valor)
    {
        using HttpClient cliente = CrearCliente(Administrador, "Administrador");

        await CambiarAsync(cliente, valor);

        Assert.Equal(EstadoProyecto.PendienteDeInicio, LeerProyecto().Estado);
        Assert.Contains("elegí uno de los estados disponibles", await LeerAsync(cliente, RutaFicha));
    }

    [Fact]
    public async Task ElMismoEstado_AvisaQueNoHuboCambios()
    {
        using HttpClient cliente = CrearCliente(Supervisor, "Supervisor");

        await CambiarAsync(cliente, "1");

        Assert.Contains(
            "El proyecto ya estaba en Pendiente de inicio. No se realizaron cambios.",
            await LeerAsync(cliente, RutaFicha));
    }

    [Theory]
    [InlineData("999999")]
    [InlineData("0")]
    [InlineData("abc")]
    public async Task ProyectoInexistente_Devuelve404(string id)
    {
        HttpResponseMessage respuesta = await CambiarAsync(
            CrearCliente(Administrador, "Administrador"), "2", $"/Proyectos/CambiarEstado/{id}");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, LeerProyecto().Estado);
    }

    [Fact]
    public async Task SinTokenAntifalsificacion_SeRechaza()
    {
        HttpResponseMessage respuesta = await CrearCliente(Administrador, "Administrador")
            .PostAsync(RutaCambiar, new FormUrlEncodedContent(new Dictionary<string, string> { ["nuevoEstado"] = "2" }));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, LeerProyecto().Estado);
    }

    // Consultar la ficha o entrar por la URL no cambia nada: solo vale el POST confirmado.
    [Fact]
    public async Task PorGet_NoSeCambiaElEstado()
    {
        using HttpClient cliente = CrearCliente(Administrador, "Administrador");

        await cliente.GetAsync(RutaFicha);
        HttpResponseMessage respuesta = await cliente.GetAsync(RutaCambiar + "?nuevoEstado=2");

        Assert.False(respuesta.IsSuccessStatusCode);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, LeerProyecto().Estado);
    }

    [Fact]
    public async Task SiFallaElGuardado_LoInformaSinDetallesInternos()
    {
        using var fabricaConFalla = _fabrica.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicios => servicios.AddScoped<IRepositorioProyectos, RepositorioQueNoGuarda>()));
        using HttpClient cliente = CrearCliente(Administrador, "Administrador", fabricaConFalla);

        HttpResponseMessage respuesta = await CambiarAsync(cliente, "2", rutaDelToken: "/Cuenta/AccesoDenegado");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, LeerProyecto().Estado);

        string ficha = await LeerAsync(cliente, RutaFicha);

        Assert.Contains("No se pudo cambiar el estado por un error inesperado.", ficha);
        Assert.DoesNotContain("detalle interno de la base", ficha);
    }

    private static Usuario CrearUsuario(string identidad, RolUsuario rol, bool activo = true) => new()
    {
        NombreCompleto = identidad,
        CorreoCorporativo = identidad + "@eop.com.uy",
        EntraObjectId = identidad,
        Rol = rol,
        Activo = activo
    };

    private HttpClient CrearCliente(string identidad, string rol, WebApplicationFactory<Program>? fabrica = null)
    {
        HttpClient cliente = (fabrica ?? _fabrica).CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad, identidad);

        return cliente;
    }

    // El token sale de una pantalla cualquiera: la barra superior trae el formulario de cierre de sesión.
    private async Task<HttpResponseMessage> CambiarAsync(
        HttpClient cliente, string? nuevoEstado, string? ruta = null, string? rutaDelToken = null)
    {
        string pagina = await (await cliente.GetAsync(rutaDelToken ?? RutaFicha)).Content.ReadAsStringAsync();
        string token = Regex.Match(pagina, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")
            .Groups[1].Value;
        Assert.NotEmpty(token);

        var datos = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };

        if (nuevoEstado != null)
        {
            datos["nuevoEstado"] = nuevoEstado;
        }

        return await cliente.PostAsync(ruta ?? RutaCambiar, new FormUrlEncodedContent(datos));
    }

    private static async Task<string> LeerAsync(HttpClient cliente, string ruta)
    {
        HttpResponseMessage respuesta = await cliente.GetAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private Proyecto LeerProyecto()
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();

        return alcance.ServiceProvider.GetRequiredService<EopDbContext>()
            .Proyectos.AsNoTracking().Include(p => p.Participantes).Single(p => p.Id == _proyectoId);
    }

    private void PonerEstado(EstadoProyecto estado)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();

        alcance.ServiceProvider.GetRequiredService<EopDbContext>()
            .Proyectos.Where(p => p.Id == _proyectoId)
            .ExecuteUpdate(cambios => cambios.SetProperty(p => p.Estado, estado));
    }

    // Lee bien (para que la ficha y los permisos funcionen) y falla al guardar.
    private sealed class RepositorioQueNoGuarda(EopDbContext contexto) : IRepositorioProyectos
    {
        public Task AgregarConCodigoAsignadoAsync(Proyecto proyecto, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Proyecto?> ObtenerPorIdAsync(int proyectoId, CancellationToken cancellationToken = default) =>
            contexto.Proyectos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == proyectoId, cancellationToken);

        public Task<Proyecto?> ObtenerConParticipantesAsync(int proyectoId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> ActualizarDatosGeneralesAsync(
            int proyectoId,
            int responsableIdComprobado,
            string nombre,
            int tipoProyectoId,
            DateOnly fechaInicio,
            DateOnly fechaEstimadaFinalizacion,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> ActualizarEstadoAsync(
            int proyectoId, int responsableIdComprobado, EstadoProyecto nuevoEstado, CancellationToken cancellationToken = default) =>
            throw new DbUpdateException("detalle interno de la base");
    }
}
