using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// Avisos de resultado como toast (sección 16 de la guía visual).
public sealed class AvisosFlotantesNavegadorTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private AplicacionEnNavegador? _aplicacion;

    public async Task InitializeAsync()
    {
        if (RequisitosEnNavegador.MotivoParaOmitir != null)
        {
            return;
        }

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.MigrateAsync();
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

    [TheoryEnNavegador]
    [InlineData(1366, 900)]
    [InlineData(375, 812)]
    public async Task AvisoDeExito_FlotaArribaAlCentroYSeCierraSolo(int ancho, int alto)
    {
        IPage pagina = await EntrarComoAdministradorAsync(ancho, alto);
        await pagina.GotoAsync("/Usuarios/Registrar");
        await pagina.FillAsync("#NombreCompleto", "Ana Prueba");
        await pagina.FillAsync("#CorreoCorporativo", "ana.prueba@eop.com.uy");
        await pagina.SelectOptionAsync("#Rol", "Operador");
        await pagina.ClickAsync("#boton-registrar-usuario");

        ILocator aviso = pagina.Locator(".avisos-flotantes .mensaje-exito");
        await Expect(aviso).ToContainTextAsync("El usuario se registró correctamente.");
        await Expect(pagina.Locator(".avisos-flotantes")).ToHaveCSSAsync("position", "fixed");
        await AplicacionEnNavegador.CapturarAsync(pagina, $"toast-exito-{ancho}");

        var caja = (await aviso.BoundingBoxAsync())!;
        Assert.InRange(caja.X + caja.Width / 2, ancho / 2f - 10, ancho / 2f + 10);
        Assert.InRange(caja.Y, 0, 100);
        Assert.True(caja.X >= 0 && caja.X + caja.Width <= ancho, "El aviso se sale de la pantalla.");

        await Expect(aviso).ToBeHiddenAsync(new() { Timeout = 10_000 });
    }

    [TheoryEnNavegador]
    [InlineData(1366, 900)]
    [InlineData(375, 812)]
    public async Task AvisoDeError_QuedaHastaQueElUsuarioLoCierra(int ancho, int alto)
    {
        // Es el único Administrador, así que el servidor rechaza que se inactive.
        IPage pagina = await EntrarComoAdministradorAsync(ancho, alto);
        await pagina.GotoAsync("/Usuarios");
        await pagina.GetByRole(AriaRole.Button, new() { Name = "Inactivar", Exact = true }).ClickAsync();
        await pagina.GetByRole(AriaRole.Button, new() { Name = "Inactivar usuario" }).ClickAsync();

        ILocator aviso = pagina.Locator(".avisos-flotantes .mensaje-error");
        await Expect(aviso).ToContainTextAsync("último Administrador activo");
        await AplicacionEnNavegador.CapturarAsync(pagina, $"toast-error-{ancho}");

        // Pasado el tiempo en que se cierra el de éxito, este sigue ahí.
        await pagina.WaitForTimeoutAsync(6_000);
        await Expect(aviso).ToBeVisibleAsync();

        await aviso.GetByRole(AriaRole.Button, new() { Name = "Cerrar mensaje" }).ClickAsync();
        await Expect(aviso).ToBeHiddenAsync();
    }

    private async Task<IPage> EntrarComoAdministradorAsync(int ancho, int alto)
    {
        var (_, objectId) = await _aplicacion!.CrearUsuarioAsync(RolUsuario.Administrador);
        IBrowserContext navegador = await _aplicacion.AbrirNavegadorAsync(objectId, ancho, alto);

        return await _aplicacion.IniciarSesionAsync(navegador);
    }

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);
}
