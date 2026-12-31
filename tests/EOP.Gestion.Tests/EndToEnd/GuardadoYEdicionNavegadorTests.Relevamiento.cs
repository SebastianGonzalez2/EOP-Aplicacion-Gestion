using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// S6-T01 (US-004, RF-06): el diálogo del relevamiento en un navegador real.
public partial class GuardadoYEdicionNavegadorTests
{
    [FactEnNavegador]
    public async Task Relevamiento_SeEscribeEnElDialogoYSePersisteAlGuardarElBorrador()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await AbrirPresupuestoAsync(pagina, _primero);
        ILocator dialogo = pagina.Locator("#modalRelevamiento");
        ILocator cuadro = dialogo.GetByLabel("Observaciones del relevamiento");
        ILocator panel = pagina.GetByRole(AriaRole.Region, new() { Name = "Observaciones del relevamiento" });

        // Cerrar con texto escrito pide confirmación, y salir sin aplicarlo no cambia nada.
        await pagina.GetByRole(AriaRole.Button, new() { Name = "Editar relevamiento" }).ClickAsync();
        await Expect(cuadro).ToBeFocusedAsync();
        await cuadro.FillAsync("Texto que no se aplica");
        await dialogo.GetByRole(AriaRole.Button, new() { Name = "Cancelar" }).Last.ClickAsync();
        await dialogo.GetByRole(AriaRole.Button, new() { Name = "Salir sin aplicarlos" }).ClickAsync();
        await Expect(dialogo).ToBeHiddenAsync();
        await pagina.GetByRole(AriaRole.Button, new() { Name = "Editar relevamiento" }).ClickAsync();
        await Expect(cuadro).ToHaveValueAsync("");

        await cuadro.FillAsync("Cambiar 4 luminarias.\nRevisar el tablero.");
        await dialogo.GetByRole(AriaRole.Button, new() { Name = "Aplicar cambios" }).ClickAsync();

        await Expect(panel).ToHaveTextAsync(
            "Cambiar 4 luminarias.\nRevisar el tablero.", new() { UseInnerText = true });
        await Expect(Indicador(pagina)).ToBeVisibleAsync();
        await AplicacionEnNavegador.CapturarAsync(pagina, "relevamiento-pendiente");

        await GuardarAsync(pagina);

        await Expect(Indicador(pagina)).ToHaveCountAsync(0);
        using EopDbContext contexto = CrearContexto();
        var guardado = await contexto.Relevamientos.SingleAsync(r => r.PresupuestoId == _primero);
        Assert.Equal("Cambiar 4 luminarias.\nRevisar el tablero.", guardado.TextoActual);

        // Al volver a abrirlo sin tocar nada, cerrar no pregunta.
        await pagina.GetByRole(AriaRole.Button, new() { Name = "Editar relevamiento" }).ClickAsync();
        await Expect(cuadro).ToHaveValueAsync("Cambiar 4 luminarias.\nRevisar el tablero.");
        await pagina.Keyboard.PressAsync("Escape");
        await Expect(dialogo).ToBeHiddenAsync();
        Assert.Empty(App.ErroresDeScript);
    }
}
