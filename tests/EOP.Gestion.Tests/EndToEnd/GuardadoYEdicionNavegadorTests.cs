using System.Text.RegularExpressions;
using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proveedores;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// S3-T27 (US-003, RF-005): recorridos de un usuario real en el navegador sobre el guardado y la edición
// de borradores. Cada prueba usa su propia base de SQL Server y la borra al terminar.
public partial class GuardadoYEdicionNavegadorTests : IAsyncLifetime
{
    private const string CodigoPrimero = "PRES-20261130-PRIMERO-0001";
    private const string CodigoSegundo = "PRES-20261130-SEGUNDO-0002";
    private const string MensajeGuardado = "El borrador se guardó correctamente.";
    private const string TextoIndicador =
        "Tenés cambios sin guardar. Tus cambios se conservan temporalmente. Guardá el borrador para conservarlos definitivamente.";

    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private AplicacionEnNavegador? _aplicacion;
    private int _primero;
    private int _segundo;
    private int _cableId;
    private int _referenciaA;
    private int _referenciaB;

    private AplicacionEnNavegador App => _aplicacion!;

    public async Task InitializeAsync()
    {
        if (RequisitosEnNavegador.MotivoParaOmitir != null)
        {
            return;
        }

        using (EopDbContext contexto = CrearContexto())
        {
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
                NombreCompleto = "Responsable inicial",
                CorreoCorporativo = "inicial-navegador@eop.com.uy",
                Rol = RolUsuario.Operador,
                Activo = true
            };
            var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };
            var proveedorA = DatosDePruebaProveedores.CrearProveedor("Proveedor A", "215521750017");
            var proveedorB = DatosDePruebaProveedores.CrearProveedor("Proveedor B", "210000000019");
            var cable = new Material { Nombre = "Cable de cobre", Unidad = UnidadMedida.Metro };
            contexto.AddRange(cliente, responsable, tipoProyecto, proveedorA, proveedorB, cable);
            await contexto.SaveChangesAsync();

            var primero = CrearPresupuesto(CodigoPrimero, 1, "Proyecto Primero", cliente.Id, tipoProyecto.Id, responsable.Id);
            var segundo = CrearPresupuesto(CodigoSegundo, 2, "Proyecto Segundo", cliente.Id, tipoProyecto.Id, responsable.Id);
            var referenciaA = CrearReferencia(cable.Id, proveedorA.Id, 100m, Moneda.UYU);
            var referenciaB = CrearReferencia(cable.Id, proveedorB.Id, 2.5m, Moneda.USD);
            contexto.AddRange(primero, segundo, referenciaA, referenciaB);
            await contexto.SaveChangesAsync();

            (_primero, _segundo, _cableId) = (primero.Id, segundo.Id, cable.Id);
            (_referenciaA, _referenciaB) = (referenciaA.Id, referenciaB.Id);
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

    // ---------- Guardar y volver ----------

    [FactEnNavegador]
    public async Task GuardarBorrador_ConservaElEstadoYLosValoresHistoricosAunqueCambieElCatalogo()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        var dialogos = DialogosNativos.Vigilar(pagina);
        await AbrirPresupuestoAsync(pagina, _primero);

        await AgregarMaterialAsync(pagina, "Proveedor A", "5");
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Instalación", "2500", "USD");

        await Expect(Indicador(pagina)).ToHaveTextAsync(TextoIndicador);
        Assert.Empty(await ConceptosGuardadosAsync(_primero));
        await AplicacionEnNavegador.CapturarAsync(pagina, "01-cambios-sin-guardar");

        await GuardarAsync(pagina);

        await Expect(Indicador(pagina)).ToHaveCountAsync(0);
        await Expect(pagina.Locator(".encabezado")).ToContainTextAsync("Borrador");
        await AplicacionEnNavegador.CapturarAsync(pagina, "02-borrador-guardado");

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Materiales.Where(m => m.Id == _cableId)
                .ExecuteUpdateAsync(c => c.SetProperty(m => m.Nombre, "Cable renombrado en catálogo"));
            await contexto.MaterialProveedores.Where(r => r.Id == _referenciaA)
                .ExecuteUpdateAsync(c => c.SetProperty(r => r.PrecioUnitario, 999m).SetProperty(r => r.Moneda, Moneda.USD));
        }

        await IrAMenuAsync(pagina, "Materiales");
        await AbrirDesdeElListadoAsync(pagina, CodigoPrimero);

        await Expect(Fila(pagina, "Cable de cobre")).ToContainTextAsync("UYU 100");
        await Expect(Fila(pagina, "Cable de cobre")).ToContainTextAsync("UYU 500");
        await Expect(Fila(pagina, "Instalación")).ToContainTextAsync("USD 2500");
        await Expect(Conceptos(pagina)).Not.ToContainTextAsync("Cable renombrado en catálogo");
        await Expect(Indicador(pagina)).ToHaveCountAsync(0);
        Assert.Empty(dialogos.Tipos);

        using EopDbContext verificacion = CrearContexto();
        Assert.Equal(EstadoPresupuesto.Borrador, (await verificacion.Presupuestos.SingleAsync(p => p.Id == _primero)).Estado);
        MaterialProveedor catalogo = await verificacion.MaterialProveedores.SingleAsync(r => r.Id == _referenciaA);
        Assert.Equal((999m, Moneda.USD), (catalogo.PrecioUnitario, catalogo.Moneda));
    }

    [FactEnNavegador]
    public async Task EditarUnBorradorGuardado_ElCambioDeProveedorRecienSePersisteAlGuardar()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarMaterialAsync(pagina, "Proveedor A", "4");
        await GuardarAsync(pagina);

        await Fila(pagina, "Cable de cobre").GetByRole(AriaRole.Link, new() { Name = "Cambiar material" }).ClickAsync();
        await pagina.GetByRole(AriaRole.Button, new() { Name = "Usar el precio de Proveedor B para Cable de cobre" }).ClickAsync();

        await Expect(Fila(pagina, "Cable de cobre")).ToContainTextAsync("USD 2,5");
        await Expect(Indicador(pagina)).ToBeVisibleAsync();
        Assert.Equal(_referenciaA, (await ConceptosGuardadosAsync(_primero)).Single().MaterialProveedorId);

        await GuardarAsync(pagina);

        ConceptoPresupuesto guardado = (await ConceptosGuardadosAsync(_primero)).Single();
        Assert.Equal(_referenciaB, guardado.MaterialProveedorId);
        Assert.Equal((2.5m, Moneda.USD, 4m), (guardado.PrecioUnitario, guardado.Moneda, guardado.Cantidad));
    }

    // ---------- Navegación libre y aislamiento ----------

    [FactEnNavegador]
    public async Task NavegarPorOtrasSecciones_NoPideDecidirYAlVolverRecuperaLosCambios()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        var dialogos = DialogosNativos.Vigilar(pagina);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Pendiente de navegación", "1500", "UYU");

        foreach (string seccion in new[] { "Materiales", "Proveedores", "Clientes", "Presupuestos" })
        {
            await IrAMenuAsync(pagina, seccion);
            await Expect(pagina.Locator(".modal.show")).ToHaveCountAsync(0);
        }

        await AbrirDesdeElListadoAsync(pagina, CodigoPrimero);

        await Expect(Fila(pagina, "Pendiente de navegación")).ToBeVisibleAsync();
        await Expect(Indicador(pagina)).ToBeVisibleAsync();
        Assert.Empty(dialogos.Tipos);
        Assert.Empty(await ConceptosGuardadosAsync(_primero));
    }

    [FactEnNavegador]
    public async Task CadaPresupuestoYCadaUsuario_ConservanSuPropioAvance()
    {
        var (_, primerUsuario) = await EntrarComoAsync(RolUsuario.Supervisor);
        await AbrirPresupuestoAsync(primerUsuario, _primero);
        await AgregarImporteAsync(primerUsuario, TipoConcepto.ManoDeObraId, "Avance del primero", "100", "UYU");
        await AbrirDesdeElListadoAsync(primerUsuario, CodigoSegundo);
        await AgregarImporteAsync(primerUsuario, TipoConcepto.TrasladoId, "Avance del segundo", "200", "USD");

        await Expect(Conceptos(primerUsuario)).Not.ToContainTextAsync("Avance del primero");
        await AbrirDesdeElListadoAsync(primerUsuario, CodigoPrimero);
        await Expect(Fila(primerUsuario, "Avance del primero")).ToBeVisibleAsync();
        await Expect(Conceptos(primerUsuario)).Not.ToContainTextAsync("Avance del segundo");

        var (_, otroUsuario) = await EntrarComoAsync(RolUsuario.Administrador);
        await AbrirPresupuestoAsync(otroUsuario, _primero);

        await Expect(otroUsuario.GetByText("Todavía no hay conceptos registrados.")).ToBeVisibleAsync();
        await Expect(Indicador(otroUsuario)).ToHaveCountAsync(0);
        await AgregarImporteAsync(otroUsuario, TipoConcepto.AlquilerId, "Avance del otro usuario", "300", "UYU");

        await primerUsuario.ReloadAsync();
        await Expect(Fila(primerUsuario, "Avance del primero")).ToBeVisibleAsync();
        await Expect(Conceptos(primerUsuario)).Not.ToContainTextAsync("Avance del otro usuario");
    }

    // ---------- Descarte voluntario ----------

    [FactEnNavegador]
    public async Task Descartar_CancelarConservaLosCambiosYConfirmarEliminaSoloLosDeEsePresupuesto()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        int descartesEnviados = 0;
        pagina.Request += (_, pedido) =>
        {
            if (pedido.Url.Contains("/DescartarCambios/"))
            {
                descartesEnviados++;
            }
        };

        await AbrirPresupuestoAsync(pagina, _segundo);
        await AgregarImporteAsync(pagina, TipoConcepto.TrasladoId, "Pendiente del segundo", "200", "UYU");
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Ya guardado", "100", "UYU");
        await GuardarAsync(pagina);
        await AgregarImporteAsync(pagina, TipoConcepto.AlquilerId, "Para descartar", "300", "UYU");

        ILocator dialogo = pagina.Locator("#confirmarDescartarCambios");
        Func<Task>[] formasDeCancelar =
        [
            () => dialogo.Locator(".modal-footer button[data-bs-dismiss]").ClickAsync(),
            () => dialogo.Locator(".btn-close").ClickAsync(),
            () => pagina.Keyboard.PressAsync("Escape")
        ];

        foreach (Func<Task> cancelar in formasDeCancelar)
        {
            await AbrirDescarteAsync(pagina);
            await cancelar();
            await Expect(dialogo).ToBeHiddenAsync();
            await Expect(Fila(pagina, "Para descartar")).ToBeVisibleAsync();
            await Expect(Indicador(pagina)).ToBeVisibleAsync();
        }

        Assert.Equal(0, descartesEnviados);

        await AbrirDescarteAsync(pagina);
        await Expect(dialogo).ToContainTextAsync($"¿Descartar los cambios sin guardar de {CodigoPrimero}?");
        await AplicacionEnNavegador.CapturarAsync(pagina, "03-confirmacion-de-descarte");
        await dialogo.Locator("button[type=submit]").ClickAsync();

        await Expect(pagina.GetByText(DescartarCambiosPresupuesto.MensajeDescartado)).ToBeVisibleAsync();
        await Expect(Fila(pagina, "Ya guardado")).ToBeVisibleAsync();
        await Expect(Conceptos(pagina)).Not.ToContainTextAsync("Para descartar");
        await Expect(Indicador(pagina)).ToHaveCountAsync(0);
        Assert.Equal(1, descartesEnviados);
        Assert.Equal(["Ya guardado"], (await ConceptosGuardadosAsync(_primero)).Select(c => c.Concepto));

        await AbrirPresupuestoAsync(pagina, _segundo);
        await Expect(Fila(pagina, "Pendiente del segundo")).ToBeVisibleAsync();
        await Expect(Indicador(pagina)).ToBeVisibleAsync();
    }

    // ---------- Fallos, conflictos y pérdida del almacenamiento temporal ----------

    [FactEnNavegador]
    public async Task FalloAlGuardar_InformaConservaLosCambiosYPermiteReintentar()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Resiste el fallo", "100", "UYU");
        await ProvocarFalloAlGuardarAsync(_primero);

        await BotonGuardar(pagina).ClickAsync();

        await Expect(pagina.GetByText("No se pudo guardar el borrador por un error inesperado.")).ToBeVisibleAsync();
        await Expect(Fila(pagina, "Resiste el fallo")).ToBeVisibleAsync();
        await Expect(Indicador(pagina)).ToBeVisibleAsync();
        await Expect(BotonGuardar(pagina)).ToBeEnabledAsync();
        await Expect(pagina.GetByText(MensajeGuardado)).ToHaveCountAsync(0);
        Assert.Empty(await ConceptosGuardadosAsync(_primero));
        await AplicacionEnNavegador.CapturarAsync(pagina, "04-fallo-al-guardar");

        await QuitarFalloAlGuardarAsync();
        await GuardarAsync(pagina);

        await Expect(Indicador(pagina)).ToHaveCountAsync(0);
        Assert.Single(await ConceptosGuardadosAsync(_primero));
    }

    [FactEnNavegador]
    public async Task PestanaDesactualizada_NoPuedeGuardarDescartarNiModificar()
    {
        var (navegador, pestanaA) = await EntrarComoAsync(RolUsuario.Supervisor);
        await AbrirPresupuestoAsync(pestanaA, _primero);
        await AgregarImporteAsync(pestanaA, TipoConcepto.ManoDeObraId, "Primer cambio", "100", "UYU");
        IPage pestanaB = await navegador.NewPageAsync();
        await AbrirPresupuestoAsync(pestanaB, _primero);

        // B guarda con una pantalla anterior al segundo cambio.
        await AgregarImporteAsync(pestanaA, TipoConcepto.AlquilerId, "Segundo cambio", "200", "UYU");
        await BotonGuardar(pestanaB).ClickAsync();
        await ExpectConflictoDePestanaAsync(pestanaB, "Primer cambio", "Segundo cambio");
        await AplicacionEnNavegador.CapturarAsync(pestanaB, "05-conflicto-entre-pestanas");
        Assert.Empty(await ConceptosGuardadosAsync(_primero));

        // A descarta con una pantalla anterior al tercer cambio.
        await AgregarImporteAsync(pestanaB, TipoConcepto.TrasladoId, "Tercer cambio", "300", "UYU");
        await AbrirDescarteAsync(pestanaA);
        await pestanaA.Locator("#confirmarDescartarCambios button[type=submit]").ClickAsync();
        await ExpectConflictoDePestanaAsync(pestanaA, "Primer cambio", "Segundo cambio", "Tercer cambio");

        // B modifica con una pantalla anterior al guardado hecho en A.
        await pestanaB.ReloadAsync();
        await GuardarAsync(pestanaA);
        await CompletarImporteAsync(pestanaB, TipoConcepto.ManoDeObraId, "No debe entrar", "400", "UYU");
        await pestanaB.Locator("#modalAgregarConcepto button[type=submit]").ClickAsync();
        await ExpectConflictoDePestanaAsync(pestanaB, "Primer cambio", "Segundo cambio", "Tercer cambio");
        await Expect(Conceptos(pestanaB)).Not.ToContainTextAsync("No debe entrar");
        await Expect(Indicador(pestanaB)).ToHaveCountAsync(0);
        Assert.Equal(3, (await ConceptosGuardadosAsync(_primero)).Count);
    }

    [FactEnNavegador]
    public async Task SesionTemporalPerdida_AlGuardarInformaYMuestraElUltimoGuardado()
    {
        var (navegador, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await AbrirPresupuestoAsync(pagina, _primero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Guardado antes", "100", "UYU");
        await GuardarAsync(pagina);
        await AgregarImporteAsync(pagina, TipoConcepto.AlquilerId, "Se pierde", "200", "UYU");

        await PerderSesionTemporalAsync(navegador);
        await BotonGuardar(pagina).ClickAsync();

        await Expect(pagina.GetByText(MensajesBorradorPresupuesto.CambiosPendientesPerdidos)).ToBeVisibleAsync();
        await Expect(Fila(pagina, "Guardado antes")).ToBeVisibleAsync();
        await Expect(Conceptos(pagina)).Not.ToContainTextAsync("Se pierde");
        await Expect(Indicador(pagina)).ToHaveCountAsync(0);
        await AplicacionEnNavegador.CapturarAsync(pagina, "06-cambios-no-recuperables-al-guardar");
    }

    [TheoryEnNavegador]
    [InlineData("desde el listado")]
    [InlineData("al recargar")]
    public async Task SesionTemporalPerdida_AlVolverAlPresupuestoInforma(string comoVuelve)
    {
        var (navegador, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        DialogosNativos.Vigilar(pagina);
        await AbrirDesdeElListadoAsync(pagina, CodigoPrimero);
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Se pierde", "100", "UYU");

        if (comoVuelve == "desde el listado")
        {
            await IrAMenuAsync(pagina, "Materiales");
            await PerderSesionTemporalAsync(navegador);
            await AbrirDesdeElListadoAsync(pagina, CodigoPrimero);
        }
        else
        {
            await PerderSesionTemporalAsync(navegador);
            await pagina.ReloadAsync();
        }

        await Expect(pagina.GetByText("Todavía no hay conceptos registrados.")).ToBeVisibleAsync();
        // Criterio US-003 "cambios temporales no disponibles": informar y mostrar lo último guardado.
        await Expect(pagina.GetByText(MensajesBorradorPresupuesto.CambiosPendientesPerdidos)).ToBeVisibleAsync();
        await AplicacionEnNavegador.CapturarAsync(pagina, $"07-aviso-al-volver-{comoVuelve.Replace(' ', '-')}");
    }

    // ---------- Permisos y pantallas ----------

    [FactEnNavegador]
    public async Task SinPermisoDeEdicion_ElPresupuestoSoloSePuedeConsultar()
    {
        var (_, operador) = await EntrarComoAsync(RolUsuario.Operador, responsable: false);
        await AbrirDesdeElListadoAsync(operador, CodigoPrimero);
        await ExpectSoloConsultaAsync(operador);
        await AplicacionEnNavegador.CapturarAsync(operador, "08-operador-no-responsable");

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Presupuestos.Where(p => p.Id == _segundo)
                .ExecuteUpdateAsync(c => c.SetProperty(p => p.Estado, EstadoPresupuesto.Aprobado));
        }

        var (_, administrador) = await EntrarComoAsync(RolUsuario.Administrador);
        await AbrirDesdeElListadoAsync(administrador, CodigoSegundo);
        await ExpectSoloConsultaAsync(administrador);
    }

    [TheoryEnNavegador]
    [InlineData("celular", 375, 812)]
    [InlineData("tablet", 768, 1024)]
    public async Task EnPantallasChicas_SePuedeEditarGuardarYDecidirAlCerrarSesion(string dispositivo, int ancho, int alto)
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor, ancho: ancho, alto: alto);
        await AbrirPresupuestoAsync(pagina, _primero);
        await Expect(pagina.Locator(".etapas [aria-current=step]")).ToContainTextAsync("Elaboración");
        await AgregarImporteAsync(pagina, TipoConcepto.ManoDeObraId, "Desde pantalla chica", "100", "UYU");

        await Expect(Indicador(pagina)).ToBeVisibleAsync();
        await AssertSinDesplazamientoHorizontalAsync(pagina);
        await AplicacionEnNavegador.CapturarAsync(pagina, $"09-{dispositivo}-cambios-sin-guardar");

        await GuardarAsync(pagina);
        await AgregarImporteAsync(pagina, TipoConcepto.AlquilerId, "Segundo cambio", "200", "UYU");
        await PedirCierreDeSesionAsync(pagina);

        ILocator dialogo = pagina.Locator("#modalCambiosPendientesCierre");
        foreach (string opcion in new[] { "Continuar editando", "Descartar cambios", "Guardar y cerrar sesión" })
        {
            await Expect(dialogo.Locator(".modal-footer").GetByRole(AriaRole.Button, new() { Name = opcion }))
                .ToBeInViewportAsync(new() { Ratio = 1 });
        }

        await AssertSinDesplazamientoHorizontalAsync(pagina);
        await AplicacionEnNavegador.CapturarAsync(pagina, $"10-{dispositivo}-cierre-de-sesion");
    }

    // ---------- Ayudas ----------

    private static Presupuesto CrearPresupuesto(
        string codigo, int correlativo, string nombre, int clienteId, int tipoId, int responsableId) => new()
    {
        Codigo = codigo,
        NumeroCorrelativo = correlativo,
        NombreProyecto = nombre,
        ClienteId = clienteId,
        TipoProyectoId = tipoId,
        PlazoVigenciaDias = 30,
        ResponsableId = responsableId,
        Estado = EstadoPresupuesto.Borrador,
        FechaCreacion = new DateTime(2026, 11, 30, 12, 0, 0)
    };

    private static MaterialProveedor CrearReferencia(int materialId, int proveedorId, decimal precio, Moneda moneda) => new()
    {
        MaterialId = materialId,
        ProveedorId = proveedorId,
        PrecioUnitario = precio,
        Moneda = moneda,
        FechaUltimaActualizacion = new DateTime(2026, 11, 1, 10, 0, 0)
    };

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    // Cada llamada abre un navegador independiente con un usuario nuevo ya autenticado.
    private async Task<(IBrowserContext Navegador, IPage Pagina)> EntrarComoAsync(
        RolUsuario rol, bool responsable = true, int ancho = 1366, int alto = 900)
    {
        var (usuarioId, objectId) = await App.CrearUsuarioAsync(rol);

        // Solo el Operador necesita ser Responsable para poder editar (RF-073).
        if (rol == RolUsuario.Operador && responsable)
        {
            using EopDbContext contexto = CrearContexto();
            await contexto.Presupuestos.ExecuteUpdateAsync(c => c.SetProperty(p => p.ResponsableId, usuarioId));
        }

        IBrowserContext navegador = await App.AbrirNavegadorAsync(objectId, ancho, alto);
        return (navegador, await App.IniciarSesionAsync(navegador));
    }

    private async Task<List<ConceptoPresupuesto>> ConceptosGuardadosAsync(int presupuestoId)
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.ConceptosPresupuesto.AsNoTracking()
            .Where(c => c.PresupuestoId == presupuestoId).OrderBy(c => c.Id).ToListAsync();
    }

    // Una restricción temporal en la base de prueba hace fallar de verdad el guardado de ese presupuesto.
    private async Task ProvocarFalloAlGuardarAsync(int presupuestoId)
    {
        using EopDbContext contexto = CrearContexto();
        string sql = "ALTER TABLE ConceptosPresupuesto WITH NOCHECK ADD CONSTRAINT CK_QA_FalloSimulado CHECK (PresupuestoId <> "
            + presupuestoId + ")";
        await contexto.Database.ExecuteSqlRawAsync(sql);
    }

    private async Task QuitarFalloAlGuardarAsync()
    {
        using EopDbContext contexto = CrearContexto();
        await contexto.Database.ExecuteSqlRawAsync("ALTER TABLE ConceptosPresupuesto DROP CONSTRAINT CK_QA_FalloSimulado");
    }

    // Equivale a que expire la sesión o se reinicie la aplicación: el usuario sigue autenticado.
    private static Task PerderSesionTemporalAsync(IBrowserContext navegador) =>
        navegador.ClearCookiesAsync(new() { Name = ".EOP.Borrador" });

    private static Task AbrirPresupuestoAsync(IPage pagina, int presupuestoId) =>
        pagina.GotoAsync($"/ConceptosPresupuesto/Index/{presupuestoId}");

    private static async Task IrAMenuAsync(IPage pagina, string seccion)
    {
        await pagina.Locator("nav[aria-label='Menú principal']").GetByRole(AriaRole.Link, new() { Name = seccion }).ClickAsync();
        await Expect(pagina).ToHaveURLAsync(new Regex($"/{seccion}$"));
    }

    private static async Task AbrirDesdeElListadoAsync(IPage pagina, string codigo)
    {
        await IrAMenuAsync(pagina, "Presupuestos");
        await pagina.GetByRole(AriaRole.Link, new() { Name = $"Abrir el presupuesto {codigo}" }).ClickAsync();
        await Expect(pagina.Locator(".breadcrumb [aria-current=page]")).ToHaveTextAsync(codigo);
    }

    private static ILocator Conceptos(IPage pagina) => pagina.Locator("section[aria-labelledby=titulo-conceptos]");

    private static ILocator Fila(IPage pagina, string texto) =>
        Conceptos(pagina).Locator("tbody tr").Filter(new() { HasText = texto });

    private static ILocator Indicador(IPage pagina) => pagina.Locator("[data-indicador-cambios-sin-guardar]");

    private static ILocator BotonGuardar(IPage pagina) => pagina.Locator("#formulario-guardar-borrador button");

    private static async Task GuardarAsync(IPage pagina)
    {
        await BotonGuardar(pagina).ClickAsync();
        await Expect(pagina.GetByText(MensajeGuardado)).ToBeVisibleAsync();
    }

    private static async Task AbrirModalDeConceptoAsync(IPage pagina, int tipoId)
    {
        await pagina.Locator("[data-bs-target='#modalAgregarConcepto']").ClickAsync();
        await Expect(pagina.Locator("#modalAgregarConcepto [data-selector-tipo]")).ToBeFocusedAsync();
        await pagina.Locator("#modalAgregarConcepto [data-selector-tipo]").SelectOptionAsync(tipoId.ToString());
    }

    private static async Task CompletarImporteAsync(IPage pagina, int tipoId, string descripcion, string importe, string moneda)
    {
        await AbrirModalDeConceptoAsync(pagina, tipoId);
        await pagina.Locator("#Entrada_Descripcion").FillAsync(descripcion);
        await pagina.Locator("#Entrada_Importe").FillAsync(importe);
        await pagina.Locator("#Entrada_Moneda").SelectOptionAsync(moneda);
    }

    private static async Task AgregarImporteAsync(IPage pagina, int tipoId, string descripcion, string importe, string moneda)
    {
        await CompletarImporteAsync(pagina, tipoId, descripcion, importe, moneda);
        await pagina.Locator("#modalAgregarConcepto button[type=submit]").ClickAsync();
        await Expect(Fila(pagina, descripcion)).ToBeVisibleAsync();
    }

    private async Task AgregarMaterialAsync(IPage pagina, string proveedor, string cantidad)
    {
        await AbrirModalDeConceptoAsync(pagina, TipoConcepto.MaterialId);
        await pagina.Locator($"#modalAgregarConcepto [data-elegir-material='{_cableId}']").ClickAsync();
        await pagina.Locator($"#modalAgregarConcepto input[type=radio][data-proveedor='{proveedor}']").CheckAsync();
        await pagina.Locator("#Entrada_Cantidad").FillAsync(cantidad);
        await pagina.Locator("#modalAgregarConcepto button[type=submit]").ClickAsync();
        await Expect(Fila(pagina, "Cable de cobre")).ToBeVisibleAsync();
    }

    private static async Task AbrirDescarteAsync(IPage pagina)
    {
        await pagina.Locator("[data-bs-target='#confirmarDescartarCambios']").ClickAsync();

        // Se espera el foco para no cancelar mientras el diálogo todavía se está abriendo.
        await Expect(pagina.Locator("#confirmarDescartarCambios")).ToBeFocusedAsync();
    }

    private static async Task ExpectConflictoDePestanaAsync(IPage pagina, params string[] conceptosConservados)
    {
        await Expect(pagina.GetByText(MensajesBorradorPresupuesto.BorradorModificadoEnOtraPestana)).ToBeVisibleAsync();
        foreach (string concepto in conceptosConservados)
        {
            await Expect(Fila(pagina, concepto)).ToBeVisibleAsync();
        }
    }

    private static async Task ExpectSoloConsultaAsync(IPage pagina)
    {
        await Expect(pagina.GetByText("Por su estado o por tus permisos, no podés modificarlo.")).ToBeVisibleAsync();
        await Expect(pagina.Locator("#formulario-guardar-borrador")).ToHaveCountAsync(0);
        await Expect(pagina.Locator("[data-bs-target='#modalAgregarConcepto']")).ToHaveCountAsync(0);
        await Expect(pagina.Locator("[data-bs-target='#confirmarDescartarCambios']")).ToHaveCountAsync(0);
    }

    private static async Task AssertSinDesplazamientoHorizontalAsync(IPage pagina)
    {
        // El contenido puede verse antes de que las hojas de estilo terminen de cargar, y la página
        // sin estilos sí desborda. Sin esta espera la prueba falla de a ratos en equipos lentos.
        await pagina.WaitForLoadStateAsync(LoadState.Load);

        Assert.True(
            await pagina.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"),
            "La pantalla se desplaza horizontalmente.");
    }

    // Anota los diálogos nativos del navegador (como la advertencia beforeunload) y los responde.
    private sealed class DialogosNativos
    {
        private readonly List<string> _tipos = [];

        public IReadOnlyList<string> Tipos => _tipos;

        // true: el usuario confirma que quiere salir; false: se queda en la página.
        public bool Aceptar { get; set; } = true;

        public static DialogosNativos Vigilar(IPage pagina)
        {
            var dialogos = new DialogosNativos();
            pagina.Dialog += async (_, dialogo) =>
            {
                dialogos._tipos.Add(dialogo.Type);
                if (dialogos.Aceptar)
                {
                    await dialogo.AcceptAsync();
                }
                else
                {
                    await dialogo.DismissAsync();
                }
            };
            return dialogos;
        }
    }
}
