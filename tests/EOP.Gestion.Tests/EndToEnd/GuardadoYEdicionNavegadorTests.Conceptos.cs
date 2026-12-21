using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// S3-T37 (RF-27 a RF-30): editar y eliminar conceptos desde la tabla, en el navegador.
public partial class GuardadoYEdicionNavegadorTests
{
    [FactEnNavegador]
    public async Task EditarYEliminarConceptos_RecalculaYRecienSePersisteAlGuardar()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarMaterialAsync(pagina, "Proveedor A", "5");
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Instalación", "2500", "UYU");
        await AgregarImporteAsync(pagina, TipoConcepto.AlquilerId, "Andamio", "100", "UYU");
        await AgregarMargenAsync(pagina, "10", TipoConcepto.MaterialId, TipoConcepto.ManoDeObraId);
        await Expect(Fila(pagina, "Margen")).ToContainTextAsync("UYU 300");
        await GuardarAsync(pagina);

        // Material: el modal trae la cantidad actual y no deja editar los valores históricos.
        await AbrirEdicionAsync(pagina, "Cable de cobre");
        await Expect(pagina.Locator("#Edicion_Cantidad")).ToHaveValueAsync("5");
        await Expect(pagina.Locator("#Edicion_Importe")).ToBeHiddenAsync();
        await Expect(pagina.Locator("#Edicion_Importe")).ToBeDisabledAsync();
        await AplicacionEnNavegador.CapturarAsync(pagina, "20-editar-material");
        await pagina.Locator("#Edicion_Cantidad").FillAsync("10,5");
        await AplicarEdicionAsync(pagina);
        await Expect(Fila(pagina, "Cable de cobre")).ToContainTextAsync("UYU 1050");
        await Expect(Fila(pagina, "Margen")).ToContainTextAsync("UYU 355");
        await Expect(Indicador(pagina)).ToBeVisibleAsync();

        // Importe manual.
        await AbrirEdicionAsync(pagina, "Instalación");
        await Expect(pagina.Locator("#Edicion_Descripcion")).ToHaveValueAsync("Instalación");
        await Expect(pagina.Locator("#Edicion_Moneda")).ToHaveValueAsync("UYU");
        await pagina.Locator("#Edicion_Importe").FillAsync("2950");
        await AplicarEdicionAsync(pagina);
        await Expect(Fila(pagina, "Margen")).ToContainTextAsync("UYU 400");

        // Margen: porcentaje y base.
        await AbrirEdicionAsync(pagina, "Margen");
        await Expect(pagina.Locator("#Edicion_PorcentajeMargen")).ToHaveValueAsync("10");
        await Expect(CasillaBase(pagina, TipoConcepto.MaterialId)).ToBeCheckedAsync();
        await Expect(CasillaBase(pagina, TipoConcepto.AlquilerId)).Not.ToBeCheckedAsync();
        await AplicacionEnNavegador.CapturarAsync(pagina, "21-editar-margen");
        await pagina.Locator("#Edicion_PorcentajeMargen").FillAsync("20");
        await CasillaBase(pagina, TipoConcepto.ManoDeObraId).UncheckAsync();
        await AplicarEdicionAsync(pagina);
        await Expect(Fila(pagina, "Margen")).ToContainTextAsync("UYU 210");

        // Eliminar: cancelar no cambia nada; confirmar quita la fila.
        await AbrirEliminacionAsync(pagina, "Andamio");
        await Expect(pagina.Locator("#confirmarEliminarConceptoTitulo")).ToHaveTextAsync("¿Eliminar «Andamio» del presupuesto?");
        await Expect(pagina.Locator("[data-detalle-eliminacion]")).ToHaveTextAsync("Alquiler · Subtotal: UYU 100");
        await AplicacionEnNavegador.CapturarAsync(pagina, "22-eliminar-concepto");
        await pagina.Locator("[data-cancelar-eliminacion]").ClickAsync();
        await Expect(pagina.Locator("#confirmarEliminarConcepto")).ToBeHiddenAsync();
        await Expect(Fila(pagina, "Andamio")).ToBeVisibleAsync();

        await AbrirEliminacionAsync(pagina, "Andamio");
        await ConfirmarEliminacionAsync(pagina);
        await Expect(Fila(pagina, "Andamio")).ToHaveCountAsync(0);

        // El último Material es base del margen: se impide y se explica.
        await AbrirEliminacionAsync(pagina, "Cable de cobre");
        await ConfirmarEliminacionAsync(pagina);
        await Expect(pagina.GetByText("es el último concepto de tipo Material")).ToBeVisibleAsync();
        await Expect(Fila(pagina, "Cable de cobre")).ToBeVisibleAsync();

        Assert.Equal(4, (await ConceptosGuardadosAsync(_primero)).Count);
        await GuardarAsync(pagina);

        List<ConceptoPresupuesto> guardados = await ConceptosGuardadosAsync(_primero);
        Assert.Equal(3, guardados.Count);
        Assert.Equal((10.5m, 100m), (guardados[0].Cantidad, guardados[0].PrecioUnitario));
        Assert.Equal(2950m, guardados[1].PrecioUnitario);
        Assert.Equal(20m, guardados[2].PorcentajeMargen);
    }

    [FactEnNavegador]
    public async Task EdicionRechazadaOCerradaConDatosEscritos_NoPierdeNadaSinAvisar()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.TrasladoId, "Flete", "500", "UYU");
        await AgregarImporteAsync(pagina, TipoConcepto.AlquilerId, "Andamio", "100", "USD");

        // El servidor rechaza el importe: el modal vuelve abierto con lo escrito.
        await AbrirEdicionAsync(pagina, "Flete");
        await pagina.Locator("#Edicion_Importe").FillAsync("no es un número");
        await pagina.Locator("#modalEditarConcepto button[type=submit]").ClickAsync();
        ILocator modal = pagina.Locator("#modalEditarConcepto");
        await Expect(modal.Locator(".resumen-errores")).ToContainTextAsync("Ingresá un importe válido");
        await Expect(pagina.Locator("#Edicion_Importe")).ToHaveValueAsync("no es un número");
        await Expect(pagina.Locator("#modalAgregarConcepto")).ToBeHiddenAsync();
        await EsperarQueElModalTermineDeAbrirseAsync(pagina, "#modalEditarConcepto");

        // Cerrar con datos escritos pregunta primero.
        await modal.Locator("[data-pie-modal=formulario] [data-bs-dismiss]").ClickAsync();
        await Expect(modal.GetByText("Tenés cambios escritos que todavía no aplicaste")).ToBeVisibleAsync();
        await modal.Locator("[data-volver-al-formulario]").ClickAsync();
        await Expect(pagina.Locator("#Edicion_Importe")).ToBeVisibleAsync();
        await modal.Locator("[data-pie-modal=formulario] [data-bs-dismiss]").ClickAsync();
        await modal.Locator("[data-salir-sin-agregar]").ClickAsync();
        await Expect(modal).ToBeHiddenAsync();

        // Otra fila se abre con sus propios datos y sin los errores anteriores.
        await AbrirEdicionAsync(pagina, "Andamio");
        await Expect(pagina.Locator("#Edicion_Importe")).ToHaveValueAsync("100");
        await Expect(pagina.Locator("#Edicion_Moneda")).ToHaveValueAsync("USD");
        await Expect(modal.Locator(".resumen-errores")).ToBeHiddenAsync();
        await modal.Locator("[data-pie-modal=formulario] [data-bs-dismiss]").ClickAsync();
        await Expect(modal).ToBeHiddenAsync();
        await Expect(Fila(pagina, "Flete")).ToContainTextAsync("UYU 500");
    }

    [TheoryEnNavegador]
    [InlineData("celular", 375, 812)]
    [InlineData("tablet", 768, 1024)]
    [InlineData("tablet-apaisada", 1024, 768)]
    [InlineData("computadora", 1440, 900)]
    public async Task EditarYEliminar_FuncionanEnCadaTamañoSinDesplazarLaPagina(string dispositivo, int ancho, int alto)
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Administrador, ancho: ancho, alto: alto);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarMaterialAsync(pagina, "Proveedor A", "5");
        await AgregarImporteAsync(pagina, TipoConcepto.TrasladoId, "Flete", "500", "UYU");
        await AssertSinDesplazamientoHorizontalAsync(pagina);
        await Conceptos(pagina).ScrollIntoViewIfNeededAsync();
        await AplicacionEnNavegador.CapturarAsync(pagina, $"23-{dispositivo}-tabla");

        await AbrirEdicionAsync(pagina, "Cable de cobre");
        await Expect(pagina.Locator("#modalEditarConcepto button[type=submit]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await AssertSinDesplazamientoHorizontalAsync(pagina);
        await AplicacionEnNavegador.CapturarAsync(pagina, $"24-{dispositivo}-editar");
        await pagina.Locator("#Edicion_Cantidad").FillAsync("8");
        await AplicarEdicionAsync(pagina);
        await Expect(Fila(pagina, "Cable de cobre")).ToContainTextAsync("UYU 800");

        await AbrirEliminacionAsync(pagina, "Flete");
        await Expect(pagina.Locator("#confirmarEliminarConcepto button[type=submit]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await AplicacionEnNavegador.CapturarAsync(pagina, $"25-{dispositivo}-eliminar");
        await ConfirmarEliminacionAsync(pagina);
        await Expect(Fila(pagina, "Flete")).ToHaveCountAsync(0);
        await AssertSinDesplazamientoHorizontalAsync(pagina);
    }

    // Auditoría de S3-T37: la otra pestaña pone 600, esta manda un importe inválido y después 700.
    [FactEnNavegador]
    public async Task DosPestanas_UnImporteInvalidoNoPermitePisarElCambioDeLaOtra()
    {
        var (navegador, pestana1) = await EntrarComoAsync(RolUsuario.Operador);
        await AbrirPresupuestoAsync(pestana1, _primero);
        await AgregarImporteAsync(pestana1, TipoConcepto.TrasladoId, "Flete", "500", "UYU");
        IPage pestana2 = await navegador.NewPageAsync();
        await AbrirPresupuestoAsync(pestana2, _primero);

        await AbrirEdicionAsync(pestana1, "Flete");
        await pestana1.Locator("#Edicion_Importe").FillAsync("600");
        await AplicarEdicionAsync(pestana1);

        await AbrirEdicionAsync(pestana2, "Flete");
        await pestana2.Locator("#Edicion_Importe").FillAsync("importe inválido");
        await pestana2.Locator("#modalEditarConcepto button[type=submit]").ClickAsync();
        await ExpectConflictoDePestanaAsync(pestana2, "Flete");
        await Expect(pestana2.Locator("#modalEditarConcepto")).ToBeHiddenAsync();
        await Expect(Fila(pestana2, "Flete")).ToContainTextAsync("UYU 600");

        await GuardarAsync(pestana2);
        Assert.Equal(600m, Assert.Single(await ConceptosGuardadosAsync(_primero)).PrecioUnitario);
    }

    // Auditoría de S3-T37: la columna de acciones se desplaza con la tabla y nunca tapa los importes.
    [TheoryEnNavegador]
    [InlineData(375, 812)]
    [InlineData(768, 1024)]
    [InlineData(992, 768)]
    [InlineData(1024, 768)]
    [InlineData(1366, 768)]
    [InlineData(1440, 900)]
    public async Task ColumnaDeAcciones_NoTapaLosImportesAlDesplazarLaTabla(int ancho, int alto)
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Administrador, ancho: ancho, alto: alto);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarMaterialAsync(pagina, "Proveedor A", "12345,6789");
        ILocator tabla = pagina.Locator(".table-responsive:has(> .tabla-conceptos)");
        ILocator fila = Fila(pagina, "Cable de cobre");
        await fila.EvaluateAsync("f => f.scrollIntoView({ block: 'center' })");

        foreach (double avance in new[] { 0, 0.5, 1 })
        {
            await tabla.EvaluateAsync("(t, avance) => t.scrollLeft = (t.scrollWidth - t.clientWidth) * avance", avance);
            var subtotal = (await fila.Locator("td").Nth(7).BoundingBoxAsync())!;
            var acciones = (await fila.Locator("td").Nth(8).BoundingBoxAsync())!;
            Assert.True(acciones.X >= subtotal.X + subtotal.Width - 1, $"Las acciones tapan el subtotal con {ancho} px y avance {avance}.");
            await AplicacionEnNavegador.CapturarAsync(pagina, $"26-{ancho}-columna-{avance * 100}");
        }

        await Expect(fila.GetByRole(AriaRole.Link, new() { Name = "Cambiar material" })).ToBeInViewportAsync();
        await Expect(fila.Locator("[data-editar-concepto]")).ToBeInViewportAsync();
        await Expect(fila.Locator("[data-eliminar-concepto]")).ToBeInViewportAsync();
        await AssertSinDesplazamientoHorizontalAsync(pagina);

        // Las otras tablas con la misma clase siguen con la columna fija.
        await pagina.GotoAsync("/Usuarios");
        Assert.Equal("sticky", await pagina.Locator("td.col-acciones").First.EvaluateAsync<string>("c => getComputedStyle(c).position"));
        await AbrirPresupuestoAsync(pagina, _primero);
        await AbrirModalDeConceptoAsync(pagina, TipoConcepto.MaterialId);
        Assert.Equal("sticky", await pagina.Locator("#modalAgregarConcepto td.col-acciones").First
            .EvaluateAsync<string>("c => getComputedStyle(c).position"));
    }

    // Tercera auditoría de S3-T37: con cotización 10^-28 los totales quedan no disponibles y el botón
    // de confirmación del resumen debe permanecer deshabilitado mostrando el motivo correspondiente,
    // sin impedir volver y guardar el borrador.
    [FactEnNavegador]
    public async Task ResumenConCotizacionDiezALaMenosVeintiocho_DeshabilitaConfirmacionYPermiteGuardarBorrador()
    {
        string fecha = DateOnly.FromDateTime(ZonaHorariaUruguay.ConvertirUtcALocal(DateTime.UtcNow))
            .AddDays(-1)
            .ToString("yyyy-MM-dd");
        string json = $$$"""
            {"data":[{"date":"{{{fecha}}}","series":"usd","value":0.0000000000000000000000000001}],"meta":{"indicator":"usd","source":"BCU","unit":"UYU/USD","frequency":"daily","has_more":false}}
            """;
        App.DatosUruguay.Responder = (_, _) => Task.FromResult(ProveedorDatosUruguaySimulado.Json(json));

        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Instalación", "1000", "UYU");

        await pagina.GetByRole(AriaRole.Link, new() { Name = "Continuar al resumen" }).ClickAsync();
        await Expect(pagina.GetByRole(AriaRole.Heading, new() { Name = "Resumen del presupuesto" })).ToBeVisibleAsync();

        ILocator aviso = pagina.Locator("#aviso-no-confirmable");
        ILocator botonConfirmar = pagina.GetByRole(AriaRole.Button, new() { Name = "Confirmar datos y continuar" });

        await Expect(aviso).ToBeVisibleAsync();
        await Expect(aviso).ToContainTextAsync(ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable);
        await Expect(botonConfirmar).ToBeDisabledAsync();
        await Expect(pagina.Locator("section[aria-labelledby='titulo-totales']")).ToContainTextAsync("No disponible");
        await AplicacionEnNavegador.CapturarAsync(pagina, "27-resumen-cotizacion-10e-28-bloqueado");

        await pagina.GetByRole(AriaRole.Link, new() { Name = "Volver a editar" }).ClickAsync();
        await GuardarAsync(pagina);
        Assert.Equal(1000m, Assert.Single(await ConceptosGuardadosAsync(_primero)).PrecioUnitario);
    }

    private static ILocator CasillaBase(IPage pagina, int tipoId) => pagina.Locator($"#editar-base-margen-{tipoId}");

    private static async Task AgregarMargenAsync(IPage pagina, string porcentaje, params int[] tiposBase)
    {
        await AbrirModalDeConceptoAsync(pagina, TipoConcepto.MargenId);
        await pagina.Locator("#Entrada_PorcentajeMargen").FillAsync(porcentaje);
        foreach (int tipoId in tiposBase)
        {
            await pagina.Locator($"#base-margen-{tipoId}").CheckAsync();
        }

        await pagina.Locator("#modalAgregarConcepto button[type=submit]").ClickAsync();
        await Expect(Fila(pagina, "Margen")).ToBeVisibleAsync();
    }

    private static async Task AbrirEdicionAsync(IPage pagina, string concepto)
    {
        await Fila(pagina, concepto).Locator("[data-editar-concepto]").ClickAsync();

        // El primer campo recibe el foco cuando el modal terminó de abrirse.
        await Expect(pagina.Locator("#modalEditarConcepto [data-seccion-tipo]:not(.d-none) input").First).ToBeFocusedAsync();
    }

    // Cuando el servidor devuelve la página con el modal abierto (por ejemplo, tras un error), el
    // modal se abre con animación. Mientras dura, Bootstrap ignora cualquier intento de cerrarlo:
    // un clic en «Cancelar» justo ahí no dispara el aviso de cambios escritos. En una máquina
    // lenta (la integración continua) pasaba. Por eso se espera a que termine de abrirse.
    private static async Task EsperarQueElModalTermineDeAbrirseAsync(IPage pagina, string selectorModal)
    {
        await pagina.WaitForFunctionAsync(
            @"selector => {
                const modal = document.querySelector(selector);
                return modal !== null
                    && modal.classList.contains('show')
                    && modal.getAnimations({ subtree: true }).length === 0;
            }",
            selectorModal);
    }

    private static async Task AplicarEdicionAsync(IPage pagina)
    {
        await pagina.Locator("#modalEditarConcepto button[type=submit]").ClickAsync();
        await Expect(pagina.GetByText("se modificó en el borrador")).ToBeVisibleAsync();
    }

    private static async Task AbrirEliminacionAsync(IPage pagina, string concepto)
    {
        await Fila(pagina, concepto).Locator("[data-eliminar-concepto]").ClickAsync();
        await Expect(pagina.Locator("[data-cancelar-eliminacion]")).ToBeFocusedAsync();
    }

    private static async Task ConfirmarEliminacionAsync(IPage pagina)
    {
        await pagina.Locator("#confirmarEliminarConcepto button[type=submit]").ClickAsync();
        await Expect(pagina.Locator("#confirmarEliminarConcepto")).ToBeHiddenAsync();
    }
}
