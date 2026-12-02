using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

// S3-T23 (US-013, RF-29, RF-31): caso de uso «Confirmar datos y continuar».
//
// Datos de base, con una cotización de 40 UYU/USD:
//   Mano de obra UYU 1000 + Alquiler USD 100  →  total UYU 5000, total USD 125.
public class ConfirmarDatosPresupuestoTests
{
    private const int PresupuestoId = 10;
    private const string HuellaBase = "HUELLA-BASE";
    private const string BorradorId = "borrador-1";

    private static readonly DateOnly FechaPublicacion = new(2026, 11, 30);
    private static readonly DateTime Ahora = new(2026, 12, 1, 15, 30, 0, DateTimeKind.Utc);
    private static readonly CotizacionVistaDto CotizacionVista = new(40m, FechaPublicacion);

    private readonly RepositorioFalso _repositorio = new();
    private readonly AlmacenBorradorEnMemoria _almacen = new();
    private readonly SincronizadorBorradorPresupuesto _sincronizador = new();
    private readonly ServicioCotizacionesFalso _cotizaciones = new();
    private readonly Usuario _usuario = new() { Id = 1, Activo = true, Rol = RolUsuario.Operador };

    [Fact]
    public async Task SinCambiosPendientes_ConfirmaConLosTotalesCalculadosEnElServidor()
    {
        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(SinPendientes());

        Assert.Equal(ResultadoConfirmarDatos.Confirmado, resultado.Estado);
        Assert.Null(resultado.MensajeError);

        DatosConfirmacionPresupuesto datos = Assert.Single(_repositorio.Confirmaciones).Datos;
        Assert.Equal(new DatosConfirmacionPresupuesto(5000m, 125m, 40m, FechaPublicacion, Ahora), datos);
        Assert.Equal(1, _cotizaciones.CantidadConsultas);

        // Como no había cambios, no se registra un «guardado desde otra pestaña».
        Assert.False(_almacen.CoincideConUltimoGuardadoEnSesion(PresupuestoId, _usuario.Id, "HUELLA-NUEVA"));
    }

    [Fact]
    public async Task ConCambiosPendientes_LosIncluyeYLimpiaElBorradorDespuesDeGuardar()
    {
        _almacen.Guardar(PresupuestoId, _usuario.Id, BorradorConUnTrasladoNuevo());

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(ConPendientes());

        Assert.Equal(ResultadoConfirmarDatos.Confirmado, resultado.Estado);

        var confirmacion = Assert.Single(_repositorio.Confirmaciones);
        Assert.Equal(5500m, confirmacion.Datos.TotalUYU);
        Assert.Equal(137.50m, confirmacion.Datos.TotalUSD);
        Assert.Equal(3, confirmacion.Borrador.Conceptos.Count);

        Assert.Null(_almacen.Obtener(PresupuestoId, _usuario.Id));
        Assert.False(_almacen.QuedoMarcaDeCambiosPendientes(PresupuestoId, _usuario.Id));
        Assert.True(_almacen.CoincideConUltimoGuardadoEnSesion(PresupuestoId, _usuario.Id, "HUELLA-NUEVA"));
        Assert.Equal(1, _almacen.CantidadConfirmaciones);
        Assert.Equal(0, _sincronizador.CantidadBloqueosActivos);
    }

    [Fact]
    public async Task SinPermisoParaEditar_NoConfirmaNiConsultaLaCotizacion()
    {
        _repositorio.PuedeEditar = false;

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(SinPendientes());

        Assert.Equal(ResultadoConfirmarDatos.EdicionNoPermitida, resultado.Estado);
        Assert.Empty(_repositorio.Confirmaciones);
        Assert.Equal(0, _cotizaciones.CantidadConsultas);
    }

    [Fact]
    public async Task SiOtraPestanaCambioElBorrador_NoConfirmaYConservaLosCambios()
    {
        BorradorPresupuestoDto borrador = BorradorConUnTrasladoNuevo();
        borrador.Version = 2;
        _almacen.Guardar(PresupuestoId, _usuario.Id, borrador);

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(ConPendientes());

        Assert.Equal(ResultadoConfirmarDatos.BorradorNoVigente, resultado.Estado);
        Assert.Equal(MensajesBorradorPresupuesto.BorradorModificadoEnOtraPestana, resultado.MensajeError);
        ComprobarQueNoSeConfirmoYQuedanLosPendientes();
    }

    [Fact]
    public async Task SiLosCambiosPendientesSePerdieron_NoConfirmaLoGuardadoComoSiNada()
    {
        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(ConPendientes());

        Assert.Equal(ResultadoConfirmarDatos.BorradorNoVigente, resultado.Estado);
        Assert.Equal(MensajesBorradorPresupuesto.CambiosPendientesPerdidos, resultado.MensajeError);
        Assert.Empty(_repositorio.Confirmaciones);
    }

    [Fact]
    public async Task SiLoGuardadoCambioDesdeQueSeAbrioElResumen_NoConfirma()
    {
        _repositorio.HuellaPersistida = "HUELLA-DE-OTRO-USUARIO";

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(SinPendientes());

        Assert.Equal(ResultadoConfirmarDatos.BorradorNoVigente, resultado.Estado);
        Assert.Equal(MensajesBorradorPresupuesto.PresupuestoModificadoSinPendientes, resultado.MensajeError);
        Assert.Empty(_repositorio.Confirmaciones);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SinCambiosPendientesYSinHuella_NoConfirma(string? huella)
    {
        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(
            new ContextoEdicionBorrador(false, 0, huella, null));

        Assert.Equal(ResultadoConfirmarDatos.ConflictoConcurrencia, resultado.Estado);
        Assert.Empty(_repositorio.Confirmaciones);
    }

    [Fact]
    public async Task ConDatosTecnicosInvalidos_NoConfirmaYConservaLosCambios()
    {
        BorradorPresupuestoDto borrador = BorradorConUnTrasladoNuevo();
        // Once decimales: no entran en la columna de SQL Server, que admite diez.
        borrador.Conceptos[2].PrecioUnitario = 0.12345678901m;
        _almacen.Guardar(PresupuestoId, _usuario.Id, borrador);

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(ConPendientes());

        Assert.Equal(ResultadoConfirmarDatos.DatosInvalidos, resultado.Estado);
        Assert.False(string.IsNullOrWhiteSpace(resultado.MensajeError));
        ComprobarQueNoSeConfirmoYQuedanLosPendientes();
    }

    [Fact]
    public async Task SinConceptos_NoConfirma()
    {
        _repositorio.ConceptosGuardados.Clear();

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(SinPendientes());

        Assert.Equal(ResultadoConfirmarDatos.DatosInvalidos, resultado.Estado);
        Assert.Equal(ValidadorConfirmacionPresupuesto.MensajeSinConceptos, resultado.MensajeError);
        Assert.Empty(_repositorio.Confirmaciones);
        Assert.Equal(0, _cotizaciones.CantidadConsultas);
    }

    [Fact]
    public async Task ConUnConceptoIncompleto_NoConfirma()
    {
        // Una fila como la que deja el análisis del relevamiento: todavía sin material.
        _repositorio.ConceptosGuardados.Add(new ConceptoBorradorDto
        {
            Id = 3,
            TipoConceptoId = TipoConcepto.MaterialId,
            ConceptoDetectado = "caño de agua",
            Cantidad = 3m
        });

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(SinPendientes());

        Assert.Equal(ResultadoConfirmarDatos.DatosInvalidos, resultado.Estado);
        Assert.Contains("Hay 1 concepto sin importe completo.", resultado.MensajeError);
        Assert.Empty(_repositorio.Confirmaciones);
    }

    [Theory]
    [InlineData("sin publicaciones")]
    [InlineData("servicio caído")]
    [InlineData("valor cero")]
    public async Task SinUnaCotizacionValida_NoConfirmaYConservaLosCambios(string situacion)
    {
        if (situacion == "sin publicaciones")
        {
            _cotizaciones.Valor = null;
        }
        else if (situacion == "servicio caído")
        {
            _cotizaciones.SimularFalla = true;
        }
        else
        {
            _cotizaciones.Valor = 0m;
        }

        _almacen.Guardar(PresupuestoId, _usuario.Id, BorradorConUnTrasladoNuevo());

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(ConPendientes());

        Assert.Equal(ResultadoConfirmarDatos.CotizacionNoDisponible, resultado.Estado);
        Assert.Equal(ConfirmarDatosPresupuesto.MensajeSinCotizacion, resultado.MensajeError);
        ComprobarQueNoSeConfirmoYQuedanLosPendientes();

        // La falta de cotización no impide guardar el borrador (RF-05, RF-29).
        var guardar = new GuardarBorradorPresupuesto(_repositorio, _almacen, _sincronizador);
        ResultadoAccionGuardarBorrador guardado = await guardar.EjecutarAsync(
            PresupuestoId, ConPendientes(), _usuario, CancellationToken.None);

        Assert.True(guardado.GuardadoCorrectamente);
        Assert.Equal(1, _repositorio.LlamadasGuardar);
    }

    [Theory]
    [InlineData(39.9, "2026-11-30")]
    [InlineData(40.0, "2026-11-29")]
    [InlineData(null, null)]
    public async Task SiLaCotizacionNoEsLaQueSeVioEnPantalla_NoConfirma(double? valorVisto, string? fechaVista)
    {
        CotizacionVistaDto? vista = null;
        if (valorVisto.HasValue)
        {
            vista = new CotizacionVistaDto((decimal)valorVisto.Value, DateOnly.Parse(fechaVista!));
        }

        _almacen.Guardar(PresupuestoId, _usuario.Id, BorradorConUnTrasladoNuevo());
        var casoDeUso = CrearCasoDeUso();

        ResultadoAccionConfirmarDatos resultado = await casoDeUso.EjecutarAsync(
            PresupuestoId, ConPendientes(), vista, _usuario, CancellationToken.None);

        Assert.Equal(ResultadoConfirmarDatos.CotizacionModificada, resultado.Estado);
        Assert.Equal(ConfirmarDatosPresupuesto.MensajeCotizacionModificada, resultado.MensajeError);
        ComprobarQueNoSeConfirmoYQuedanLosPendientes();
    }

    [Theory]
    [InlineData(ResultadoGuardarBorrador.EdicionNoPermitida, ResultadoConfirmarDatos.EdicionNoPermitida)]
    [InlineData(ResultadoGuardarBorrador.ConflictoConcurrencia, ResultadoConfirmarDatos.ConflictoConcurrencia)]
    [InlineData(ResultadoGuardarBorrador.ReferenciaInexistente, ResultadoConfirmarDatos.DatosInvalidos)]
    [InlineData(ResultadoGuardarBorrador.ReferenciaDuplicada, ResultadoConfirmarDatos.DatosInvalidos)]
    [InlineData(ResultadoGuardarBorrador.DatosInvalidos, ResultadoConfirmarDatos.DatosInvalidos)]
    public async Task SiElRepositorioRechazaLaEscritura_InformaYConservaLosCambios(
        ResultadoGuardarBorrador rechazo, ResultadoConfirmarDatos esperado)
    {
        _repositorio.ResultadoConfirmacion = rechazo;
        _almacen.Guardar(PresupuestoId, _usuario.Id, BorradorConUnTrasladoNuevo());

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(ConPendientes());

        Assert.Equal(esperado, resultado.Estado);
        Assert.False(string.IsNullOrWhiteSpace(resultado.MensajeError));
        Assert.True(_almacen.TieneCambiosPendientes(PresupuestoId, _usuario.Id));
    }

    [Fact]
    public async Task SiFallaLaBase_ConservaLosCambiosPendientesYLiberaElBloqueo()
    {
        _repositorio.ExcepcionAlConfirmar = new InvalidOperationException("Error simulado de base de datos.");
        _almacen.Guardar(PresupuestoId, _usuario.Id, BorradorConUnTrasladoNuevo());

        await Assert.ThrowsAsync<InvalidOperationException>(() => ConfirmarAsync(ConPendientes()));

        Assert.True(_almacen.TieneCambiosPendientes(PresupuestoId, _usuario.Id));
        Assert.Equal(0, _sincronizador.CantidadBloqueosActivos);
    }

    // ----- Monedas y cotización (S3-T30) -----

    // Aunque ningún concepto esté en dólares, el total en USD sale de convertir los pesos: la
    // confirmación guarda siempre los dos totales y la cotización con la que se calcularon.
    [Theory]
    [InlineData(Moneda.UYU, 1000, 25)]
    [InlineData(Moneda.USD, 4000, 100)]
    public async Task ConConceptosEnUnaSolaMoneda_ConfirmaAmbosTotalesConvertidos(
        Moneda monedaQueSeConserva, int totalUyuEsperado, int totalUsdEsperado)
    {
        _repositorio.ConceptosGuardados.RemoveAll(concepto => concepto.Moneda != monedaQueSeConserva);

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(SinPendientes());

        Assert.Equal(ResultadoConfirmarDatos.Confirmado, resultado.Estado);
        Assert.Equal(
            new DatosConfirmacionPresupuesto(totalUyuEsperado, totalUsdEsperado, 40m, FechaPublicacion, Ahora),
            Assert.Single(_repositorio.Confirmaciones).Datos);
    }

    // US-013: sin cotización válida no se confirma, tampoco cuando todos los importes están en pesos.
    [Fact]
    public async Task ConConceptosSoloEnPesos_SinCotizacionValida_NoConfirma()
    {
        _repositorio.ConceptosGuardados.RemoveAll(concepto => concepto.Moneda == Moneda.USD);
        _cotizaciones.Valor = null;

        ResultadoAccionConfirmarDatos resultado = await ConfirmarAsync(SinPendientes());

        Assert.Equal(ResultadoConfirmarDatos.CotizacionNoDisponible, resultado.Estado);
        Assert.Equal(ConfirmarDatosPresupuesto.MensajeSinCotizacion, resultado.MensajeError);
        Assert.Empty(_repositorio.Confirmaciones);
    }

    // ----- Reglas de validación para confirmar -----

    [Fact]
    public void Validador_AceptaUnPresupuestoCompletoConMargen()
    {
        var filas = new List<FilaConceptoDto>
        {
            Fila(1, TipoConcepto.ManoDeObraId, 1000m, Moneda.UYU),
            Margen(10m, TipoConcepto.ManoDeObraId)
        };

        Assert.Null(ValidadorConfirmacionPresupuesto.ObtenerError(filas));
    }

    [Fact]
    public void Validador_CuentaTodosLosConceptosAlQueLesFaltaUnDato()
    {
        var filas = new List<FilaConceptoDto>
        {
            Fila(1, TipoConcepto.ManoDeObraId, 1000m, Moneda.UYU),
            // Material sin cantidad: no tiene subtotal.
            Fila(2, TipoConcepto.MaterialId, 5m, Moneda.USD),
            // Importe sin moneda.
            Fila(3, TipoConcepto.AlquilerId, 100m, null),
            // Sin precio.
            Fila(4, TipoConcepto.TrasladoId, null, Moneda.UYU)
        };

        Assert.Equal(3, ValidadorConfirmacionPresupuesto.ContarConceptosSinImporte(filas));
        Assert.Equal(
            "Hay 3 conceptos sin importe completo. Completalos antes de confirmar.",
            ValidadorConfirmacionPresupuesto.ObtenerError(filas));
    }

    [Theory]
    [InlineData(null, TipoConcepto.ManoDeObraId, "porcentaje de margen")]
    [InlineData(-1.0, TipoConcepto.ManoDeObraId, "El porcentaje debe estar entre")]
    [InlineData(10.0, 0, "al menos un tipo de concepto")]
    [InlineData(10.0, TipoConcepto.AlquilerId, "presentes en el presupuesto")]
    public void Validador_RechazaUnMargenSinDatosValidos(double? porcentaje, int tipoBase, string fragmento)
    {
        decimal? porcentajeMargen = null;
        if (porcentaje.HasValue)
        {
            porcentajeMargen = (decimal)porcentaje.Value;
        }

        int[] tiposBase = [];
        if (tipoBase != 0)
        {
            tiposBase = [tipoBase];
        }

        var filas = new List<FilaConceptoDto>
        {
            Fila(1, TipoConcepto.ManoDeObraId, 1000m, Moneda.UYU),
            Margen(porcentajeMargen, tiposBase)
        };

        Assert.Contains(fragmento, ValidadorConfirmacionPresupuesto.ObtenerError(filas));
    }

    // ----- Datos confirmados en la entidad -----

    [Fact]
    public void ConfirmarDatosEconomicos_GuardaLosCincoValoresSinCambiarElEstado()
    {
        var presupuesto = new Presupuesto { Estado = EstadoPresupuesto.SolicitudDeModificacionDelCliente };
        Assert.False(presupuesto.TieneDatosConfirmados);

        presupuesto.ConfirmarDatosEconomicos(5000m, 125m, 40m, FechaPublicacion, Ahora);

        Assert.True(presupuesto.TieneDatosConfirmados);
        Assert.Equal(5000m, presupuesto.TotalUYUConfirmado);
        Assert.Equal(125m, presupuesto.TotalUSDConfirmado);
        Assert.Equal(40m, presupuesto.CotizacionConfirmada);
        Assert.Equal(FechaPublicacion, presupuesto.FechaCotizacionConfirmada);
        Assert.Equal(Ahora, presupuesto.FechaConfirmacion);
        Assert.False(presupuesto.ConfirmacionDesactualizada);
        Assert.Equal(EstadoPresupuesto.SolicitudDeModificacionDelCliente, presupuesto.Estado);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-40)]
    public void ConfirmarDatosEconomicos_RechazaUnaCotizacionNoPositivaSinGuardarNada(int cotizacion)
    {
        var presupuesto = new Presupuesto();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            presupuesto.ConfirmarDatosEconomicos(5000m, 125m, cotizacion, FechaPublicacion, Ahora));

        Assert.False(presupuesto.TieneDatosConfirmados);
        Assert.Null(presupuesto.TotalUYUConfirmado);
    }

    [Fact]
    public void MarcarConfirmacionDesactualizada_SoloAplicaSiYaSeHabiaConfirmado()
    {
        var presupuesto = new Presupuesto();

        presupuesto.MarcarConfirmacionDesactualizada();
        Assert.False(presupuesto.ConfirmacionDesactualizada);

        presupuesto.ConfirmarDatosEconomicos(5000m, 125m, 40m, FechaPublicacion, Ahora);
        presupuesto.MarcarConfirmacionDesactualizada();

        // Se marca, pero los valores confirmados se conservan.
        Assert.True(presupuesto.ConfirmacionDesactualizada);
        Assert.Equal(5000m, presupuesto.TotalUYUConfirmado);

        presupuesto.ConfirmarDatosEconomicos(5500m, 137.50m, 40m, FechaPublicacion, Ahora.AddHours(1));
        Assert.False(presupuesto.ConfirmacionDesactualizada);
        Assert.Equal(Ahora.AddHours(1), presupuesto.FechaConfirmacion);
    }

    private ConfirmarDatosPresupuesto CrearCasoDeUso() =>
        new(
            _repositorio,
            _almacen,
            _sincronizador,
            new CalcularTotalesPresupuesto(_cotizaciones, new CalcularMargenPresupuesto(_cotizaciones)),
            new RelojFijo(Ahora));

    private Task<ResultadoAccionConfirmarDatos> ConfirmarAsync(ContextoEdicionBorrador contexto) =>
        CrearCasoDeUso().EjecutarAsync(PresupuestoId, contexto, CotizacionVista, _usuario, CancellationToken.None);

    private static ContextoEdicionBorrador SinPendientes() => new(false, 0, HuellaBase, null);

    private static ContextoEdicionBorrador ConPendientes() => new(true, 1, HuellaBase, BorradorId);

    private void ComprobarQueNoSeConfirmoYQuedanLosPendientes()
    {
        Assert.Empty(_repositorio.Confirmaciones);
        Assert.True(_almacen.TieneCambiosPendientes(PresupuestoId, _usuario.Id));
        Assert.Equal(0, _sincronizador.CantidadBloqueosActivos);
    }

    private BorradorPresupuestoDto BorradorConUnTrasladoNuevo()
    {
        List<ConceptoBorradorDto> conceptos = _repositorio.ConceptosGuardados.ToList();
        conceptos.Add(new ConceptoBorradorDto
        {
            Id = -1,
            TipoConceptoId = TipoConcepto.TrasladoId,
            TipoNombre = "Traslado",
            Concepto = "Flete",
            PrecioUnitario = 500m,
            Moneda = Moneda.UYU,
            EsNuevo = true
        });

        return new BorradorPresupuestoDto
        {
            PresupuestoId = PresupuestoId,
            BorradorId = BorradorId,
            HuellaEstadoBase = HuellaBase,
            Version = 1,
            Conceptos = conceptos
        };
    }

    private static FilaConceptoDto Fila(int id, int tipoId, decimal? precio, Moneda? moneda) =>
        new(id, tipoId, "Tipo", null, "Concepto", null, null, null, null, null, precio, moneda);

    private static FilaConceptoDto Margen(decimal? porcentaje, params int[] tiposBase) =>
        new(99, TipoConcepto.MargenId, "Margen", null, "Margen", null, null, null, null, null, null, null)
        {
            PorcentajeMargen = porcentaje,
            TiposBaseMargen = tiposBase.ToList()
        };

    private sealed class ServicioCotizacionesFalso : IServicioCotizaciones
    {
        public decimal? Valor { get; set; } = 40m;
        public bool SimularFalla { get; set; }
        public int CantidadConsultas { get; private set; }

        public Task<CotizacionUsd?> ObtenerCotizacionVigenteAsync(CancellationToken cancellationToken = default)
        {
            CantidadConsultas++;

            if (SimularFalla)
            {
                throw new CotizacionNoDisponibleException(MotivoCotizacionNoDisponible.FallaDeConexion, null);
            }

            if (!Valor.HasValue)
            {
                return Task.FromResult<CotizacionUsd?>(null);
            }

            return Task.FromResult<CotizacionUsd?>(
                new CotizacionUsd(Valor.Value, FechaPublicacion, new DateOnly(2026, 12, 1)));
        }

        public Task<CotizacionUsd?> ObtenerCotizacionHistoricaAsync(
            DateOnly fecha, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class RepositorioFalso : IRepositorioConceptosPresupuesto
    {
        public bool PuedeEditar { get; set; } = true;
        public string HuellaPersistida { get; set; } = HuellaBase;
        public ResultadoGuardarBorrador ResultadoConfirmacion { get; set; } = ResultadoGuardarBorrador.Guardado;
        public Exception? ExcepcionAlConfirmar { get; set; }
        public int LlamadasGuardar { get; private set; }

        public List<(BorradorPresupuestoDto Borrador, DatosConfirmacionPresupuesto Datos)> Confirmaciones { get; } = [];

        public List<ConceptoBorradorDto> ConceptosGuardados { get; } =
        [
            new ConceptoBorradorDto
            {
                Id = 1,
                TipoConceptoId = TipoConcepto.ManoDeObraId,
                TipoNombre = "Mano de obra",
                Concepto = "Instalación",
                PrecioUnitario = 1000m,
                Moneda = Moneda.UYU
            },
            new ConceptoBorradorDto
            {
                Id = 2,
                TipoConceptoId = TipoConcepto.AlquilerId,
                TipoNombre = "Alquiler",
                Concepto = "Andamio",
                PrecioUnitario = 100m,
                Moneda = Moneda.USD
            }
        ];

        public Task<Presupuesto?> ObtenerPresupuestoAsync(int presupuestoId, CancellationToken cancellationToken) =>
            Task.FromResult<Presupuesto?>(new Presupuesto { Id = presupuestoId });

        public Task<bool> PuedeEditarEnBaseAsync(int presupuestoId, Usuario usuario, CancellationToken cancellationToken) =>
            Task.FromResult(PuedeEditar);

        public Task<BorradorPresupuestoDto?> ObtenerBorradorBaseAsync(int presupuestoId, CancellationToken cancellationToken) =>
            Task.FromResult<BorradorPresupuestoDto?>(new BorradorPresupuestoDto
            {
                PresupuestoId = presupuestoId,
                HuellaEstadoBase = HuellaPersistida,
                Conceptos = ConceptosGuardados.ToList()
            });

        public Task<string?> ObtenerHuellaPersistidaAsync(int presupuestoId, CancellationToken cancellationToken) =>
            Task.FromResult<string?>(HuellaPersistida);

        public Task<ReferenciaCatalogoPresupuestoDto?> ObtenerReferenciaCatalogoAsync(int referenciaId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<string?> ObtenerNombreTipoConceptoAsync(int tipoId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ResultadoPersistenciaBorrador> GuardarBorradorSiPuedeEditarAsync(
            BorradorPresupuestoDto borrador, Usuario usuario, CancellationToken cancellationToken)
        {
            LlamadasGuardar++;
            return Task.FromResult(new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.Guardado, "HUELLA-NUEVA"));
        }

        public Task<ResultadoPersistenciaBorrador> ConfirmarDatosSiPuedeEditarAsync(
            BorradorPresupuestoDto borrador, DatosConfirmacionPresupuesto datosConfirmacion, Usuario usuario,
            CancellationToken cancellationToken)
        {
            if (ExcepcionAlConfirmar != null)
            {
                throw ExcepcionAlConfirmar;
            }

            if (ResultadoConfirmacion != ResultadoGuardarBorrador.Guardado)
            {
                return Task.FromResult(new ResultadoPersistenciaBorrador(ResultadoConfirmacion));
            }

            Confirmaciones.Add((borrador, datosConfirmacion));
            return Task.FromResult(new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.Guardado, "HUELLA-NUEVA"));
        }
    }
}
