using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

// S6-T01 (US-004, RF-06): el texto del relevamiento se escribe en el borrador temporal y recién
// «Guardar borrador» lo lleva a la base.
public class ActualizarRelevamientoTests
{
    private const int PresupuestoId = 3;
    private static readonly DateTime Ahora = new(2026, 12, 29, 15, 0, 0, DateTimeKind.Utc);

    private readonly RepositorioFalso _repositorio = new();
    private readonly AlmacenBorradorEnMemoria _almacen = new();
    private readonly SincronizadorBorradorPresupuesto _sincronizador = new();
    private readonly Usuario _usuario = new() { Id = 1 };

    [Fact]
    public async Task Escribir_DejaElTextoPendienteEnElBorradorSinTocarLaBase()
    {
        Assert.Null(await ActualizarAsync("Cambiar 4 luminarias del depósito."));

        BorradorPresupuestoDto borrador = BorradorDelUsuario()!;
        Assert.Equal("Cambiar 4 luminarias del depósito.", borrador.TextoRelevamiento);
        Assert.True(borrador.RelevamientoModificado);
        Assert.True(borrador.TieneCambiosPendientes);
        Assert.Equal(Ahora, borrador.FechaModificacionRelevamientoUtc);
        Assert.Equal(1, borrador.Version);
        Assert.Equal(0, _repositorio.GuardadosEnBase);
    }

    [Fact]
    public async Task Escribir_ConservaLosSaltosDeLineaYNormalizaLosDeWindows()
    {
        Assert.Null(await ActualizarAsync("Primera línea\r\nSegunda línea\r\n\r\nTercera"));

        Assert.Equal("Primera línea\nSegunda línea\n\nTercera", BorradorDelUsuario()!.TextoRelevamiento);
    }

    [Fact]
    public async Task Escribir_UnTextoLargoNoSeRecorta()
    {
        string textoLargo = new('a', 20_000);

        Assert.Null(await ActualizarAsync(textoLargo));

        Assert.Equal(textoLargo, BorradorDelUsuario()!.TextoRelevamiento);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n  ")]
    public async Task Borrar_LasObservacionesGuardadasDejaElTextoVacio(string? texto)
    {
        _repositorio.BorradorBase.TextoRelevamiento = "Texto anterior";

        Assert.Null(await ActualizarAsync(texto));

        Assert.Equal("", BorradorDelUsuario()!.TextoRelevamiento);
        Assert.True(BorradorDelUsuario()!.TieneCambiosPendientes);
    }

    [Theory]
    [InlineData("Texto guardado")]
    [InlineData("Texto guardado\r\n")]
    public async Task ElMismoTexto_NoGeneraCambiosPendientes(string texto)
    {
        _repositorio.BorradorBase.TextoRelevamiento = texto.Replace("\r\n", "\n");

        Assert.Equal("No cambiaste el texto del relevamiento.", await ActualizarAsync(texto));

        Assert.Null(BorradorDelUsuario());
    }

    [Fact]
    public async Task SinPermisoOEstadoEditable_NoCambiaNada()
    {
        _repositorio.PuedeEditar = false;

        Assert.Equal(
            "El presupuesto ya no está disponible para edición.", await ActualizarAsync("Texto"));

        Assert.Null(BorradorDelUsuario());
    }

    [Fact]
    public async Task ConCambiosPendientes_SumaUnaVersionYConservaLoAnterior()
    {
        Assert.Null(await ActualizarAsync("Primera versión"));
        BorradorPresupuestoDto primero = BorradorDelUsuario()!;

        Assert.Null(await ActualizarAsync(
            "Segunda versión",
            new ContextoEdicionBorrador(true, primero.Version, primero.HuellaEstadoBase, primero.BorradorId)));

        BorradorPresupuestoDto segundo = BorradorDelUsuario()!;
        Assert.Equal("Segunda versión", segundo.TextoRelevamiento);
        Assert.Equal(primero.BorradorId, segundo.BorradorId);
        Assert.Equal(primero.Version + 1, segundo.Version);
    }

    [Fact]
    public async Task DesdeUnaPestanaDesactualizada_NoPisaLoEscritoEnLaOtra()
    {
        Assert.Null(await ActualizarAsync("Escrito en la primera pestaña"));

        // La segunda pestaña se abrió antes: cree que no había nada pendiente.
        string? error = await ActualizarAsync(
            "Escrito en la segunda pestaña", new ContextoEdicionBorrador(false, 0, "HUELLA"));

        Assert.NotNull(error);
        Assert.Equal("Escrito en la primera pestaña", BorradorDelUsuario()!.TextoRelevamiento);
    }

    [Fact]
    public void Huella_SinTextoEsIgualALaDeSoloConceptos_YCambiaConElTexto()
    {
        string sinTexto = CalculadorHuellaBorrador.Calcular([], []);

        Assert.Equal(sinTexto, CalculadorHuellaBorrador.Calcular([], [], ""));
        Assert.Equal(sinTexto, CalculadorHuellaBorrador.Calcular([], [], null));
        Assert.NotEqual(sinTexto, CalculadorHuellaBorrador.Calcular([], [], "Observación A"));
        Assert.NotEqual(
            CalculadorHuellaBorrador.Calcular([], [], "Observación A"),
            CalculadorHuellaBorrador.Calcular([], [], "Observación B"));
    }

    // ----- Ayudas -----

    private Task<string?> ActualizarAsync(string? texto, ContextoEdicionBorrador? contexto = null) =>
        new ActualizarRelevamiento(_repositorio, _almacen, _sincronizador, new RelojFijo(Ahora))
            .EjecutarAsync(PresupuestoId, texto, _usuario, CancellationToken.None, contexto);

    private BorradorPresupuestoDto? BorradorDelUsuario() => _almacen.Obtener(PresupuestoId, _usuario.Id);

    private sealed class RepositorioFalso : IRepositorioConceptosPresupuesto
    {
        public bool PuedeEditar { get; set; } = true;
        public int GuardadosEnBase { get; private set; }

        public BorradorPresupuestoDto BorradorBase { get; } = new()
        {
            PresupuestoId = PresupuestoId,
            HuellaEstadoBase = "HUELLA"
        };

        public Task<bool> PuedeEditarEnBaseAsync(int presupuestoId, Usuario usuario, CancellationToken cancellationToken) =>
            Task.FromResult(PuedeEditar);

        public Task<BorradorPresupuestoDto?> ObtenerBorradorBaseAsync(int presupuestoId, CancellationToken cancellationToken) =>
            Task.FromResult<BorradorPresupuestoDto?>(BorradorBase.Clonar());

        public Task<string?> ObtenerHuellaPersistidaAsync(int presupuestoId, CancellationToken cancellationToken) =>
            Task.FromResult<string?>(BorradorBase.HuellaEstadoBase);

        public Task<Presupuesto?> ObtenerPresupuestoAsync(int presupuestoId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ReferenciaCatalogoPresupuestoDto?> ObtenerReferenciaCatalogoAsync(
            int referenciaId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<string?> ObtenerNombreTipoConceptoAsync(int tipoId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ResultadoPersistenciaBorrador> ConfirmarDatosSiPuedeEditarAsync(
            BorradorPresupuestoDto borrador, DatosConfirmacionPresupuesto datosConfirmacion, Usuario usuario,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ResultadoPersistenciaBorrador> GuardarBorradorSiPuedeEditarAsync(
            BorradorPresupuestoDto borrador, Usuario usuario, CancellationToken cancellationToken)
        {
            GuardadosEnBase++;
            throw new NotSupportedException();
        }
    }
}
