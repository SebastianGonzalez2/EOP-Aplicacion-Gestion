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

        // S4-T08: el nombre del proyecto permite acceder a su ficha.
        Assert.Contains("/Proyectos/Detalle/", fila);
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

    // S4-T07: búsqueda y filtros (US-025, RF-47).

    [Theory]
    [InlineData("")]
    [InlineData("?nombre=&clienteId=&estado=&tipoProyectoId=&responsableId=")]
    [InlineData("?nombre=%20%20%20")]
    public async Task SinCriteriosOConTodos_NoSeRestringeNada(string consulta)
    {
        AgregarProyectosParaFiltrar();

        string contenido = ObtenerContenido(await LeerListadoAsync("Operador", consulta));

        Assert.Equal(6, ObtenerFilas(contenido).Count);

        Assert.All(
            new[] { "clienteId", "estado", "tipoProyectoId", "responsableId" },
            filtro => Assert.Empty(ObtenerSeleccionadas(contenido, filtro)));
    }

    [Theory]
    [InlineData("solar")]
    [InlineData("Planta solar norte")]
    [InlineData("  solar  ")]
    public async Task BusquedaPorNombre_AdmiteParteONombreCompleto(string busqueda)
    {
        Agregar(1, "Planta solar norte");
        Agregar(2, "Caldera industrial");

        string contenido = ObtenerContenido(
            await LeerListadoAsync("Operador", "?nombre=" + Uri.EscapeDataString(busqueda)));

        Assert.Contains("Planta solar norte", Assert.Single(ObtenerFilas(contenido)));
    }

    [Theory]
    [InlineData("cliente", "Otro cliente")]
    [InlineData("estado", "Otro estado")]
    [InlineData("tipo", "Otro tipo")]
    [InlineData("responsable", "Otro responsable")]
    public async Task CadaFiltroPorSeparado_MuestraSoloLosQueCoinciden(string filtro, string distinto)
    {
        AgregarProyectosParaFiltrar();

        string consulta = filtro switch
        {
            "cliente" => $"?clienteId={_fabrica.ClienteInactivoId}",
            "estado" => $"?estado={(int)EstadoProyecto.Finalizado}",
            "tipo" => $"?tipoProyectoId={OtroTipoProyectoId}",
            _ => $"?responsableId={_fabrica.UsuarioInactivoId}"
        };

        string fila = Assert.Single(ObtenerFilas(ObtenerContenido(await LeerListadoAsync("Supervisor", consulta))));

        Assert.Contains(distinto, fila);
    }

    [Theory]
    [InlineData("", new[] { "Obra buscada", "Otro nombre" })]
    [InlineData("&nombre=buscada", new[] { "Obra buscada" })]
    public async Task LosCuatroFiltrosYLaBusqueda_SeCombinan(string busqueda, string[] esperados)
    {
        AgregarProyectosParaFiltrar();

        string consulta = $"?clienteId={_fabrica.ClienteActivoId}&estado={(int)EstadoProyecto.PendienteDeInicio}" +
            $"&tipoProyectoId={_fabrica.TipoProyectoId}&responsableId={_fabrica.UsuarioActivoId}{busqueda}";

        List<string> filas = ObtenerFilas(ObtenerContenido(await LeerListadoAsync("Administrador", consulta)));

        Assert.Equal(esperados.Length, filas.Count);
        Assert.All(esperados, nombre => Assert.Contains(filas, fila => fila.Contains(nombre)));
    }

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task ProyectosHistoricos_SeEncuentranPorClienteYResponsableInactivos(string rol)
    {
        Agregar(1, "Proyecto histórico", EstadoProyecto.Cancelado, _fabrica.ClienteInactivoId, _fabrica.UsuarioInactivoId);
        Agregar(2, "Proyecto actual");

        string consulta = $"?clienteId={_fabrica.ClienteInactivoId}&responsableId={_fabrica.UsuarioInactivoId}" +
            $"&estado={(int)EstadoProyecto.Cancelado}";

        string contenido = ObtenerContenido(await LeerListadoAsync(rol, consulta));

        Assert.Contains("Proyecto histórico", Assert.Single(ObtenerFilas(contenido)));
    }

    [Fact]
    public async Task Filtros_OfrecenTodosYLasOpcionesCompletas()
    {
        string contenido = ObtenerContenido(await LeerListadoAsync("Operador"));

        // Incluyen inactivos, a diferencia de los desplegables del alta.
        Assert.Equal(["Todos", "Cliente activo", "Cliente inactivo"], ObtenerOpciones(contenido, "clienteId"));
        Assert.Equal(["Todos", "Usuario activo", "Usuario inactivo"], ObtenerOpciones(contenido, "responsableId"));
        Assert.Equal(["Todos", "Eficiencia energética", "Obra"], ObtenerOpciones(contenido, "tipoProyectoId"));

        Assert.Equal(
            ["Todos", "Pendiente de inicio", "En ejecución", "En pausa", "Finalizado", "Cancelado"],
            ObtenerOpciones(contenido, "estado"));

        Assert.Equal(5, Regex.Matches(contenido, "class=\"form-label\"").Count);
    }

    [Fact]
    public async Task CriteriosElegidos_SeConservanYSePuedenLimpiar()
    {
        AgregarProyectosParaFiltrar();

        string consulta = $"?nombre=buscada&clienteId={_fabrica.ClienteActivoId}&estado={(int)EstadoProyecto.PendienteDeInicio}" +
            $"&tipoProyectoId={_fabrica.TipoProyectoId}&responsableId={_fabrica.UsuarioActivoId}";

        string contenido = ObtenerContenido(await LeerListadoAsync("Operador", consulta));

        Assert.Matches("<input id=\"f-nombre\"[^>]*value=\"buscada\"", contenido);
        Assert.Equal(["Cliente activo"], ObtenerSeleccionadas(contenido, "clienteId"));
        Assert.Equal(["Pendiente de inicio"], ObtenerSeleccionadas(contenido, "estado"));
        Assert.Equal(["Obra"], ObtenerSeleccionadas(contenido, "tipoProyectoId"));
        Assert.Equal(["Usuario activo"], ObtenerSeleccionadas(contenido, "responsableId"));

        // El formulario consulta por GET y limpiar es volver al listado sin parámetros.
        Assert.Matches("<form[^>]*method=\"get\"", contenido);
        Assert.Matches("<a[^>]*href=\"/Proyectos\">\\s*<i[^>]*></i>Limpiar filtros", contenido);
    }

    [Theory]
    [InlineData("Operador", false)]
    [InlineData("Supervisor", true)]
    [InlineData("Administrador", true)]
    public async Task SinCoincidencias_LoInformaYOfreceLimpiar(string rol, bool puedeCrear)
    {
        Agregar(1, "Proyecto visible");

        string contenido = ObtenerContenido(await LeerListadoAsync(rol, "?nombre=inexistente"));

        Assert.Contains("No hay proyectos que cumplan estos filtros", contenido);
        Assert.DoesNotContain("Todavía no hay proyectos registrados", contenido);
        Assert.DoesNotContain("<table", contenido);
        Assert.Equal(2, Regex.Matches(contenido, "Limpiar filtros</a>|Limpiar filtros\\s*</a>").Count);
        Assert.Equal(puedeCrear ? 1 : 0, Regex.Matches(contenido, EnlaceAlta).Count);
    }

    [Theory]
    [InlineData("estado=0")]
    [InlineData("estado=99")]
    [InlineData("estado=inventado")]
    [InlineData("clienteId=abc")]
    [InlineData("clienteId=999999")]
    [InlineData("tipoProyectoId=999999")]
    [InlineData("responsableId=-1")]
    [InlineData("responsableId=99999999999999999999")]
    public async Task CriterioInvalido_LoInformaSinMostrarProyectos(string criterio)
    {
        Agregar(1, "Proyecto visible");

        string contenido = ObtenerContenido(await LeerListadoAsync("Administrador", "?" + criterio));

        Assert.Contains("Alguno de los criterios no es válido", contenido);
        Assert.DoesNotContain("Proyecto visible", contenido);
        Assert.DoesNotContain("<table", contenido);
        Assert.DoesNotContain("Todavía no hay proyectos registrados", contenido);
    }

    [Theory]
    [InlineData(200, false)]
    [InlineData(201, true)]
    public async Task Busqueda_AdmiteHastaElLargoDelNombre(int largo, bool seRechaza)
    {
        string contenido = ObtenerContenido(await LeerListadoAsync("Operador", "?nombre=" + new string('a', largo)));

        Assert.Equal(seRechaza, contenido.Contains("Alguno de los criterios no es válido"));
    }

    [Fact]
    public async Task ListadoFiltrado_SinUnRolDeEopSeDeniega()
    {
        Agregar(1, "Proyecto visible");

        HttpResponseMessage respuesta = await CrearCliente("Invitado").GetAsync(Ruta + "?nombre=visible");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.DoesNotContain("Proyecto visible", await respuesta.Content.ReadAsStringAsync());
    }

    // S4-T08: acceso a la ficha del proyecto desde el listado (US-025, RF-46 y RF-73).

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Listado_PermiteAccederALaFichaDelProyectoSeleccionado(string rol)
    {
        Agregar(1, "Proyecto alfa");
        Agregar(2, "Proyecto beta");

        string contenido = ObtenerContenido(await LeerListadoAsync(rol));

        List<string> filas = ObtenerFilas(contenido);

        Assert.Equal(2, filas.Count);

        using HttpClient cliente = CrearCliente(rol);

        // Comprobamos dos proyectos distintos para asegurarnos de que cada enlace
        // lleva a la ficha correspondiente y no siempre al mismo proyecto.
        foreach (string nombre in new[] { "Proyecto alfa", "Proyecto beta" })
        {
            string fila = Assert.Single(filas, fila => fila.Contains(nombre));

            Match enlace = Regex.Match(
                fila,
                "<a[^>]*href=\"(/Proyectos/Detalle/[1-9][0-9]*)\"[^>]*>\\s*"
                + Regex.Escape(nombre) + "\\s*</a>");

            Assert.True(enlace.Success);

            HttpResponseMessage respuesta =
                await cliente.GetAsync(enlace.Groups[1].Value);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

            string ficha = WebUtility.HtmlDecode(
                await respuesta.Content.ReadAsStringAsync());

            Assert.Contains($"<h1>{nombre}</h1>", ficha);
        }
    }

    [Fact]
    public async Task Ficha_SinUnRolDeEopSeDeniega()
    {
        Agregar(1, "Proyecto protegido");

        string contenido = ObtenerContenido(
            await LeerListadoAsync("Administrador"));

        Match enlace = Regex.Match(
            contenido,
            "href=\"(/Proyectos/Detalle/[1-9][0-9]*)\"");

        Assert.True(enlace.Success);

        // RNF-4: aunque el usuario conozca la URL, el servidor debe comprobar su rol.
        using HttpClient cliente = CrearCliente("Invitado");

        HttpResponseMessage respuesta =
            await cliente.GetAsync(enlace.Groups[1].Value);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    // Sembrado por la migración junto con «Obra».
    private int OtroTipoProyectoId => _fabrica.TipoProyectoId == 1 ? 2 : 1;

    // «Obra buscada» cumple todo; cada uno de los demás difiere en un único criterio.
    private void AgregarProyectosParaFiltrar()
    {
        Agregar(1, "Obra buscada");
        Agregar(2, "Otro cliente buscada", clienteId: _fabrica.ClienteInactivoId);
        Agregar(3, "Otro estado buscada", EstadoProyecto.Finalizado);
        Agregar(4, "Otro tipo buscada", tipoProyectoId: OtroTipoProyectoId);
        Agregar(5, "Otro responsable buscada", responsableId: _fabrica.UsuarioInactivoId);
        Agregar(6, "Otro nombre");
    }

    private static List<string> ObtenerOpciones(string contenido, string filtro) =>
        Regex.Matches(ObtenerDesplegable(contenido, filtro), "<option[^>]*>(.*?)</option>")
            .Select(opcion => opcion.Groups[1].Value)
            .ToList();

    private static List<string> ObtenerSeleccionadas(string contenido, string filtro) =>
        Regex.Matches(ObtenerDesplegable(contenido, filtro), "<option[^>]*selected[^>]*>(.*?)</option>")
            .Select(opcion => opcion.Groups[1].Value)
            .ToList();

    private static string ObtenerDesplegable(string contenido, string filtro) =>
        Regex.Match(contenido, $"<select[^>]*name=\"{filtro}\".*?</select>", RegexOptions.Singleline).Value;

    // Cada proyecto se crea un minuto después que el de número anterior.
    private void Agregar(
        int numero,
        string nombre,
        EstadoProyecto estado = EstadoProyecto.PendienteDeInicio,
        int? clienteId = null,
        int? responsableId = null,
        int? tipoProyectoId = null)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();

        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        contexto.Proyectos.Add(new Proyecto
        {
            Codigo = $"PRO-20261207-PRUEBA-{numero:D4}",
            NumeroCorrelativo = numero,
            Nombre = nombre,
            ClienteId = clienteId ?? _fabrica.ClienteActivoId,
            TipoProyectoId = tipoProyectoId ?? _fabrica.TipoProyectoId,
            ResponsableId = responsableId ?? _fabrica.UsuarioActivoId,
            Estado = estado,
            FechaInicio = new DateOnly(2026, 12, 10),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 7, 15, numero, 0)
        });

        contexto.SaveChanges();
    }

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

    private async Task<string> LeerListadoAsync(string rol, string consulta = "")
    {
        HttpResponseMessage respuesta = await CrearCliente(rol).GetAsync(Ruta + consulta);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    // Solo el contenido de la pantalla, sin el menú ni la barra de arriba.
    private static string ObtenerContenido(string html) =>
        Regex.Match(html, "<main.*?</main>", RegexOptions.Singleline).Value;

    private static List<string> ObtenerFilas(string contenido)
    {
        string cuerpo = Regex.Match(contenido, "<tbody>.*?</tbody>", RegexOptions.Singleline).Value;

        return Regex.Matches(cuerpo, "<tr>.*?</tr>", RegexOptions.Singleline)
            .Select(fila => fila.Value)
            .ToList();
    }
}