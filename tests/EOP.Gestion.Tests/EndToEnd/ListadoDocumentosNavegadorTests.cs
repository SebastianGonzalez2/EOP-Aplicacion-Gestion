using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// S5-T07 (US-034, RF-60): buscar y filtrar los documentos de la ficha en un navegador real, a distintos tamaños.
public sealed class ListadoDocumentosNavegadorTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private AplicacionEnNavegador? _aplicacion;
    private int _proyectoId;

    private AplicacionEnNavegador App => _aplicacion!;

    public async Task InitializeAsync()
    {
        if (RequisitosEnNavegador.MotivoParaOmitir != null)
        {
            return;
        }

        _aplicacion = await AplicacionEnNavegador.IniciarAsync(_cadenaConexion);
    }

    public async Task DisposeAsync()
    {
        if (_aplicacion == null)
        {
            return;
        }

        string[] errores = [.. _aplicacion.ErroresDeScript];
        await _aplicacion.DisposeAsync();

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.EnsureDeletedAsync();

        Assert.Empty(errores);
    }

    [FactEnNavegador]
    public async Task Operador_BuscaYFiltraLosDocumentos_EnCadaTamanioSinDesplazarLaPagina()
    {
        await PrepararDatosAsync();

        foreach (int ancho in new[] { 1366, 768, 375 })
        {
            // Un operador que no participa en el proyecto: consulta, pero no ve el formulario de carga.
            var (_, objectId) = await App.CrearUsuarioAsync(RolUsuario.Operador);
            IBrowserContext navegador = await App.AbrirNavegadorAsync(objectId, ancho, 900);
            IPage pagina = await App.IniciarSesionAsync(navegador);

            await pagina.GotoAsync($"/Proyectos/Detalle/{_proyectoId}?seccion=Documentos");
            await Expect(pagina.Locator("[data-listado-documentos] tbody tr")).ToHaveCountAsync(3);
            await Expect(pagina.Locator("#formulario-cargar-documento")).ToHaveCountAsync(0);
            await ComprobarSinDesplazamientoAsync(pagina, "todos");

            // Buscar por nombre.
            await pagina.FillAsync("#f-nombre-documento", "contrato");
            await ClicYEsperarPaginaAsync(pagina.GetByRole(AriaRole.Button, new() { Name = "Buscar" }));
            await Expect(pagina.Locator("[data-listado-documentos] tbody tr")).ToHaveCountAsync(1);
            await Expect(pagina.Locator("[data-listado-documentos] tbody")).ToContainTextAsync("Contrato marco");
            await Expect(pagina.Locator("#f-nombre-documento")).ToHaveValueAsync("contrato");
            await Expect(pagina.Locator(".pestana.activa")).ToHaveTextAsync("Documentos");

            // Limpiar vuelve al listado completo.
            await ClicYEsperarPaginaAsync(pagina.GetByRole(AriaRole.Link, new() { Name = "Limpiar filtros" }));
            await Expect(pagina.Locator("[data-listado-documentos] tbody tr")).ToHaveCountAsync(3);

            // Filtrar por tipo y por fecha, combinados.
            await pagina.SelectOptionAsync("#f-tipo-documento", new SelectOptionValue { Label = "Plano" });
            await pagina.FillAsync("#f-fecha-subida", "2026-12-20");
            await ClicYEsperarPaginaAsync(pagina.GetByRole(AriaRole.Button, new() { Name = "Buscar" }));
            await Expect(pagina.Locator("[data-listado-documentos] tbody tr")).ToHaveCountAsync(1);
            await Expect(pagina.Locator("[data-listado-documentos] tbody")).ToContainTextAsync("Plano planta baja");
            await ComprobarSinDesplazamientoAsync(pagina, "tipo-y-fecha");

            // Sin coincidencias.
            await pagina.FillAsync("#f-nombre-documento", "no existe");
            await ClicYEsperarPaginaAsync(pagina.GetByRole(AriaRole.Button, new() { Name = "Buscar" }));
            await Expect(pagina.Locator("[data-listado-documentos] .sin-resultados"))
                .ToContainTextAsync("No hay documentos que cumplan estos filtros");
            await ComprobarSinDesplazamientoAsync(pagina, "sin-resultados");
        }
    }

    private async Task PrepararDatosAsync()
    {
        using EopDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync();

        var cliente = new Cliente
        {
            Nombre = "Cliente Navegador S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var responsable = new Usuario
        {
            NombreCompleto = "Ana Responsable",
            CorreoCorporativo = "ana@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        contexto.AddRange(cliente, responsable);
        await contexto.SaveChangesAsync();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261221-OBRA-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra de prueba",
            ClienteId = cliente.Id,
            TipoProyectoId = (await contexto.TiposProyecto.FirstAsync()).Id,
            ResponsableId = responsable.Id,
            FechaInicio = new DateOnly(2026, 12, 20),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 19, 15, 0, 0)
        };
        proyecto.IncorporarParticipante(responsable.Id);
        contexto.Proyectos.Add(proyecto);
        await contexto.SaveChangesAsync();
        _proyectoId = proyecto.Id;

        // Un nombre larguísimo para comprobar que la tabla no ensancha la pantalla.
        string nombreLargo = "Informe de auditoría energética de la planta industrial de Montevideo versión final revisada.pdf";
        contexto.DocumentosProyecto.AddRange(
            Documento(1, "Plano planta baja.dwg", new DateTime(2026, 12, 20, 18, 0, 0), 3_400_000, responsable.Id),
            Documento(2, "Contrato marco.docx", new DateTime(2026, 12, 19, 14, 30, 0), 85_000, responsable.Id),
            Documento(3, nombreLargo, new DateTime(2026, 12, 18, 9, 15, 0), 1_500_000, responsable.Id));
        await contexto.SaveChangesAsync();
    }

    // Tipos fijos: 1 Plano, 2 Contrato, 3 Informe. La referencia se arma sola, es un dato interno.
    private DocumentoProyecto Documento(int tipo, string nombre, DateTime subidoUtc, long tamanio, int usuarioId) => new()
    {
        ProyectoId = _proyectoId,
        TipoDocumentoId = tipo,
        NombreArchivo = nombre,
        ReferenciaArchivo = $"documentos-proyecto/{Guid.NewGuid():N}.pdf",
        TamanioEnBytes = tamanio,
        FechaSubida = subidoUtc,
        SubidoPorId = usuarioId
    };

    private static async Task ClicYEsperarPaginaAsync(ILocator elemento)
    {
        var carga = new TaskCompletionSource();
        void AlCargar(object? origen, IPage pagina) => carga.TrySetResult();

        elemento.Page.Load += AlCargar;
        await elemento.ClickAsync();
        await carga.Task.WaitAsync(TimeSpan.FromSeconds(30));
        elemento.Page.Load -= AlCargar;
    }

    private static async Task ComprobarSinDesplazamientoAsync(IPage pagina, string estado)
    {
        await pagina.Locator("[data-listado-documentos]").ScrollIntoViewIfNeededAsync();
        int sobrante = await pagina.EvaluateAsync<int>(
            "() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

        await AplicacionEnNavegador.CapturarAsync(pagina, $"documentos-{pagina.ViewportSize!.Width}-{estado}");
        Assert.True(sobrante <= 0, $"La pestaña Documentos ({estado}) se desplaza horizontalmente {sobrante} px.");
    }

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);
}
