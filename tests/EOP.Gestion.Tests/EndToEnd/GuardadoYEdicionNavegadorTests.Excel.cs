using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// S4-T11 (US-014, RNF-20): el botón «Generar Excel» en un navegador real.
public partial class GuardadoYEdicionNavegadorTests
{
    [FactEnNavegador]
    public async Task GenerarExcel_MuestraElAvanceDescargaYSeRestableceAunqueFalle()
    {
        DateTime ayer = ZonaHorariaUruguay.ConvertirUtcALocal(DateTime.UtcNow).AddDays(-1);
        App.DatosUruguay.ConPublicacion(ayer.ToString("yyyy-MM-dd"), 40m);

        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Instalación", "2500", "UYU");
        await GuardarAsync(pagina);
        await pagina.GotoAsync($"/ConceptosPresupuesto/Resumen/{_primero}");
        await pagina.GetByRole(AriaRole.Button, new() { Name = "Confirmar datos y continuar" }).ClickAsync();

        ILocator boton = pagina.Locator("#boton-generar-excel");
        ILocator error = pagina.Locator("#error-generar-excel");
        await Expect(boton).ToHaveTextAsync("Generar Excel");

        // Frenamos el pedido para poder observar la generación en curso.
        const string ruta = "**/ConceptosPresupuesto/DescargarExcel/*";
        var liberar = new TaskCompletionSource();
        int pedidos = 0;
        await pagina.RouteAsync(ruta, async pedido =>
        {
            pedidos++;
            await liberar.Task;
            await pedido.ContinueAsync();
        });

        IDownload descarga = await pagina.RunAndWaitForDownloadAsync(async () =>
        {
            await boton.ClickAsync();
            await Expect(boton).ToBeDisabledAsync();
            await Expect(boton).ToHaveTextAsync("Generando Excel…");
            await Expect(boton.Locator(".spinner-border")).ToBeVisibleAsync();
            await AplicacionEnNavegador.CapturarAsync(pagina, "excel-generando");
            await boton.ClickAsync(new() { Force = true });
            liberar.SetResult();
        });

        Assert.Equal($"Presupuesto {CodigoPrimero}.xlsx", descarga.SuggestedFilename);
        Assert.Equal(1, pedidos);
        await Expect(boton).ToBeEnabledAsync();
        await Expect(boton).ToHaveTextAsync("Generar Excel");

        await pagina.UnrouteAsync(ruta);
        await pagina.RouteAsync(ruta, pedido => pedido.FulfillAsync(new()
        {
            Status = 500,
            ContentType = "text/plain; charset=utf-8",
            Body = "Falla simulada."
        }));
        await boton.ClickAsync();

        await Expect(error).ToHaveTextAsync("Falla simulada.");
        await Expect(boton).ToBeEnabledAsync();
        await AplicacionEnNavegador.CapturarAsync(pagina, "excel-error");

        await pagina.UnrouteAsync(ruta);
        await pagina.RunAndWaitForDownloadAsync(() => boton.ClickAsync());
        await Expect(error).ToBeHiddenAsync();
    }
}
