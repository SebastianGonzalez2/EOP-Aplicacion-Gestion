using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S4-T30: correcciones de navegación de Presupuestos, pedidas por HTTP a la app entera.
// B: el alta correcta abre la elaboración del presupuesto nuevo.
// C: ruta y Cancelar del formulario de alta apuntan al listado de presupuestos.
// D: el menú lateral marca Presupuestos también en las pantallas de ConceptosPresupuesto.
public sealed class NavegacionPresupuestosTests : IDisposable
{
    private const string IdentidadAdministrador = "entra-administrador-navegacion";
    private const string EnlaceActivo = "<a class=\"nav-enlace activo\" aria-current=\"page\" href=\"([^\"]*)\"";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly WebApplicationFactory<Program> _fabricaConAltaDePresupuestos;

    public NavegacionPresupuestosTests()
    {
        // SQLite no tiene la secuencia del correlativo: para el alta usamos un repositorio de prueba.
        _fabricaConAltaDePresupuestos = _fabrica.WithWebHostBuilder(constructor =>
            constructor.ConfigureTestServices(servicios =>
                servicios.AddScoped<IRepositorioPresupuestos, RepositorioPresupuestosSinSecuencia>()));
    }

    public void Dispose()
    {
        _fabricaConAltaDePresupuestos.Dispose();
        _fabrica.Dispose();
    }

    // B

    [Fact]
    public async Task AltaCorrecta_RedirigeALaElaboracionDelPresupuestoCreadoYMuestraElMensaje()
    {
        AgregarAdministrador();
        HttpClient cliente = CrearCliente(_fabricaConAltaDePresupuestos, "Administrador");

        HttpResponseMessage respuesta = await PublicarAltaAsync(cliente, nombreProyecto: "Instalación solar");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        int presupuestoId = ObtenerUnicoPresupuesto().Id;
        Assert.Equal($"/ConceptosPresupuesto/Index/{presupuestoId}", respuesta.Headers.Location!.OriginalString);

        // La pantalla de destino muestra el mensaje con el código generado.
        string html = await LeerHtmlAsync(await cliente.GetAsync(respuesta.Headers.Location));

        Presupuesto creado = ObtenerUnicoPresupuesto();
        Assert.Equal(EstadoPresupuesto.Borrador, creado.Estado);
        Assert.Contains("El presupuesto se creó correctamente. Código: " + creado.Codigo, html);
        Assert.Contains(creado.Codigo, html);
    }

    [Fact]
    public async Task AltaConErrores_MantieneElFormularioConSusMensajesYNoCreaNada()
    {
        AgregarAdministrador();
        HttpClient cliente = CrearCliente(_fabricaConAltaDePresupuestos, "Administrador");

        HttpResponseMessage respuesta = await PublicarAltaAsync(cliente, nombreProyecto: "");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Crear presupuesto", await respuesta.Content.ReadAsStringAsync());
        Assert.Empty(ObtenerPresupuestos());
    }

    // C

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Formulario_LaRutaEsPresupuestosCrearPresupuestoYCancelarVuelveAlListado(string rol)
    {
        string html = await LeerHtmlAsync(await CrearCliente(_fabrica, rol).GetAsync("/Presupuestos/Crear"));

        string ruta = Regex.Match(html, "<nav aria-label=\"Ruta de navegación\">.*?</nav>", RegexOptions.Singleline).Value;
        string[] elementosDeLaRuta = Regex.Matches(ruta, "<li class=\"breadcrumb-item[^\"]*\"[^>]*>(.*?)</li>", RegexOptions.Singleline)
            .Select(elemento => Regex.Replace(elemento.Groups[1].Value, "\\s+", " ").Trim())
            .ToArray();

        Assert.Equal(2, elementosDeLaRuta.Length);
        Assert.Matches("^<a href=\"/Presupuestos\">Presupuestos</a>$", elementosDeLaRuta[0]);
        Assert.Equal("Crear presupuesto", elementosDeLaRuta[1]);
        Assert.DoesNotContain("Inicio", ruta);

        Assert.Matches("<a[^>]*href=\"/Presupuestos\"[^>]*>\\s*Cancelar\\s*</a>", html);
    }

    [Fact]
    public async Task Cancelar_VuelveAlListadoSinRegistrarNingunPresupuesto()
    {
        HttpClient cliente = CrearCliente(_fabrica, "Administrador");

        string formulario = await LeerHtmlAsync(await cliente.GetAsync("/Presupuestos/Crear"));
        string destino = Regex.Match(formulario, "<a[^>]*href=\"([^\"]*)\"[^>]*>\\s*Cancelar\\s*</a>").Groups[1].Value;

        // Cancelar es un enlace GET al listado: no envía el formulario.
        Assert.Equal("/Presupuestos", destino);

        string listado = await LeerHtmlAsync(await cliente.GetAsync(destino));

        Assert.Contains("<h1>Presupuestos</h1>", listado);
        Assert.Empty(ObtenerPresupuestos());
    }

    // D

    [Fact]
    public async Task Menu_ElListadoYElFormularioMarcanPresupuestosComoActivo()
    {
        HttpClient cliente = CrearCliente(_fabrica, "Administrador");

        foreach (string ruta in new[] { "/Presupuestos", "/Presupuestos/Crear" })
        {
            string html = await LeerHtmlAsync(await cliente.GetAsync(ruta));

            Assert.Equal(["/Presupuestos"], EnlacesActivos(html));
        }
    }

    [Fact]
    public async Task Menu_LasPantallasDeConceptosPresupuestoMarcanPresupuestosComoActivo()
    {
        int presupuestoId = AgregarPresupuestoConfirmadoConMaterial();
        HttpClient cliente = CrearCliente(_fabrica, "Administrador");

        string[] rutas =
        [
            $"/ConceptosPresupuesto/Index/{presupuestoId}",
            $"/ConceptosPresupuesto/Resumen/{presupuestoId}",
            $"/ConceptosPresupuesto/Documentos/{presupuestoId}",
            $"/ConceptosPresupuesto/SeleccionarMaterial/{presupuestoId}?conceptoId={ObtenerConceptoMaterialId()}"
        ];

        foreach (string ruta in rutas)
        {
            string html = await LeerHtmlAsync(await cliente.GetAsync(ruta));

            Assert.Equal(["/Presupuestos"], EnlacesActivos(html));
        }
    }

    [Fact]
    public async Task Menu_OtrasSeccionesSiguenMarcandoSoloSuPropioEnlace()
    {
        HttpClient cliente = CrearCliente(_fabrica, "Administrador");

        foreach (string seccion in new[] { "Clientes", "Proyectos", "Materiales", "Proveedores" })
        {
            string html = await LeerHtmlAsync(await cliente.GetAsync("/" + seccion));

            Assert.Equal(["/" + seccion], EnlacesActivos(html));
        }
    }

    // Datos y utilidades

    private static List<string> EnlacesActivos(string html) =>
        Regex.Matches(html, EnlaceActivo).Select(enlace => enlace.Groups[1].Value).ToList();

    private static async Task<string> LeerHtmlAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task<HttpResponseMessage> PublicarAltaAsync(HttpClient cliente, string nombreProyecto)
    {
        string formulario = await LeerHtmlAsync(await cliente.GetAsync("/Presupuestos/Crear"));

        string token = Regex.Match(
            formulario,
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

        var datos = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["ClienteId"] = _fabrica.ClienteActivoId.ToString(),
            ["NombreProyecto"] = nombreProyecto,
            ["TipoProyectoId"] = _fabrica.TipoProyectoId.ToString(),
            ["PlazoVigenciaDias"] = "30"
        };

        return await cliente.PostAsync("/Presupuestos/Crear", new FormUrlEncodedContent(datos));
    }

    private static HttpClient CrearCliente(WebApplicationFactory<Program> fabrica, string rol)
    {
        HttpClient cliente = fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad, IdentidadAdministrador);

        return cliente;
    }

    private EopDbContext CrearContexto() =>
        _fabrica.Services.CreateScope().ServiceProvider.GetRequiredService<EopDbContext>();

    private int AgregarAdministrador()
    {
        using EopDbContext contexto = CrearContexto();

        var administrador = new Usuario
        {
            NombreCompleto = "Administrador de navegación",
            CorreoCorporativo = "administrador.navegacion@eop.com.uy",
            EntraObjectId = IdentidadAdministrador,
            Rol = RolUsuario.Administrador,
            Activo = true
        };

        contexto.Usuarios.Add(administrador);
        contexto.SaveChanges();

        return administrador.Id;
    }

    // Presupuesto en Borrador con los datos ya confirmados (para que Documentos se pueda abrir)
    // y una fila de tipo Material (para abrir la selección de material).
    private int AgregarPresupuestoConfirmadoConMaterial()
    {
        int responsableId = AgregarAdministrador();

        using EopDbContext contexto = CrearContexto();

        var presupuesto = new Presupuesto
        {
            Codigo = "PRES-20261209-NAVEGACION-0001",
            NumeroCorrelativo = 1,
            NombreProyecto = "Navegación",
            ClienteId = _fabrica.ClienteActivoId,
            TipoProyectoId = _fabrica.TipoProyectoId,
            PlazoVigenciaDias = 30,
            ResponsableId = responsableId,
            Estado = EstadoPresupuesto.Borrador,
            FechaCreacion = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc)
        };

        presupuesto.ConfirmarDatosEconomicos(
            totalUYU: 1000m,
            totalUSD: 25m,
            cotizacion: 40m,
            fechaCotizacion: new DateOnly(2026, 12, 8),
            fechaConfirmacionUtc: new DateTime(2026, 12, 9, 12, 30, 0, DateTimeKind.Utc));

        contexto.Presupuestos.Add(presupuesto);
        contexto.SaveChanges();

        contexto.ConceptosPresupuesto.Add(new ConceptoPresupuesto
        {
            PresupuestoId = presupuesto.Id,
            TipoConceptoId = TipoConcepto.MaterialId,
            Concepto = "Cable de cobre",
            Cantidad = 10m,
            Unidad = UnidadMedida.Metro,
            PrecioUnitario = 100m,
            Moneda = Moneda.UYU
        });
        contexto.SaveChanges();

        return presupuesto.Id;
    }

    private int ObtenerConceptoMaterialId()
    {
        using EopDbContext contexto = CrearContexto();

        return contexto.ConceptosPresupuesto.Single().Id;
    }

    private List<Presupuesto> ObtenerPresupuestos()
    {
        using EopDbContext contexto = CrearContexto();

        return contexto.Presupuestos.ToList();
    }

    private Presupuesto ObtenerUnicoPresupuesto() => Assert.Single(ObtenerPresupuestos());

    // SQLite no tiene secuencias: numeramos contando los presupuestos. El repositorio real y su
    // secuencia se prueban en PresupuestosSqlServerTests.
    private sealed class RepositorioPresupuestosSinSecuencia(EopDbContext contexto) : IRepositorioPresupuestos
    {
        public async Task AgregarConCodigoAsignadoAsync(Presupuesto presupuesto, CancellationToken cancellationToken = default)
        {
            presupuesto.NumeroCorrelativo = contexto.Presupuestos.Count() + 1;
            presupuesto.Codigo = GeneradorCodigoPresupuesto.GenerarDesdeFechaUtc(
                presupuesto.FechaCreacion, presupuesto.NombreProyecto, presupuesto.NumeroCorrelativo);

            contexto.Presupuestos.Add(presupuesto);
            await contexto.SaveChangesAsync(cancellationToken);
        }

        // S4-T16: este repositorio no se usa para enviar a revisión interna.
        public Task<EstadoEnviarARevisionInterna> EnviarARevisionInternaSiCumpleAsync(
            int presupuestoId,
            Usuario usuario,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        // S4-T14: este repositorio se utiliza para las pruebas
        // de navegación y alta, no para almacenar documentos.
        public Task<bool> AsociarPdfComercialSiPuedeEditarAsync(
            Presupuesto presupuesto,
            Usuario usuario,
            string referencia,
            string nombreArchivo,
            DateTime fechaCargaUtc,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}