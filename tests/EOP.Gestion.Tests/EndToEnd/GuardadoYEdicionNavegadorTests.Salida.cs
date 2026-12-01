using System.Text.RegularExpressions;
using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// S3-T27 (US-003, US-042, RF-005, RF-069): cierre de sesión con cambios pendientes, advertencia nativa
// del navegador, datos escritos sin agregar e indicadores de procesamiento (RNF-20).
public partial class GuardadoYEdicionNavegadorTests
{
    private const string TituloDatosSinAgregar = "Tenés datos escritos que todavía no agregaste";

    // ---------- Cierre de sesión ----------

    [FactEnNavegador]
    public async Task CerrarSesion_ListaLosPresupuestosYContinuarEditandoNoCambiaNada()
    {
        var pagina = await EntrarConDosPresupuestosPendientesAsync();
        var dialogos = DialogosNativos.Vigilar(pagina);
        await IrAMenuAsync(pagina, "Materiales");
        ILocator dialogo = pagina.Locator("#modalCambiosPendientesCierre");

        await PedirCierreDeSesionAsync(pagina);
        foreach (string texto in new[] { CodigoPrimero, "Proyecto Primero", CodigoSegundo, "Proyecto Segundo" })
        {
            await Expect(dialogo.Locator("[data-paso=decision]")).ToContainTextAsync(texto);
        }

        await AplicacionEnNavegador.CapturarAsync(pagina, "11-advertencia-de-cierre");
        await Pie(dialogo, "Continuar editando").ClickAsync();
        await Expect(dialogo).ToBeHiddenAsync();

        await PedirCierreDeSesionAsync(pagina);
        await dialogo.Locator("[data-paso=decision] .btn-close").ClickAsync();
        await Expect(dialogo).ToBeHiddenAsync();
        await Expect(pagina).ToHaveURLAsync(new Regex("/Materiales$"));

        await PedirCierreDeSesionAsync(pagina);
        await dialogo.GetByRole(AriaRole.Link, new() { Name = CodigoSegundo }).ClickAsync();

        await Expect(Fila(pagina, "Pendiente dos")).ToBeVisibleAsync();
        await Expect(Indicador(pagina)).ToBeVisibleAsync();
        Assert.Empty(dialogos.Tipos);
        Assert.Empty(await ConceptosGuardadosAsync(_primero));
        Assert.Empty(await ConceptosGuardadosAsync(_segundo));
    }

    [FactEnNavegador]
    public async Task CerrarSesion_Guardando_GuardaTodoYRecienEntoncesCierra()
    {
        var pagina = await EntrarConDosPresupuestosPendientesAsync();
        var dialogos = DialogosNativos.Vigilar(pagina);

        await PedirCierreDeSesionAsync(pagina);
        await Pie(pagina.Locator("#modalCambiosPendientesCierre"), "Guardar y cerrar sesión").ClickAsync();

        await ExpectSesionCerradaAsync(pagina);
        Assert.Single(await ConceptosGuardadosAsync(_primero));
        Assert.Single(await ConceptosGuardadosAsync(_segundo));

        // Al volver a entrar están los datos guardados y, sin pendientes, el cierre es el normal.
        await pagina.GotoAsync("/");
        await Expect(pagina.Locator(".usuario-boton")).ToBeVisibleAsync();
        await AbrirDesdeElListadoAsync(pagina, CodigoPrimero);
        await Expect(Fila(pagina, "Pendiente uno")).ToBeVisibleAsync();
        await Expect(Indicador(pagina)).ToHaveCountAsync(0);
        await Expect(pagina.Locator("#modalCambiosPendientesCierre")).ToHaveCountAsync(0);

        await PedirCierreDeSesionAsync(pagina);
        await ExpectSesionCerradaAsync(pagina);
        Assert.Empty(dialogos.Tipos);
    }

    [TheoryEnNavegador]
    [InlineData("presupuesto-no-editable")]
    [InlineData("error-de-base-de-datos")]
    public async Task CerrarSesion_SiUnGuardadoFalla_SigueIniciadaEInformaCadaPresupuesto(string causa)
    {
        var pagina = await EntrarConDosPresupuestosPendientesAsync();
        if (causa == "error-de-base-de-datos")
        {
            await ProvocarFalloAlGuardarAsync(_segundo);
        }
        else
        {
            using var contexto = CrearContexto();
            await contexto.Presupuestos.Where(p => p.Id == _segundo)
                .ExecuteUpdateAsync(c => c.SetProperty(p => p.Estado, EstadoPresupuesto.Aprobado));
        }

        await PedirCierreDeSesionAsync(pagina);
        await Pie(pagina.Locator("#modalCambiosPendientesCierre"), "Guardar y cerrar sesión").ClickAsync();

        // La sesión sigue abierta, lo que se pudo guardar queda guardado y el resto sigue pendiente.
        await Expect(pagina).ToHaveURLAsync(new Regex("/Cuenta/CambiosPendientes$"));
        await Expect(pagina.Locator(".usuario-boton")).ToBeVisibleAsync();
        await Expect(pagina.Locator("main [data-paso=decision]")).ToContainTextAsync(CodigoSegundo);
        await AplicacionEnNavegador.CapturarAsync(pagina, $"12-cierre-fallido-{causa}");
        Assert.Single(await ConceptosGuardadosAsync(_primero));
        Assert.Empty(await ConceptosGuardadosAsync(_segundo));

        // Criterio US-003 "cerrar sesión guardando": informar el resultado de cada presupuesto.
        ILocator resultados = pagina.Locator("[aria-label='Resultado por presupuesto'] tbody tr");
        await Expect(resultados.Filter(new() { HasText = CodigoPrimero }))
            .ToContainTextAsync(ResolverCambiosPendientesAlCerrarSesion.MensajeGuardado, new() { Timeout = 3_000 });
        await Expect(resultados.Filter(new() { HasText = CodigoSegundo })).ToBeVisibleAsync();

        // Desde esa misma pantalla se puede descartar lo que quedó y recién ahí se cierra.
        ILocator contenido = pagina.Locator("main");
        await contenido.GetByRole(AriaRole.Link, new() { Name = "Descartar cambios" }).ClickAsync();
        await contenido.GetByRole(AriaRole.Button, new() { Name = "Descartar y cerrar sesión" }).ClickAsync();
        await ExpectSesionCerradaAsync(pagina);
    }

    [FactEnNavegador]
    public async Task CerrarSesion_TrasUnErrorAlGuardar_PermiteReintentarYCerrar()
    {
        var pagina = await EntrarConDosPresupuestosPendientesAsync();
        await ProvocarFalloAlGuardarAsync(_segundo);

        await PedirCierreDeSesionAsync(pagina);
        await Pie(pagina.Locator("#modalCambiosPendientesCierre"), "Guardar y cerrar sesión").ClickAsync();
        await Expect(pagina).ToHaveURLAsync(new Regex("/Cuenta/CambiosPendientes$"));
        await Expect(pagina.GetByText(ResolverCambiosPendientesAlCerrarSesion.MensajeErrorInesperado)).ToBeVisibleAsync();

        await QuitarFalloAlGuardarAsync();
        await pagina.Locator("main").GetByRole(AriaRole.Button, new() { Name = "Guardar y cerrar sesión" }).ClickAsync();

        await ExpectSesionCerradaAsync(pagina);
        Assert.Single(await ConceptosGuardadosAsync(_primero));
        Assert.Single(await ConceptosGuardadosAsync(_segundo));
    }

    [FactEnNavegador]
    public async Task CerrarSesion_Descartando_ExigeConfirmarYConservaLoGuardado()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        var dialogos = DialogosNativos.Vigilar(pagina);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Ya guardado", "100", "UYU");
        await GuardarAsync(pagina);
        await AgregarImporteAsync(pagina, TipoConcepto.AlquilerId, "Para descartar", "200", "UYU");
        ILocator dialogo = pagina.Locator("#modalCambiosPendientesCierre");
        ILocator confirmacion = dialogo.Locator("[data-paso=confirmar-descarte]");

        await PedirCierreDeSesionAsync(pagina);
        await Pie(dialogo, "Descartar cambios").ClickAsync();
        await Expect(confirmacion).ToContainTextAsync("¿Descartar los cambios sin guardar de 1 presupuesto?");
        await Expect(confirmacion).ToContainTextAsync(CodigoPrimero);
        await AplicacionEnNavegador.CapturarAsync(pagina, "13-cierre-confirmar-descarte");
        await confirmacion.GetByRole(AriaRole.Button, new() { Name = "Volver" }).ClickAsync();
        await Expect(dialogo.Locator("[data-paso=decision]")).ToBeVisibleAsync();

        await Pie(dialogo, "Descartar cambios").ClickAsync();
        await confirmacion.GetByRole(AriaRole.Button, new() { Name = "Descartar y cerrar sesión" }).ClickAsync();

        await ExpectSesionCerradaAsync(pagina);
        Assert.Empty(dialogos.Tipos);
        Assert.Equal(["Ya guardado"], (await ConceptosGuardadosAsync(_primero)).Select(c => c.Concepto));

        await pagina.GotoAsync("/");
        await Expect(pagina.Locator(".usuario-boton")).ToBeVisibleAsync();
        await AbrirDesdeElListadoAsync(pagina, CodigoPrimero);
        await Expect(Fila(pagina, "Ya guardado")).ToBeVisibleAsync();
        await Expect(Conceptos(pagina)).Not.ToContainTextAsync("Para descartar");
        await Expect(Indicador(pagina)).ToHaveCountAsync(0);
    }

    [FactEnNavegador]
    public async Task CerrarSesion_SinElScriptDeAdvertencia_ElServidorPideLaDecision()
    {
        var (navegador, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        await navegador.RouteAsync("**/*cambios-pendientes*", ruta => ruta.AbortAsync());
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Protegido por el servidor", "100", "UYU");

        await PedirCierreDeSesionAsync(pagina);

        ILocator contenido = pagina.Locator("main");
        await Expect(pagina).ToHaveURLAsync(new Regex("/Cuenta/CambiosPendientes$"));
        await contenido.GetByRole(AriaRole.Link, new() { Name = "Descartar cambios" }).ClickAsync();
        await Expect(contenido.Locator("[data-paso=confirmar-descarte]")).ToBeVisibleAsync();
        await contenido.GetByRole(AriaRole.Link, new() { Name = "Volver" }).ClickAsync();
        await contenido.GetByRole(AriaRole.Link, new() { Name = "Continuar editando" }).ClickAsync();

        await Expect(pagina.Locator(".usuario-boton")).ToBeVisibleAsync();
        await AbrirDesdeElListadoAsync(pagina, CodigoPrimero);
        await Expect(Fila(pagina, "Protegido por el servidor")).ToBeVisibleAsync();
        Assert.Empty(await ConceptosGuardadosAsync(_primero));
    }

    // ---------- Advertencia nativa del navegador ----------

    [FactEnNavegador]
    public async Task CerrarRecargarOSalirConCambios_PideLaAdvertenciaNativaSinGuardarNiDescartar()
    {
        var (navegador, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        var dialogos = DialogosNativos.Vigilar(pagina);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Sobrevive", "100", "UYU");

        // Recargar y quedarse.
        dialogos.Aceptar = false;
        await InteractuarYRecargarAsync(pagina);
        await EsperarAdvertenciasAsync(dialogos, 1);
        Assert.True(await pagina.EvaluateAsync<bool>("() => window.paginaOriginal === true"));

        // Salir a un sitio externo y quedarse.
        await pagina.EvaluateAsync(
            "() => document.querySelector('main').insertAdjacentHTML('afterbegin', '<a id=\"externo\" href=\"https://externo.invalid/\">Sitio externo</a>')");
        await pagina.Locator("#externo").EvaluateAsync("enlace => setTimeout(() => enlace.click(), 0)");
        await EsperarAdvertenciasAsync(dialogos, 2);
        await Expect(pagina).ToHaveURLAsync(new Regex($"/ConceptosPresupuesto/Index/{_primero}$"));

        // Recargar y confirmar, también desde otra sección de EOP.
        dialogos.Aceptar = true;
        await IrAMenuAsync(pagina, "Materiales");
        Assert.Equal(2, dialogos.Tipos.Count);
        await InteractuarYRecargarAsync(pagina);
        await EsperarAdvertenciasAsync(dialogos, 3);
        await pagina.WaitForFunctionAsync("() => window.paginaOriginal === undefined && document.readyState === 'complete'");

        // Cerrar la pestaña.
        await pagina.Locator("h1").ClickAsync();
        await pagina.CloseAsync(new() { RunBeforeUnload = true });
        await EsperarAdvertenciasAsync(dialogos, 4);
        Assert.All(dialogos.Tipos, tipo => Assert.Equal("beforeunload", tipo));

        IPage nuevaPestana = await navegador.NewPageAsync();
        await AbrirPresupuestoAsync(nuevaPestana, _primero);
        await Expect(Fila(nuevaPestana, "Sobrevive")).ToBeVisibleAsync();
        await Expect(Indicador(nuevaPestana)).ToBeVisibleAsync();
        Assert.Empty(await ConceptosGuardadosAsync(_primero));
    }

    [FactEnNavegador]
    public async Task SinCambiosPendientes_RecargarNoPideAdvertencia()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        var dialogos = DialogosNativos.Vigilar(pagina);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Ya guardado", "100", "UYU");
        await GuardarAsync(pagina);

        await InteractuarYRecargarAsync(pagina);

        await pagina.WaitForFunctionAsync("() => window.paginaOriginal === undefined && document.readyState === 'complete'");
        Assert.Empty(dialogos.Tipos);
    }

    // ---------- Datos escritos y no agregados ----------

    [FactEnNavegador]
    public async Task DatosEscritosSinAgregar_SeAdviertenAlCerrarElDialogoYAlRecargar()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        var dialogos = DialogosNativos.Vigilar(pagina);
        dialogos.Aceptar = false;
        await AbrirPresupuestoAsync(pagina, _primero);
        ILocator modal = pagina.Locator("#modalAgregarConcepto");
        ILocator descripcion = pagina.Locator("#Entrada_Descripcion");
        ILocator confirmacion = modal.Locator("[data-paso-modal=confirmar-salida]");

        // Elegir solo el tipo no es "escribir datos": se cierra sin preguntar.
        await AbrirModalDeConceptoAsync(pagina, TipoConcepto.ManoDeObraId);
        await modal.Locator(".modal-footer").GetByRole(AriaRole.Button, new() { Name = "Cancelar" }).ClickAsync();
        await Expect(modal).ToBeHiddenAsync();

        await AbrirModalDeConceptoAsync(pagina, TipoConcepto.ManoDeObraId);
        await descripcion.FillAsync("Escrito sin agregar");
        await pagina.EvaluateAsync("() => { window.paginaOriginal = true; setTimeout(() => location.reload(), 0); }");
        await EsperarAdvertenciasAsync(dialogos, 1);
        await Expect(descripcion).ToHaveValueAsync("Escrito sin agregar");

        await modal.Locator(".modal-footer").GetByRole(AriaRole.Button, new() { Name = "Cancelar" }).ClickAsync();
        await Expect(confirmacion).ToContainTextAsync(TituloDatosSinAgregar);
        await AplicacionEnNavegador.CapturarAsync(pagina, "14-datos-escritos-sin-agregar");
        await modal.GetByRole(AriaRole.Button, new() { Name = "Volver al formulario" }).ClickAsync();
        await Expect(descripcion).ToHaveValueAsync("Escrito sin agregar");

        // Escape pregunta; un segundo Escape vuelve al formulario sin perder nada.
        await pagina.Keyboard.PressAsync("Escape");
        await Expect(confirmacion).ToBeVisibleAsync();
        await pagina.Keyboard.PressAsync("Escape");
        await Expect(confirmacion).ToBeHiddenAsync();
        await Expect(descripcion).ToHaveValueAsync("Escrito sin agregar");

        await modal.Locator(".btn-close").ClickAsync();
        await modal.GetByRole(AriaRole.Button, new() { Name = "Salir sin agregarlos" }).ClickAsync();
        await Expect(modal).ToBeHiddenAsync();

        await AbrirModalDeConceptoAsync(pagina, TipoConcepto.ManoDeObraId);
        await Expect(descripcion).ToHaveValueAsync("");
        await Expect(Indicador(pagina)).ToHaveCountAsync(0);
        Assert.Single(dialogos.Tipos);
        Assert.Empty(await ConceptosGuardadosAsync(_primero));
    }

    // ---------- Indicadores de procesamiento (RNF-20) ----------

    [TheoryEnNavegador]
    [InlineData("guardar", "Guardando…")]
    [InlineData("descartar", "Descartando…")]
    [InlineData("guardar al cerrar sesión", "Guardando…")]
    public async Task MientrasSeProcesa_ElBotonQuedaBloqueadoYNoSeEnviaDosVeces(string accion, string textoEsperado)
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "En proceso", "100", "UYU");

        int envios = 0;
        pagina.Request += (_, pedido) =>
        {
            if (pedido.Method == "POST")
            {
                Interlocked.Increment(ref envios);
            }
        };

        ILocator boton;
        if (accion == "guardar")
        {
            boton = BotonGuardar(pagina);
        }
        else if (accion == "descartar")
        {
            await AbrirDescarteAsync(pagina);
            boton = pagina.Locator("#confirmarDescartarCambios button[type=submit]");
        }
        else
        {
            await PedirCierreDeSesionAsync(pagina);
            boton = pagina.Locator("#modalCambiosPendientesCierre button[value=guardar]");
        }

        // Dos clics seguidos: el estado se lee en el mismo instante, antes de que cambie la pantalla.
        string[] estado = await boton.EvaluateAsync<string[]>("""
            b => {
                b.click();
                const estado = [String(b.disabled), b.textContent.trim(),
                    String(!b.querySelector('.spinner-border').classList.contains('d-none'))];
                b.click();
                return estado;
            }
            """);

        Assert.Equal(["true", textoEsperado, "true"], estado);

        if (accion == "guardar al cerrar sesión")
        {
            await ExpectSesionCerradaAsync(pagina);
        }
        else
        {
            await Expect(Indicador(pagina)).ToHaveCountAsync(0);
        }

        Assert.Equal(1, envios);
    }

    // ---------- Ayudas ----------

    private async Task<IPage> EntrarConDosPresupuestosPendientesAsync()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Pendiente uno", "100", "UYU");
        await AbrirPresupuestoAsync(pagina, _segundo);
        await AgregarImporteAsync(pagina, TipoConcepto.AlquilerId, "Pendiente dos", "200", "USD");
        return pagina;
    }

    private static async Task PedirCierreDeSesionAsync(IPage pagina)
    {
        await pagina.Locator(".usuario-boton").ClickAsync();
        await pagina.Locator("#formulario-cerrar-sesion button").ClickAsync();

        // Si hay diálogo, se espera a que termine de abrirse antes de usarlo.
        ILocator dialogo = pagina.Locator("#modalCambiosPendientesCierre.show");
        if (await dialogo.CountAsync() > 0)
        {
            await Expect(dialogo).ToBeFocusedAsync();
        }
    }

    private static ILocator Pie(ILocator dialogo, string boton) =>
        dialogo.Locator("[data-paso=decision] .modal-footer").GetByRole(AriaRole.Button, new() { Name = boton });

    private static async Task ExpectSesionCerradaAsync(IPage pagina)
    {
        await Expect(pagina).ToHaveURLAsync(new Regex("/Cuenta/SesionCerrada"));
        await Expect(pagina.Locator(".usuario-boton")).ToHaveCountAsync(0);
    }

    // El navegador solo muestra la advertencia nativa si el usuario interactuó antes con la página.
    private static async Task InteractuarYRecargarAsync(IPage pagina)
    {
        await pagina.Locator("h1").ClickAsync();
        await pagina.EvaluateAsync("() => { window.paginaOriginal = true; setTimeout(() => location.reload(), 0); }");
    }

    private static async Task EsperarAdvertenciasAsync(DialogosNativos dialogos, int cantidad)
    {
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (dialogos.Tipos.Count < cantidad && !limite.IsCancellationRequested)
        {
            await Task.Delay(25);
        }

        Assert.Equal(cantidad, dialogos.Tipos.Count);
    }
}
