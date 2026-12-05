using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S4-T06: listado general de proyectos (US-025, RF-46 y RF-73), pedido por HTTP a la app entera.
// Cada prueba usa su propia fábrica, así arranca con la base sin proyectos.
public sealed class ListadoProyectosTests : IDisposable
{
    private const string Ruta = "/Proyectos";
    private const string EnlaceAlta = "href=\"/Proyectos/Crear\"";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData("Operador", false)]
    [InlineData("Supervisor", true)]
    [InlineData("Administrador", true)]
    public async Task SinProyectos_LoInformaYOfreceElAltaSoloAQuienPuedeCrear(string rol, bool puedeCrear)
    {
        string html = await LeerListadoAsync(rol);
        string contenido = ObtenerContenido(html);

        Assert.Contains("Todavía no hay proyectos registrados", contenido);
        Assert.DoesNotContain("<table", contenido);
        Assert.Equal(puedeCrear ? 1 : 0, Regex.Matches(contenido, EnlaceAlta).Count);
    }

    [Theory]
    [InlineData("Operador", false)]
    [InlineData("Supervisor", true)]
    [InlineData("Administrador", true)]
    public async Task ConProyectos_LosTresRolesLosConsultanYElAltaDependeDelRol(string rol, bool puedeCrear)
    {
        Agregar(1, "Proyecto visible");

        string html = await LeerListadoAsync(rol);
        string contenido = ObtenerContenido(html);

        // El Operador no participa ni es Responsable: igual lo ve (RF-73).
        Assert.Contains("Proyecto visible", contenido);
        Assert.Contains("Se muestra 1 proyecto.", contenido);
        Assert.Equal(puedeCrear ? 1 : 0, Regex.Matches(contenido, EnlaceAlta).Count);
        Assert.Matches("<a class=\"nav-enlace activo\" aria-current=\"page\" href=\"/Proyectos\">", html);
    }

    [Fact]
    public async Task Listado_MuestraSoloLasColumnasDeRf46ConLosDatosGuardados()
    {
        Agregar(1, "Auditoría energética");

        string contenido = ObtenerContenido(await LeerListadoAsync("Administrador"));

        string[] columnas = Regex.Matches(contenido, "<th scope=\"col\">(.*?)</th>")
            .Select(columna => columna.Groups[1].Value)
            .ToArray();
        Assert.Equal(
            ["Proyecto", "Cliente", "Estado", "Tipo de proyecto", "Responsable", "Fecha de inicio"], columnas);

        string fila = Assert.Single(ObtenerFilas(contenido));
        Assert.Equal(6, Regex.Matches(fila, "<td").Count);
        foreach (string dato in new[]
                 {
                     "Auditoría energética", "PRO-20261207-PRUEBA-0001", "Cliente activo", "Pendiente de inicio",
                     ">Obra<", "Usuario activo", ">UA<", "10/12/2026"
                 })
        {
            Assert.Contains(dato, fila);
        }

        // La fecha estimada de finalización no es una columna del listado.
        Assert.DoesNotContain("20/01/2027", contenido);
        // En la tabla la etiqueta va en tamaño normal; la grande es la de la ficha.
        Assert.DoesNotContain("fs-6", fila);
        // La búsqueda y los filtros (S4-T07) y el acceso a la ficha (S4-T08) todavía no están.
        Assert.DoesNotContain("<form", contenido);
        Assert.DoesNotContain("/Proyectos/Detalle", contenido);
    }

    [Fact]
    public async Task Listado_IncluyeLosProyectosEnCualquierEstadoConLosMasRecientesPrimero()
    {
        Agregar(1, "Obra pendiente", EstadoProyecto.PendienteDeInicio);
        Agregar(2, "Obra en ejecución", EstadoProyecto.EnEjecucion);
        Agregar(3, "Obra en pausa", EstadoProyecto.EnPausa);
        Agregar(4, "Obra finalizada", EstadoProyecto.Finalizado);
        Agregar(5, "Obra cancelada", EstadoProyecto.Cancelado);

        string contenido = ObtenerContenido(await LeerListadoAsync("Operador"));
        List<string> filas = ObtenerFilas(contenido);

        (string Nombre, string Estado)[] esperado =
        [
            ("Obra cancelada", "Cancelado"),
            ("Obra finalizada", "Finalizado"),
            ("Obra en pausa", "En pausa"),
            ("Obra en ejecución", "En ejecución"),
            ("Obra pendiente", "Pendiente de inicio")
        ];
        Assert.Equal(esperado.Length, filas.Count);
        Assert.All(esperado.Zip(filas), par =>
        {
            Assert.Contains(par.First.Nombre, par.Second);
            Assert.Contains($">{par.First.Estado}<", par.Second);
        });
        Assert.Contains("Se muestran 5 proyectos.", contenido);
    }

    [Fact]
    public async Task Listado_ConservaLosProyectosDeClientesYResponsablesInactivos()
    {
        Agregar(1, "Proyecto histórico", clienteId: _fabrica.ClienteInactivoId, responsableId: _fabrica.UsuarioInactivoId);

        string fila = Assert.Single(ObtenerFilas(ObtenerContenido(await LeerListadoAsync("Supervisor"))));

        Assert.Contains("Cliente inactivo", fila);
        Assert.Contains("Usuario inactivo", fila);
    }

    // Cada proyecto se crea un minuto después que el de número anterior.
    private void Agregar(
        int numero,
        string nombre,
        EstadoProyecto estado = EstadoProyecto.PendienteDeInicio,
        int? clienteId = null,
        int? responsableId = null)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        contexto.Proyectos.Add(new Proyecto
        {
            Codigo = $"PRO-20261207-PRUEBA-{numero:D4}",
            NumeroCorrelativo = numero,
            Nombre = nombre,
            ClienteId = clienteId ?? _fabrica.ClienteActivoId,
            TipoProyectoId = _fabrica.TipoProyectoId,
            ResponsableId = responsableId ?? _fabrica.UsuarioActivoId,
            Estado = estado,
            FechaInicio = new DateOnly(2026, 12, 10),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 7, 15, numero, 0)
        });
        contexto.SaveChanges();
    }

    private async Task<string> LeerListadoAsync(string rol)
    {
        HttpClient cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);

        HttpResponseMessage respuesta = await cliente.GetAsync(Ruta);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    // Solo el contenido de la pantalla, sin el menú ni la barra de arriba.
    private static string ObtenerContenido(string html) =>
        Regex.Match(html, "<main.*?</main>", RegexOptions.Singleline).Value;

    private static List<string> ObtenerFilas(string contenido)
    {
        string cuerpo = Regex.Match(contenido, "<tbody>.*?</tbody>", RegexOptions.Singleline).Value;

        return Regex.Matches(cuerpo, "<tr>.*?</tr>", RegexOptions.Singleline).Select(fila => fila.Value).ToList();
    }
}
