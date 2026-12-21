using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T07: listado, búsqueda y filtros de la pestaña Documentos (US-034, RF-60 y RF-73), pedidos por HTTP
// a la app entera. Tipos fijos: 1 Plano, 2 Contrato, 3 Informe, 4 Fotografía, 5 Otro.
public sealed class ListadoDocumentosProyectoTests : IDisposable
{
    private const int Plano = 1;
    private const int Contrato = 2;
    private const int Informe = 3;

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly int _proyectoId;
    private readonly int _otroProyectoId;

    public ListadoDocumentosProyectoTests()
    {
        _proyectoId = CrearProyecto(1);
        _otroProyectoId = CrearProyecto(2);
    }

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task LosTresRolesConsultanLosDocumentosDelProyecto(string rol)
    {
        // El Operador no es Responsable ni participante: igual consulta (RF-73).
        Agregar(_proyectoId, "plano-general.pdf", Plano, new DateTime(2026, 12, 20, 15, 0, 0));

        string contenido = await LeerDocumentosAsync(rol);

        Assert.Contains("plano-general.pdf", contenido);
        Assert.Contains("Se muestra 1 documento.", contenido);
    }

    [Fact]
    public async Task MuestraLosDatosDeRf60ConLaFechaEnHoraDeUruguay()
    {
        // 02:30 UTC del 21/12 son las 23:30 del 20/12 en Uruguay.
        Agregar(_proyectoId, "Contrato marco.docx", Contrato, new DateTime(2026, 12, 21, 2, 30, 0), 1536);

        string contenido = await LeerDocumentosAsync("Supervisor");

        string[] columnas = Regex.Matches(contenido, "<th scope=\"col\">(.*?)</th>")
            .Select(columna => columna.Groups[1].Value)
            .ToArray();
        Assert.Equal(["Nombre del archivo", "Tipo de documento", "Fecha de subida", "Subido por", "Tamaño"], columnas);

        string fila = Assert.Single(ObtenerFilas(contenido));
        foreach (string dato in new[] { "Contrato marco.docx", ">Contrato<", "20/12/2026 23:30", "Usuario activo", "1,5 KB" })
        {
            Assert.Contains(dato, fila);
        }
    }

    [Fact]
    public async Task MuestraSoloLosDocumentosDelProyectoConsultado()
    {
        Agregar(_proyectoId, "del-proyecto.pdf", Plano, new DateTime(2026, 12, 20, 15, 0, 0));
        Agregar(_otroProyectoId, "de-otro-proyecto.pdf", Plano, new DateTime(2026, 12, 20, 15, 0, 0));

        string contenido = await LeerDocumentosAsync("Operador");

        Assert.Contains("del-proyecto.pdf", contenido);
        Assert.DoesNotContain("de-otro-proyecto.pdf", contenido);

        // Ni combinando filtros se cuelan documentos de otro proyecto.
        contenido = await LeerDocumentosAsync("Operador", "&tipoDocumento=1&nombre=proyecto");
        Assert.Contains("del-proyecto.pdf", contenido);
        Assert.DoesNotContain("de-otro-proyecto.pdf", contenido);
    }

    [Fact]
    public async Task OrdenaLosMasRecientesPrimero()
    {
        Agregar(_proyectoId, "a-viejo.pdf", Plano, new DateTime(2026, 12, 18, 12, 0, 0));
        Agregar(_proyectoId, "b-reciente.pdf", Plano, new DateTime(2026, 12, 20, 12, 0, 0));
        Agregar(_proyectoId, "c-intermedio.pdf", Plano, new DateTime(2026, 12, 19, 12, 0, 0));

        List<string> filas = ObtenerFilas(await LeerDocumentosAsync("Administrador"));

        Assert.Equal(["b-reciente.pdf", "c-intermedio.pdf", "a-viejo.pdf"],
            filas.Select(fila => Regex.Match(fila, "(\\w|-)+\\.pdf").Value));
    }

    [Fact]
    public async Task BuscaPorNombreConElNombreCompletoOUnaParte()
    {
        Agregar(_proyectoId, "Plano planta baja.pdf", Plano, new DateTime(2026, 12, 20, 12, 0, 0));
        Agregar(_proyectoId, "Contrato marco.pdf", Contrato, new DateTime(2026, 12, 20, 13, 0, 0));

        string completo = await LeerDocumentosAsync("Operador", "&nombre=Plano planta baja.pdf");
        string parte = await LeerDocumentosAsync("Operador", "&nombre=planta");
        string conEspacios = await LeerDocumentosAsync("Operador", "&nombre=  Plano  ");

        foreach (string contenido in new[] { completo, parte, conEspacios })
        {
            Assert.Contains("Plano planta baja.pdf", contenido);
            Assert.DoesNotContain("Contrato marco.pdf", contenido);
        }
    }

    [Fact]
    public async Task LosComodinesDeLaBusquedaSeTomanComoTexto()
    {
        Agregar(_proyectoId, "informe 100%.pdf", Informe, new DateTime(2026, 12, 20, 12, 0, 0));
        Agregar(_proyectoId, "informe final.pdf", Informe, new DateTime(2026, 12, 20, 13, 0, 0));

        string contenido = await LeerDocumentosAsync("Operador", "&nombre=100%25");

        Assert.Contains("informe 100%.pdf", contenido);
        Assert.DoesNotContain("informe final.pdf", contenido);
    }

    [Fact]
    public async Task FiltraPorTipoDeDocumento()
    {
        Agregar(_proyectoId, "plano.pdf", Plano, new DateTime(2026, 12, 20, 12, 0, 0));
        Agregar(_proyectoId, "contrato.pdf", Contrato, new DateTime(2026, 12, 20, 13, 0, 0));
        Agregar(_proyectoId, "informe.pdf", Informe, new DateTime(2026, 12, 20, 14, 0, 0));

        string contenido = await LeerDocumentosAsync("Supervisor", "&tipoDocumento=2");

        Assert.Equal(["contrato.pdf"], ObtenerFilas(contenido).Select(fila => Regex.Match(fila, "\\w+\\.pdf").Value));
        Assert.Equal(["Contrato"], ObtenerSeleccionadas(contenido));
    }

    [Fact]
    public async Task OfreceLosCincoTiposFijosYTodos()
    {
        string contenido = await LeerDocumentosAsync("Operador");

        Assert.Equal(
            ["Todos", "Plano", "Contrato", "Informe", "Fotografía", "Otro"],
            ObtenerOpciones(contenido, "tipoDocumento"));
    }

    [Fact]
    public async Task FiltraPorElDiaDeSubidaSegunLaHoraDeUruguay()
    {
        // 02:30 UTC del 21/12 es todavía el 20/12 en Uruguay; 03:00 UTC ya es el 21/12.
        Agregar(_proyectoId, "antes-de-medianoche.pdf", Plano, new DateTime(2026, 12, 21, 2, 59, 0));
        Agregar(_proyectoId, "despues-de-medianoche.pdf", Plano, new DateTime(2026, 12, 21, 3, 0, 0));

        string del20 = await LeerDocumentosAsync("Operador", "&fechaSubida=2026-12-20");
        string del21 = await LeerDocumentosAsync("Operador", "&fechaSubida=2026-12-21");

        Assert.Contains("antes-de-medianoche.pdf", del20);
        Assert.DoesNotContain("despues-de-medianoche.pdf", del20);
        Assert.Contains("despues-de-medianoche.pdf", del21);
        Assert.DoesNotContain("antes-de-medianoche.pdf", del21);
        Assert.Contains("value=\"2026-12-20\"", del20);
    }

    [Fact]
    public async Task ElTipoSeCombinaConLaFechaYConLaBusqueda()
    {
        Agregar(_proyectoId, "plano-hoy.pdf", Plano, new DateTime(2026, 12, 20, 15, 0, 0));
        Agregar(_proyectoId, "plano-ayer.pdf", Plano, new DateTime(2026, 12, 19, 15, 0, 0));
        Agregar(_proyectoId, "contrato-hoy.pdf", Contrato, new DateTime(2026, 12, 20, 16, 0, 0));
        Agregar(_proyectoId, "informe-hoy.pdf", Informe, new DateTime(2026, 12, 20, 17, 0, 0));

        string tipoYFecha = await LeerDocumentosAsync("Operador", "&tipoDocumento=1&fechaSubida=2026-12-20");
        string todoJunto = await LeerDocumentosAsync("Operador", "&tipoDocumento=1&fechaSubida=2026-12-20&nombre=hoy");
        string sinCoincidencias = await LeerDocumentosAsync("Operador", "&tipoDocumento=1&fechaSubida=2026-12-20&nombre=ayer");

        Assert.Equal(["plano-hoy.pdf"], ObtenerFilas(tipoYFecha).Select(fila => Regex.Match(fila, "[\\w-]+\\.pdf").Value));
        Assert.Equal(["plano-hoy.pdf"], ObtenerFilas(todoJunto).Select(fila => Regex.Match(fila, "[\\w-]+\\.pdf").Value));
        Assert.Contains("No hay documentos que cumplan estos filtros", sinCoincidencias);
    }

    [Fact]
    public async Task SinDocumentos_LoInformaYSinCoincidenciasLoDiceDistinto()
    {
        string sinDocumentos = await LeerDocumentosAsync("Operador");
        Assert.Contains("Este proyecto todavía no tiene documentos", sinDocumentos);
        Assert.DoesNotContain("<table", sinDocumentos);

        Agregar(_proyectoId, "plano.pdf", Plano, new DateTime(2026, 12, 20, 12, 0, 0));
        string sinCoincidencias = await LeerDocumentosAsync("Operador", "&nombre=nada");
        Assert.Contains("No hay documentos que cumplan estos filtros", sinCoincidencias);
        Assert.DoesNotContain("Este proyecto todavía no tiene documentos", sinCoincidencias);
        Assert.DoesNotContain("<table", sinCoincidencias);
    }

    [Theory]
    [InlineData("&tipoDocumento=99")]
    [InlineData("&tipoDocumento=0")]
    [InlineData("&tipoDocumento=Plano")]
    [InlineData("&fechaSubida=ayer")]
    [InlineData("&fechaSubida=0001-01-01")]
    [InlineData("&fechaSubida=9999-12-31")]
    public async Task UnCriterioInvalido_NoConsultaYLoExplica(string consulta)
    {
        Agregar(_proyectoId, "plano.pdf", Plano, new DateTime(2026, 12, 20, 12, 0, 0));

        string contenido = await LeerDocumentosAsync("Supervisor", consulta);

        Assert.Contains("Alguno de los criterios no es válido", contenido);
        Assert.DoesNotContain("plano.pdf", contenido);
        Assert.DoesNotContain("<table", contenido);
    }

    [Fact]
    public async Task UnNombreDemasiadoLargo_SeRechaza()
    {
        string contenido = await LeerDocumentosAsync("Supervisor", "&nombre=" + new string('a', 256));

        Assert.Contains("Alguno de los criterios no es válido", contenido);
    }

    [Fact]
    public async Task ElListadoNoExponeLaReferenciaAlArchivo()
    {
        Agregar(_proyectoId, "plano.pdf", Plano, new DateTime(2026, 12, 20, 12, 0, 0));

        string contenido = await LeerDocumentosAsync("Administrador");

        // RNF-5: a la pantalla no llega nada que permita encontrar el archivo en el almacenamiento.
        Assert.DoesNotContain("documentos-proyecto/", contenido);
        Assert.DoesNotContain("blob.core.windows.net", contenido);
    }

    [Fact]
    public async Task UnProyectoQueNoExiste_DaNoEncontrado()
    {
        using HttpClient cliente = CrearCliente("Supervisor");

        HttpResponseMessage respuesta = await cliente.GetAsync("/Proyectos/Detalle/999999?seccion=Documentos&nombre=a");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task OtrasPestanas_NoMuestranElListado()
    {
        Agregar(_proyectoId, "plano.pdf", Plano, new DateTime(2026, 12, 20, 12, 0, 0));
        using HttpClient cliente = CrearCliente("Supervisor");

        string resumen = WebUtility.HtmlDecode(await cliente.GetStringAsync($"/Proyectos/Detalle/{_proyectoId}"));

        Assert.DoesNotContain("data-listado-documentos", resumen);
        Assert.DoesNotContain("plano.pdf", resumen);
    }

    private static List<string> ObtenerOpciones(string contenido, string filtro) =>
        Regex.Matches(ObtenerDesplegable(contenido, filtro), "<option[^>]*>(.*?)</option>")
            .Select(opcion => opcion.Groups[1].Value)
            .ToList();

    private static List<string> ObtenerSeleccionadas(string contenido) =>
        Regex.Matches(ObtenerDesplegable(contenido, "tipoDocumento"), "<option[^>]*selected[^>]*>(.*?)</option>")
            .Select(opcion => opcion.Groups[1].Value)
            .ToList();

    private static string ObtenerDesplegable(string contenido, string filtro) =>
        Regex.Match(contenido, $"<select[^>]*name=\"{filtro}\".*?</select>", RegexOptions.Singleline).Value;

    private static List<string> ObtenerFilas(string contenido)
    {
        string cuerpo = Regex.Match(contenido, "<tbody>.*?</tbody>", RegexOptions.Singleline).Value;

        return Regex.Matches(cuerpo, "<tr>.*?</tr>", RegexOptions.Singleline)
            .Select(fila => fila.Value)
            .ToList();
    }

    // Solo el contenido de la pestaña, sin el menú ni la barra de arriba.
    private async Task<string> LeerDocumentosAsync(string rol, string consulta = "")
    {
        using HttpClient cliente = CrearCliente(rol);

        HttpResponseMessage respuesta = await cliente.GetAsync(
            $"/Proyectos/Detalle/{_proyectoId}?seccion=Documentos{consulta}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        string html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        return Regex.Match(html, "<main.*?</main>", RegexOptions.Singleline).Value;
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

    private int CrearProyecto(int numero)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var proyecto = new Proyecto
        {
            Codigo = $"PRO-20261221-DOCUMENTOS-{numero:0000}",
            NumeroCorrelativo = numero,
            Nombre = $"Obra {numero}",
            ClienteId = _fabrica.ClienteActivoId,
            TipoProyectoId = _fabrica.TipoProyectoId,
            ResponsableId = _fabrica.UsuarioActivoId,
            FechaInicio = new DateOnly(2026, 12, 20),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 19, 15, 0, 0)
        };
        contexto.Proyectos.Add(proyecto);
        contexto.SaveChanges();

        return proyecto.Id;
    }

    private void Agregar(int proyectoId, string nombre, int tipoDocumentoId, DateTime fechaSubidaUtc, long tamanio = 2048)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        contexto.DocumentosProyecto.Add(new DocumentoProyecto
        {
            ProyectoId = proyectoId,
            TipoDocumentoId = tipoDocumentoId,
            NombreArchivo = nombre,
            ReferenciaArchivo = $"documentos-proyecto/{Guid.NewGuid():N}.pdf",
            TamanioEnBytes = tamanio,
            FechaSubida = fechaSubidaUtc,
            SubidoPorId = _fabrica.UsuarioActivoId
        });
        contexto.SaveChanges();
    }
}
