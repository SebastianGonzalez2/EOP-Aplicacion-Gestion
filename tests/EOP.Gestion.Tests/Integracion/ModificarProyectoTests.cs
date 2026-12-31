using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

public sealed class ModificarProyectoTests : IDisposable
{
    private const string Responsable = "operador-responsable";
    private const string Participante = "operador-participante";
    private const string Ajeno = "operador-ajeno";
    private const string Supervisor = "supervisor";
    private const string Administrador = "administrador";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();

    private readonly int _proyectoId;
    private readonly int _otroTipoId;

    public ModificarProyectoTests()
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();

        EopDbContext contexto =
            alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        Usuario responsable = CrearUsuario(Responsable, RolUsuario.Operador);
        Usuario participante = CrearUsuario(Participante, RolUsuario.Operador);

        contexto.Usuarios.AddRange(
            responsable,
            participante,
            CrearUsuario(Ajeno, RolUsuario.Operador),
            CrearUsuario(Supervisor, RolUsuario.Supervisor),
            CrearUsuario(Administrador, RolUsuario.Administrador));

        contexto.SaveChanges();

        _otroTipoId = contexto.TiposProyecto
            .Where(tipo => tipo.Id != _fabrica.TipoProyectoId)
            .Select(tipo => tipo.Id)
            .First();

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

    private string RutaModificar => $"/Proyectos/Modificar/{_proyectoId}";

    private string RutaFicha => $"/Proyectos/Detalle/{_proyectoId}";

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData(Responsable, "Operador")]
    [InlineData(Supervisor, "Supervisor")]
    [InlineData(Administrador, "Administrador")]
    public async Task UsuarioAutorizado_PuedeConsultarFormularioYModificarProyecto(
        string identidad,
        string rol)
    {
        using HttpClient cliente = CrearCliente(identidad, rol);

        HttpResponseMessage formulario = await cliente.GetAsync(RutaModificar);

        Assert.Equal(HttpStatusCode.OK, formulario.StatusCode);

        HttpResponseMessage respuesta = await EnviarAsync(cliente, DatosValidos());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(RutaFicha, respuesta.Headers.Location!.OriginalString);

        Proyecto proyecto = LeerProyecto();

        Assert.Equal("Proyecto modificado", proyecto.Nombre);
        Assert.Equal(_otroTipoId, proyecto.TipoProyectoId);
        Assert.Equal(new DateOnly(2027, 1, 10), proyecto.FechaInicio);
        Assert.Equal(new DateOnly(2027, 1, 20), proyecto.FechaEstimadaFinalizacion);

        Assert.Equal(1, _fabrica.ContarProyectos());
    }

    [Fact]
    public async Task Formulario_MuestraDatosActualesSinPermitirEditarCliente()
    {
        using HttpClient cliente = CrearCliente(Administrador, "Administrador");

        string html = WebUtility.HtmlDecode(
            await cliente.GetStringAsync(RutaModificar));

        Assert.Contains("Obra de prueba", html);
        Assert.Contains("Cliente activo", html);
        Assert.Contains("PRO-20261207-PRUEBA-0001", html);

        Assert.DoesNotContain("name=\"ClienteId\"", html);
        Assert.DoesNotContain("name=\"ResponsableId\"", html);
        Assert.DoesNotContain("name=\"Codigo\"", html);
    }

    [Theory]
    [InlineData(Responsable, "Operador", true)]
    [InlineData(Supervisor, "Supervisor", true)]
    [InlineData(Administrador, "Administrador", true)]
    [InlineData(Participante, "Operador", false)]
    [InlineData(Ajeno, "Operador", false)]
    public async Task Ficha_MuestraBotonSoloAUsuariosAutorizados(
        string identidad,
        string rol,
        bool puedeModificar)
    {
        using HttpClient cliente = CrearCliente(identidad, rol);

        string html = await cliente.GetStringAsync(RutaFicha);

        Assert.Equal(
            puedeModificar,
            html.Contains($"href=\"{RutaModificar}\""));
    }

    [Theory]
    [InlineData(Participante, "Operador")]
    [InlineData(Ajeno, "Operador")]
    [InlineData(Ajeno, "Administrador")]
    public async Task UsuarioSinPermiso_NoPuedeAccederNiGuardar(
        string identidad,
        string rol)
    {
        using HttpClient cliente = CrearCliente(identidad, rol);

        Proyecto antes = LeerProyecto();

        HttpResponseMessage formulario = await cliente.GetAsync(RutaModificar);

        Assert.Equal(HttpStatusCode.Forbidden, formulario.StatusCode);

        HttpResponseMessage respuesta = await EnviarAsync(
            cliente,
            DatosValidos(),
            "/Cuenta/AccesoDenegado");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);

        ComprobarDatosSinCambios(antes, LeerProyecto());
    }

    [Fact]
    public async Task CamposNoEditables_PermanecenIntactosAunqueSeEnvienEnElPost()
    {
        using HttpClient cliente = CrearCliente(Administrador, "Administrador");

        Proyecto antes = LeerProyecto();

        Dictionary<string, string> datos = DatosValidos();

        // Simulamos un pedido manipulado desde el navegador.
        datos["Id"] = "999999";
        datos["ClienteId"] = _fabrica.ClienteInactivoId.ToString();
        datos["ResponsableId"] = _fabrica.UsuarioActivoId.ToString();
        datos["Codigo"] = "CODIGO-MODIFICADO";
        datos["Estado"] = "5";

        HttpResponseMessage respuesta = await EnviarAsync(cliente, datos);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        Proyecto despues = LeerProyecto();

        Assert.Equal("Proyecto modificado", despues.Nombre);
        Assert.Equal(antes.Id, despues.Id);
        Assert.Equal(antes.ClienteId, despues.ClienteId);
        Assert.Equal(antes.ResponsableId, despues.ResponsableId);
        Assert.Equal(antes.Codigo, despues.Codigo);
        Assert.Equal(antes.NumeroCorrelativo, despues.NumeroCorrelativo);
        Assert.Equal(antes.Estado, despues.Estado);
        Assert.Equal(antes.FechaCreacion, despues.FechaCreacion);

        Assert.Equal(
            antes.Participantes.Select(p => p.UsuarioId).Order(),
            despues.Participantes.Select(p => p.UsuarioId).Order());
    }

    [Theory]
    [InlineData("Nombre", "", "El nombre del proyecto es obligatorio.")]
    [InlineData("TipoProyectoId", "999999", "El tipo de proyecto seleccionado no existe.")]
    [InlineData("FechaInicio", "", "Ingresá la fecha de inicio.")]
    [InlineData("FechaEstimadaFinalizacion", "", "Ingresá la fecha estimada de finalización.")]
    [InlineData("FechaEstimadaFinalizacion", "2027-01-09",
        "La fecha estimada de finalización no puede ser anterior a la fecha de inicio.")]
    public async Task DatosInvalidos_NoModificanElProyecto(
        string campo,
        string valor,
        string mensajeEsperado)
    {
        using HttpClient cliente = CrearCliente(Administrador, "Administrador");

        Proyecto antes = LeerProyecto();

        Dictionary<string, string> datos = DatosValidos();
        datos[campo] = valor;

        HttpResponseMessage respuesta = await EnviarAsync(cliente, datos);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        string html = WebUtility.HtmlDecode(
            await respuesta.Content.ReadAsStringAsync());

        Assert.Contains(mensajeEsperado, html);

        ComprobarDatosSinCambios(antes, LeerProyecto());
    }

    [Fact]
    public async Task FechasIguales_PermitenGuardar()
    {
        using HttpClient cliente = CrearCliente(Administrador, "Administrador");

        Dictionary<string, string> datos = DatosValidos();

        datos["FechaEstimadaFinalizacion"] = datos["FechaInicio"];

        HttpResponseMessage respuesta = await EnviarAsync(cliente, datos);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        Proyecto proyecto = LeerProyecto();

        Assert.Equal(
            proyecto.FechaInicio,
            proyecto.FechaEstimadaFinalizacion);
    }

    [Fact]
    public async Task SolicitudSinTokenAntifalsificacion_SeRechaza()
    {
        using HttpClient cliente = CrearCliente(Administrador, "Administrador");

        Proyecto antes = LeerProyecto();

        HttpResponseMessage respuesta = await cliente.PostAsync(
            RutaModificar,
            new FormUrlEncodedContent(DatosValidos()));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);

        ComprobarDatosSinCambios(antes, LeerProyecto());
    }

    [Fact]
    public async Task Repositorio_SiElResponsableNoCoincide_NoActualizaElProyecto()
    {
        Proyecto antes = LeerProyecto();

        using IServiceScope alcance = _fabrica.Services.CreateScope();

        IRepositorioProyectos repositorio =
            alcance.ServiceProvider.GetRequiredService<IRepositorioProyectos>();

        bool resultado = await repositorio.ActualizarDatosGeneralesAsync(
            _proyectoId,
            _fabrica.UsuarioActivoId,
            "Proyecto modificado",
            _otroTipoId,
            new DateOnly(2027, 1, 10),
            new DateOnly(2027, 1, 20));

        Assert.False(resultado);

        ComprobarDatosSinCambios(antes, LeerProyecto());
    }

    private Dictionary<string, string> DatosValidos() => new()
    {
        ["Nombre"] = "Proyecto modificado",
        ["TipoProyectoId"] = _otroTipoId.ToString(),
        ["FechaInicio"] = "2027-01-10",
        ["FechaEstimadaFinalizacion"] = "2027-01-20"
    };

    private static Usuario CrearUsuario(string identidad, RolUsuario rol) => new()
    {
        NombreCompleto = identidad,
        CorreoCorporativo = identidad + "@eop.com.uy",
        EntraObjectId = identidad,
        Rol = rol,
        Activo = true
    };

    private HttpClient CrearCliente(string identidad, string rol)
    {
        HttpClient cliente = _fabrica.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost")
            });

        cliente.DefaultRequestHeaders.Add(
            FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol,
            rol);

        cliente.DefaultRequestHeaders.Add(
            FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad,
            identidad);

        return cliente;
    }

    private async Task<HttpResponseMessage> EnviarAsync(
        HttpClient cliente,
        Dictionary<string, string> datos,
        string? rutaDelToken = null)
    {
        string pagina = await (
            await cliente.GetAsync(rutaDelToken ?? RutaModificar))
            .Content.ReadAsStringAsync();

        string token = Regex.Match(
            pagina,
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")
            .Groups[1].Value;

        Assert.NotEmpty(token);

        datos["__RequestVerificationToken"] = token;

        return await cliente.PostAsync(
            RutaModificar,
            new FormUrlEncodedContent(datos));
    }

    private Proyecto LeerProyecto()
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();

        return alcance.ServiceProvider.GetRequiredService<EopDbContext>()
            .Proyectos
            .AsNoTracking()
            .Include(p => p.Participantes)
            .Single(p => p.Id == _proyectoId);
    }

    private static void ComprobarDatosSinCambios(
        Proyecto antes,
        Proyecto despues)
    {
        Assert.Equal(
            (
                antes.Id,
                antes.Nombre,
                antes.Codigo,
                antes.ClienteId,
                antes.TipoProyectoId,
                antes.ResponsableId,
                antes.Estado,
                antes.FechaInicio,
                antes.FechaEstimadaFinalizacion,
                antes.FechaCreacion
            ),
            (
                despues.Id,
                despues.Nombre,
                despues.Codigo,
                despues.ClienteId,
                despues.TipoProyectoId,
                despues.ResponsableId,
                despues.Estado,
                despues.FechaInicio,
                despues.FechaEstimadaFinalizacion,
                despues.FechaCreacion
            ));
    }
}