using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T03: secciones de la ficha y navegación entre ellas (US-028, RF-54), por HTTP a la app entera.
public sealed class SeccionesFichaProyectoTests : IDisposable
{
    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Ficha_OfreceLasOchoPestanasYAbreElResumen(string rol)
    {
        int id = CrearProyecto();

        string ficha = await LeerFichaAsync($"/Proyectos/Detalle/{id}", rol);

        string barra = Regex.Match(ficha, "<nav class=\"pestanas\".*?</nav>", RegexOptions.Singleline).Value;
        MatchCollection pestanas = Regex.Matches(barra, "<a [^>]*href=\"([^\"]*)\"[^>]*>\\s*<i [^>]*></i>([^<]*)</a>");
        Assert.Equal(
            ["Resumen", "Presupuesto", "Documentos", "Facturas de venta", "Facturas de compra", "Cronograma",
                "Participantes", "Resumen económico"],
            pestanas.Select(pestana => pestana.Groups[2].Value.Trim()));
        // Todas apuntan a secciones de este mismo proyecto.
        Assert.All(pestanas, pestana => Assert.StartsWith($"/Proyectos/Detalle/{id}?seccion=", pestana.Groups[1].Value));
        ComprobarPestanaActiva(ficha, "Resumen");
        Assert.Contains("Resumen general", ficha);
        Assert.DoesNotContain("data-participantes", ficha);
    }

    [Theory]
    [InlineData("Cronograma", "Cronograma")]
    [InlineData("ResumenEconomico", "Resumen económico")]
    public async Task SeccionPendiente_AvisaQueNoEstaDisponibleYNoOfreceAcciones(string seccion, string nombre)
    {
        int id = CrearProyecto();

        string ficha = await LeerFichaAsync($"/Proyectos/Detalle/{id}?seccion={seccion}");

        ComprobarPestanaActiva(ficha, nombre);
        string contenido = Contenido(ficha);
        Assert.Contains($"<h2>{nombre}</h2>", contenido);
        Assert.Contains("Esta sección todavía no está disponible.", contenido);
        Assert.DoesNotMatch("<(a|button|form|input)\\b", contenido);
        // La información general del proyecto se sigue viendo en todas las secciones.
        Assert.Contains("<dt>Responsable</dt>", ficha);
    }

    [Fact]
    public async Task SeccionPresupuesto_SinPresupuestoAsociado_LoIndica()
    {
        int id = CrearProyecto();

        string contenido = Contenido(await LeerFichaAsync($"/Proyectos/Detalle/{id}?seccion=Presupuesto"));

        Assert.Contains("Este proyecto no tiene un presupuesto asociado.", contenido);
        Assert.DoesNotContain("<a ", contenido);
    }

    [Fact]
    public async Task SeccionParticipantes_MuestraLosDelProyecto()
    {
        int id = CrearProyecto();

        string ficha = await LeerFichaAsync($"/Proyectos/Detalle/{id}?seccion=Participantes");

        ComprobarPestanaActiva(ficha, "Participantes");
        Assert.Single(Regex.Matches(Contenido(ficha), "<li"));
        Assert.Contains("Usuario activo", Contenido(ficha));
    }

    [Theory]
    [InlineData("NoExiste")]
    [InlineData("99")]
    public async Task SeccionDesconocida_MuestraElResumen(string seccion)
    {
        int id = CrearProyecto();

        ComprobarPestanaActiva(await LeerFichaAsync($"/Proyectos/Detalle/{id}?seccion={seccion}"), "Resumen");
    }

    [Fact]
    public async Task SeccionDeUnProyectoInexistente_Devuelve404()
    {
        using HttpClient cliente = CrearCliente("Operador");

        HttpResponseMessage respuesta = await cliente.GetAsync("/Proyectos/Detalle/999?seccion=Participantes");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    // S5-T11: solo los roles autorizados pueden iniciar
    // el registro manual de una factura de venta.
    [Theory]
    [InlineData("Administrador", true)]
    [InlineData("Supervisor", true)]
    [InlineData("Operador", false)]
    public async Task FacturasDeVenta_MuestraRegistroSegunRol(
        string rol, bool puedeRegistrar)
    {
        int id = CrearProyecto();

        string ficha = await LeerFichaAsync(
            $"/Proyectos/Detalle/{id}?seccion=FacturasDeVenta",
            rol);

        string contenido = Contenido(ficha);

        if (puedeRegistrar)
        {
            Assert.Contains("Registrar factura de venta", contenido);
        }
        else
        {
            Assert.DoesNotContain("Registrar factura de venta", contenido);
        }
    }

    // S5-T14: lo mismo para el registro de una factura de compra.
    [Theory]
    [InlineData("Administrador", true)]
    [InlineData("Supervisor", true)]
    [InlineData("Operador", false)]
    public async Task FacturasDeCompra_MuestraRegistroSegunRol(string rol, bool puedeRegistrar)
    {
        int id = CrearProyecto();

        string contenido = Contenido(await LeerFichaAsync($"/Proyectos/Detalle/{id}?seccion=FacturasDeCompra", rol));

        Assert.Equal(puedeRegistrar, contenido.Contains($"href=\"/FacturasCompra/Registrar/{id}\""));
    }

    private static void ComprobarPestanaActiva(string ficha, string nombre)
    {
        Match activa = Assert.Single(Regex.Matches(
            ficha, "<a class=\"pestana activa\" aria-current=\"page\"[^>]*>\\s*<i [^>]*></i>([^<]*)</a>"));
        Assert.Equal(nombre, activa.Groups[1].Value.Trim());
    }

    // Lo que muestra la sección elegida, debajo de las pestañas.
    private static string Contenido(string ficha) =>
        Regex.Match(ficha, "<div class=\"p-4\" data-seccion=.*?</section>", RegexOptions.Singleline).Value;

    private HttpClient CrearCliente(string rol)
    {
        HttpClient cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);
        return cliente;
    }

    private async Task<string> LeerFichaAsync(string ruta, string rol = "Operador")
    {
        using HttpClient cliente = CrearCliente(rol);

        HttpResponseMessage respuesta = await cliente.GetAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private int CrearProyecto()
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261207-SECCIONES-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra",
            ClienteId = _fabrica.ClienteActivoId,
            TipoProyectoId = _fabrica.TipoProyectoId,
            ResponsableId = _fabrica.UsuarioActivoId,
            FechaInicio = new DateOnly(2026, 12, 10),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 7, 15, 0, 0)
        };
        proyecto.IncorporarParticipante(_fabrica.UsuarioActivoId);
        contexto.Proyectos.Add(proyecto);
        contexto.SaveChanges();

        return proyecto.Id;
    }
}
