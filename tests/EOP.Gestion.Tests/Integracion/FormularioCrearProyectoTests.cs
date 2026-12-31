using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EOP.Gestion.Tests.Integracion;

// S4-T04 y S4-T05: alta manual de proyectos y ficha básica (US-026, RF-48 y RF-49), pedidas por
// HTTP a la app entera.
public class FormularioCrearProyectoTests : IClassFixture<FormularioCrearProyectoTests.FabricaDePrueba>
{
    private const string Ruta = "/Proyectos/Crear";
    private const string RutaActualizar = "/Proyectos/ActualizarClientes";
    private const string RutaBuscar = "/Proyectos/BuscarClientes";

    private readonly FabricaDePrueba _fabrica;

    public FormularioCrearProyectoTests(FabricaDePrueba fabrica)
    {
        _fabrica = fabrica;
    }

    [Theory]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Formulario_OfreceSoloClientesYResponsablesActivos(string rol)
    {
        string html = await LeerHtmlAsync(await CrearCliente(rol).GetAsync(Ruta));

        Assert.Contains("Cliente activo", ObtenerSelect(html, "ClienteId"));
        Assert.DoesNotContain("Cliente inactivo", ObtenerSelect(html, "ClienteId"));
        Assert.Contains("Usuario activo", ObtenerSelect(html, "ResponsableId"));
        Assert.DoesNotContain("Usuario inactivo", ObtenerSelect(html, "ResponsableId"));
        Assert.Contains(">Obra<", ObtenerSelect(html, "TipoProyectoId"));
        Assert.Matches("<input[^>]*type=\"date\"[^>]*id=\"FechaInicio\"", html);
        Assert.Matches("<input[^>]*type=\"date\"[^>]*id=\"FechaEstimadaFinalizacion\"", html);
    }

    // El código, el estado y el medio de comunicación no los elige el usuario (RF-48).
    [Fact]
    public async Task Formulario_NoPideCodigoEstadoNiMedioDeComunicacion()
    {
        string html = await LeerHtmlAsync(await CrearCliente("Administrador").GetAsync(Ruta));

        Assert.DoesNotMatch("name=\"(Codigo|Estado|Medio[^\"]*)\"", html);
    }

    [Theory]
    [InlineData("GET", Ruta)]
    [InlineData("POST", Ruta)]
    [InlineData("POST", RutaActualizar)]
    [InlineData("GET", RutaBuscar)]
    public async Task Operador_NoPuedeUsarElFormulario(string verbo, string ruta)
    {
        var pedido = new HttpRequestMessage(new HttpMethod(verbo), ruta);

        HttpResponseMessage respuesta = await CrearCliente("Operador").SendAsync(pedido);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Enviar_Vacio_IndicaTodosLosCamposPendientes()
    {
        string html = await EnviarAsync(Ruta, new Dictionary<string, string>());

        foreach (string campo in new[]
                 {
                     "Nombre", "ClienteId", "TipoProyectoId", "ResponsableId", "FechaInicio", "FechaEstimadaFinalizacion"
                 })
        {
            Assert.Matches(PatronDeError(campo), html);
        }
    }

    [Fact]
    public async Task Enviar_NombreDemasiadoLargo_MuestraElError()
    {
        Dictionary<string, string> datos = DatosCompletos();
        datos["Nombre"] = new string('a', 201);

        string html = await EnviarAsync(Ruta, datos);

        Assert.Matches(PatronDeError("Nombre"), html);
    }

    [Theory]
    [InlineData("ClienteId")]
    [InlineData("ResponsableId")]
    [InlineData("TipoProyectoId")]
    public async Task Enviar_IdInexistente_LoRechazaEnElServidor(string campo)
    {
        Dictionary<string, string> datos = DatosCompletos();
        datos[campo] = "9999";
        int proyectosAntes = _fabrica.ContarProyectos();

        string html = await EnviarAsync(Ruta, datos);

        Assert.Matches(PatronDeError(campo), html);
        Assert.Equal(proyectosAntes, _fabrica.ContarProyectos());
    }

    [Fact]
    public async Task Enviar_ClienteOResponsableInactivo_LoRechazaEnElServidor()
    {
        Dictionary<string, string> datos = DatosCompletos();
        datos["ClienteId"] = _fabrica.ClienteInactivoId.ToString();
        datos["ResponsableId"] = _fabrica.UsuarioInactivoId.ToString();

        string html = await EnviarAsync(Ruta, datos);

        Assert.Matches(PatronDeError("ClienteId"), html);
        Assert.Matches(PatronDeError("ResponsableId"), html);
    }

    [Theory]
    [InlineData("2026-12-09", true)]
    [InlineData("2025-12-31", true)]
    [InlineData("2026-12-10", false)]
    [InlineData("2026-12-11", false)]
    public async Task Enviar_RechazaSoloUnaFinalizacionAnteriorAlInicio(string finalizacion, bool seRechaza)
    {
        Dictionary<string, string> datos = DatosCompletos();
        datos["FechaEstimadaFinalizacion"] = finalizacion;
        int proyectosAntes = _fabrica.ContarProyectos();

        HttpResponseMessage respuesta = await PublicarAsync(CrearCliente("Supervisor"), Ruta, datos);

        if (seRechaza)
        {
            Assert.Matches(PatronDeError("FechaEstimadaFinalizacion"), await LeerHtmlAsync(respuesta));
            Assert.Equal(proyectosAntes, _fabrica.ContarProyectos());
        }
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal(proyectosAntes + 1, _fabrica.ContarProyectos());
        }
    }

    // El campo de fecha del navegador no deja escribir esto, pero un pedido armado a mano sí.
    [Theory]
    [InlineData("FechaInicio", "2027-02-29")]
    [InlineData("FechaInicio", "no es una fecha")]
    [InlineData("FechaEstimadaFinalizacion", "2027-13-01")]
    [InlineData("FechaEstimadaFinalizacion", "2027-04-31")]
    public async Task Enviar_FechaInexistente_LaRechazaEnElServidor(string campo, string valor)
    {
        Dictionary<string, string> datos = DatosCompletos();
        datos[campo] = valor;
        int proyectosAntes = _fabrica.ContarProyectos();

        string html = await EnviarAsync(Ruta, datos);

        Assert.Matches(PatronDeError(campo), html);
        Assert.Equal(proyectosAntes, _fabrica.ContarProyectos());
    }

    [Theory]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Enviar_Completo_GuardaYRedirigeALaFichaConElResponsableComoParticipante(string rol)
    {
        HttpClient cliente = CrearCliente(rol);
        Dictionary<string, string> datos = DatosCompletos();
        // Aunque alguien los mande a mano, el estado y el código los pone el sistema.
        datos["Estado"] = "4";
        datos["Codigo"] = "CODIGO-A-MANO";
        int proyectosAntes = _fabrica.ContarProyectos();

        HttpResponseMessage respuesta = await PublicarAsync(cliente, Ruta, datos);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(proyectosAntes + 1, _fabrica.ContarProyectos());
        Proyecto guardado = _fabrica.ObtenerUltimoProyecto();
        Assert.Equal($"/Proyectos/Detalle/{guardado.Id}", respuesta.Headers.Location!.OriginalString);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, guardado.Estado);
        Assert.Equal(_fabrica.UsuarioActivoId, Assert.Single(guardado.Participantes).UsuarioId);

        string ficha = WebUtility.HtmlDecode(await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location)));

        Assert.StartsWith("PRO-", guardado.Codigo);
        Assert.Contains($"El proyecto se creó correctamente. Código: {guardado.Codigo}", ficha);
        foreach (string dato in new[]
                 {
                     "Auditoría energética", "Pendiente de inicio", "Cliente activo", ">Obra<", "10/12/2026", "20/01/2027"
                 })
        {
            Assert.Contains(dato, ficha);
        }

        string seccion = WebUtility.HtmlDecode(await LeerHtmlAsync(
            await cliente.GetAsync($"/Proyectos/Detalle/{guardado.Id}?seccion=Participantes")));
        string participantes = Regex.Match(seccion, "<ul[^>]*data-participantes.*?</ul>", RegexOptions.Singleline).Value;
        Assert.Single(Regex.Matches(participantes, "<li"));
        Assert.Contains("Usuario activo", participantes);
        // Sin un presupuesto enviado no hay medio de comunicación, y no se inventa uno.
        Assert.DoesNotContain("Medio de comunicación", ficha);
    }

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Ficha_LaConsultanLosTresRoles(string rol)
    {
        await PublicarAsync(CrearCliente("Supervisor"), Ruta, DatosCompletos());
        int id = _fabrica.ObtenerUltimoProyecto().Id;

        string ficha = await LeerHtmlAsync(await CrearCliente(rol).GetAsync($"/Proyectos/Detalle/{id}"));

        Assert.Contains(_fabrica.ObtenerUltimoProyecto().NumeroCorrelativo.ToString("D4"), ficha);
    }

    [Fact]
    public async Task Ficha_DeUnProyectoInexistente_Devuelve404()
    {
        HttpResponseMessage respuesta = await CrearCliente("Administrador").GetAsync("/Proyectos/Detalle/999999");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task Operador_ConUnEnvioCompletoNoCreaElProyecto()
    {
        int proyectosAntes = _fabrica.ContarProyectos();

        HttpResponseMessage respuesta = await CrearCliente("Operador")
            .PostAsync(Ruta, new FormUrlEncodedContent(DatosCompletos()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(proyectosAntes, _fabrica.ContarProyectos());
    }

    [Fact]
    public async Task Enviar_SiFallaElGuardado_LoInformaYConservaLoCargado()
    {
        using var fabricaConFalla = _fabrica.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicios => servicios.AddScoped<IRepositorioProyectos, RepositorioQueFalla>()));
        HttpClient cliente = CrearCliente("Supervisor", fabricaConFalla);
        int proyectosAntes = _fabrica.ContarProyectos();

        string html = WebUtility.HtmlDecode(await LeerHtmlAsync(await PublicarAsync(cliente, Ruta, DatosCompletos())));

        Assert.Contains("No se pudo crear el proyecto por un error inesperado.", html);
        Assert.DoesNotContain("detalle interno de la base", html);
        Assert.Contains("value=\"Auditoría energética\"", html);
        Assert.Contains("value=\"2027-01-20\"", html);
        Assert.Equal(proyectosAntes, _fabrica.ContarProyectos());
    }

    [Fact]
    public async Task ActualizarClientes_MuestraElClienteNuevoSinPerderLoCargadoNiMostrarErrores()
    {
        _fabrica.AgregarCliente("Cliente recién creado", "215521750033", "+59899345678", activo: true);

        var datos = new Dictionary<string, string> { ["Nombre"] = "Obra a medio cargar", ["FechaInicio"] = "2026-12-10" };

        string html = WebUtility.HtmlDecode(await EnviarAsync(RutaActualizar, datos));

        Assert.Contains("Cliente recién creado", ObtenerSelect(html, "ClienteId"));
        Assert.Contains("value=\"Obra a medio cargar\"", html);
        Assert.Contains("value=\"2026-12-10\"", html);
        Assert.DoesNotContain("field-validation-error", html);
    }

    // RF-49: el texto del buscador es solo una ayuda, no es un dato del proyecto.
    [Fact]
    public async Task Formulario_TieneUnBuscadorDeClientesQueNoSeEnvia()
    {
        string html = await LeerHtmlAsync(await CrearCliente("Supervisor").GetAsync(Ruta));

        string buscador = Regex.Match(html, "<input[^>]*id=\"busqueda-cliente\"[^>]*>", RegexOptions.Singleline).Value;

        Assert.Contains("type=\"search\"", buscador);
        Assert.DoesNotContain("name=", buscador);
        Assert.Contains("data-url-busqueda=\"/Proyectos/BuscarClientes\"", html);
        Assert.Contains("/js/buscador-clientes.js", html);
    }

    [Theory]
    [InlineData("Supervisor", "Cliente act")]
    [InlineData("Administrador", "  750017  ")]
    public async Task BuscarClientes_EncuentraPorNombreORut(string rol, string texto)
    {
        string html = await BuscarAsync(rol, texto);

        Assert.Contains("Cliente activo", html);
        Assert.Contains($"data-elegir-cliente=\"{_fabrica.ClienteActivoId}\"", html);
    }

    // US-026: un cliente inactivo no se puede elegir, ni siquiera buscándolo por su nombre.
    [Theory]
    [InlineData("Cliente inactivo")]
    [InlineData("")]
    public async Task BuscarClientes_NoDevuelveClientesInactivos(string texto)
    {
        string html = await BuscarAsync("Supervisor", texto);

        Assert.DoesNotContain($"data-elegir-cliente=\"{_fabrica.ClienteInactivoId}\"", html);
    }

    // RF-49: buscar un nombre que no existe no crea nada; solo ofrece la opción de crearlo.
    [Fact]
    public async Task BuscarClientes_SinCoincidencias_OfreceCrearloSinRegistrarNada()
    {
        int clientesAntes = _fabrica.ContarClientes();

        string html = await BuscarAsync("Supervisor", "Nombre que no existe");

        Assert.Contains("No hay clientes activos que coincidan con la búsqueda.", html);
        Assert.Contains("href=\"/Clientes/Registrar\"", html);
        Assert.DoesNotContain("data-elegir-cliente", html);
        Assert.Equal(clientesAntes, _fabrica.ContarClientes());
    }

    // RF-49: un cliente recién registrado tiene que estar disponible enseguida.
    [Fact]
    public async Task BuscarClientes_EncuentraUnClienteRecienRegistrado()
    {
        int clienteId = _fabrica.AgregarCliente("Frigorífico del Este", "215521750041", "+59899456789", activo: true);

        string html = await BuscarAsync("Supervisor", "del Este");

        Assert.Contains($"data-elegir-cliente=\"{clienteId}\"", html);
        Assert.Contains("1 cliente activo encontrado", html);
        Assert.DoesNotContain($"data-elegir-cliente=\"{_fabrica.ClienteActivoId}\"", html);
    }

    private async Task<string> BuscarAsync(string rol, string texto)
    {
        string ruta = $"{RutaBuscar}?busqueda={Uri.EscapeDataString(texto)}";

        return WebUtility.HtmlDecode(await LeerHtmlAsync(await CrearCliente(rol).GetAsync(ruta)));
    }

    private Dictionary<string, string> DatosCompletos() => new()
    {
        ["Nombre"] = "Auditoría energética",
        ["ClienteId"] = _fabrica.ClienteActivoId.ToString(),
        ["TipoProyectoId"] = _fabrica.TipoProyectoId.ToString(),
        ["ResponsableId"] = _fabrica.UsuarioActivoId.ToString(),
        ["FechaInicio"] = "2026-12-10",
        ["FechaEstimadaFinalizacion"] = "2027-01-20"
    };

    private static string PatronDeError(string campo) =>
        $"<span[^>]*field-validation-error[^>]*data-valmsg-for=\"{campo}\"";

    private static string ObtenerSelect(string html, string campo)
    {
        Match selector = Regex.Match(html, $"<select[^>]*id=\"{campo}\".*?</select>", RegexOptions.Singleline);
        Assert.True(selector.Success, $"No se encontró el select {campo}.");

        return WebUtility.HtmlDecode(selector.Value);
    }

    private async Task<string> EnviarAsync(string ruta, Dictionary<string, string> datos) =>
        await LeerHtmlAsync(await PublicarAsync(CrearCliente("Supervisor"), ruta, datos));

    private static async Task<HttpResponseMessage> PublicarAsync(
        HttpClient cliente, string ruta, Dictionary<string, string> datos)
    {
        string formulario = await LeerHtmlAsync(await cliente.GetAsync(Ruta));

        datos["__RequestVerificationToken"] = Regex.Match(
            formulario,
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

        return await cliente.PostAsync(ruta, new FormUrlEncodedContent(datos));
    }

    private static async Task<string> LeerHtmlAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return await respuesta.Content.ReadAsStringAsync();
    }

    private HttpClient CrearCliente(string rol, WebApplicationFactory<Program>? fabrica = null)
    {
        HttpClient cliente = (fabrica ?? _fabrica).CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        cliente.DefaultRequestHeaders.Add(EsquemaDePrueba.EncabezadoRol, rol);

        return cliente;
    }

    public sealed class FabricaDePrueba : WebApplicationFactory<Program>
    {
        // La base en memoria existe mientras la conexión siga abierta.
        private readonly SqliteConnection _conexion = new("Data Source=:memory:");

        public FabricaDePrueba()
        {
            _conexion.Open();

            using EopDbContext contexto = CrearContexto();
            contexto.Database.EnsureCreated();

            var usuarioActivo = CrearUsuario("Usuario activo", "activo@eop.com.uy", activo: true);
            var usuarioInactivo = CrearUsuario("Usuario inactivo", "inactivo@eop.com.uy", activo: false);
            contexto.Usuarios.AddRange(usuarioActivo, usuarioInactivo);
            contexto.SaveChanges();

            UsuarioActivoId = usuarioActivo.Id;
            UsuarioInactivoId = usuarioInactivo.Id;
            TipoProyectoId = contexto.TiposProyecto.Single(tipo => tipo.Nombre == "Obra").Id;
            ClienteActivoId = AgregarCliente("Cliente activo", "215521750017", "+59899123456", activo: true);
            ClienteInactivoId = AgregarCliente("Cliente inactivo", "215521750025", "+59899234567", activo: false);
        }

        internal AzureBlobSimulado Azure { get; } = new();

        internal RegistroDeLogsDePrueba Logs { get; } = new();

        // Se puede cambiar antes del primer uso, para probar otro almacenamiento o uno mal configurado.
        internal Func<IServicioAlmacenamiento>? CrearAlmacenamiento { get; set; }

        public int ClienteActivoId { get; }
        public int ClienteInactivoId { get; }
        public int UsuarioActivoId { get; }
        public int UsuarioInactivoId { get; }
        public int TipoProyectoId { get; }

        public int AgregarCliente(string nombre, string rut, string whatsApp, bool activo)
        {
            using EopDbContext contexto = CrearContexto();

            var cliente = new Cliente
            {
                Nombre = nombre,
                Rut = rut,
                CorreoContacto = "cliente@ejemplo.com",
                NumeroWhatsApp = whatsApp,
                Activo = activo
            };

            contexto.Clientes.Add(cliente);
            contexto.SaveChanges();

            return cliente.Id;
        }

        public int ContarProyectos()
        {
            using EopDbContext contexto = CrearContexto();

            return contexto.Proyectos.Count();
        }

        public Proyecto ObtenerUltimoProyecto()
        {
            using EopDbContext contexto = CrearContexto();

            return contexto.Proyectos.Include(p => p.Participantes).OrderByDescending(p => p.Id).First();
        }

        public int ContarClientes()
        {
            using EopDbContext contexto = CrearContexto();

            return contexto.Clientes.Count();
        }

        private EopDbContext CrearContexto() =>
            new(new DbContextOptionsBuilder<EopDbContext>().UseSqlite(_conexion).Options);

        private static Usuario CrearUsuario(string nombre, string correo, bool activo) => new()
        {
            NombreCompleto = nombre,
            CorreoCorporativo = correo,
            Rol = RolUsuario.Operador,
            Activo = activo
        };

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Program.cs exige una cadena de conexión al arrancar; abajo reemplazamos SQL Server por SQLite.
            builder.UseSetting(
                "ConnectionStrings:EopDb",
                "Server=(localdb)\\pruebas;Database=NoSeUsa;Trusted_Connection=True");

            builder.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<DbContextOptions<EopDbContext>>();
                servicios.RemoveAll<IDbContextOptionsConfiguration<EopDbContext>>();
                servicios.AddDbContext<EopDbContext>(opciones => opciones.UseSqlite(_conexion));
                servicios.AddScoped<IRepositorioProyectos, RepositorioProyectosSinSecuencia>();
                servicios.AddSingleton<ILoggerProvider>(Logs);
                servicios.AddSingleton<IServicioAlmacenamiento>(_ => CrearAlmacenamiento?.Invoke() ?? Azure.CrearServicio());

                servicios.AddAuthentication()
                    .AddScheme<AuthenticationSchemeOptions, EsquemaDePrueba>(EsquemaDePrueba.Nombre, null);

                servicios.PostConfigure<AuthenticationOptions>(opciones =>
                {
                    opciones.DefaultScheme = EsquemaDePrueba.Nombre;
                    opciones.DefaultAuthenticateScheme = EsquemaDePrueba.Nombre;
                    opciones.DefaultChallengeScheme = EsquemaDePrueba.Nombre;
                    opciones.DefaultForbidScheme = EsquemaDePrueba.Nombre;
                });
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (disposing)
            {
                _conexion.Dispose();
            }
        }
    }

    internal sealed class RepositorioQueFalla : IRepositorioProyectos
    {
        public Task AgregarConCodigoAsignadoAsync(Proyecto proyecto, CancellationToken cancellationToken = default) =>
            throw new DbUpdateException("detalle interno de la base");

        public Task<Proyecto?> ObtenerPorIdAsync(int proyectoId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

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
            throw new NotSupportedException();
    }

    // Login de mentira: autentica cada pedido con el rol que indica un encabezado.
    internal sealed class EsquemaDePrueba(
        IOptionsMonitor<AuthenticationSchemeOptions> opciones,
        ILoggerFactory logger,
        UrlEncoder codificador)
        : AuthenticationHandler<AuthenticationSchemeOptions>(opciones, logger, codificador)
    {
        public const string Nombre = "Prueba";
        public const string EncabezadoRol = "X-Rol-Prueba";
        public const string EncabezadoIdentidad = "X-Identidad-Prueba";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new List<Claim>
            {
                new("name", "Usuario de Prueba"),
                new(ClaimTypes.Role, Request.Headers[EncabezadoRol].ToString())
            };

            // Object ID de Entra, para las pruebas que necesitan saber qué usuario de EOP es.
            if (Request.Headers.TryGetValue(EncabezadoIdentidad, out var identidadExterna))
            {
                claims.Add(new Claim("oid", identidadExterna.ToString()));
            }

            var identidad = new ClaimsIdentity(claims, Nombre);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identidad), Nombre);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
