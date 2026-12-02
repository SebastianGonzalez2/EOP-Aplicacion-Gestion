using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

// S3-T37 (RF-27, RF-28, RF-30): EditarConcepto, EditarMargen y EliminarConcepto sobre el borrador pendiente.
public class EdicionConceptosPresupuestoTests
{
    private const int PresupuestoId = 3;
    private const int CableId = 1;
    private const int ManoDeObraId = 2;
    private const int AlquilerId = 3;
    private const int MargenId = 4;
    private const string NoDisponible = "El presupuesto ya no está disponible para edición.";

    private readonly RepositorioFalso _repositorio = new();
    private readonly AlmacenBorradorEnMemoria _almacen = new();
    private readonly SincronizadorBorradorPresupuesto _sincronizador = new();
    private readonly Usuario _usuario = new() { Id = 1 };

    // ----- Editar materiales -----

    [Fact]
    public async Task Material_CambiaLaCantidadYConservaReferenciaYValoresHistoricos()
    {
        Assert.Null(await EditarAsync(CableId, new(Cantidad: 12.5m, null, null, null)));

        ConceptoBorradorDto fila = FilaPendiente(CableId);
        Assert.Equal(12.5m, fila.Cantidad);
        Assert.True(fila.FueModificado);
        AssertValoresHistoricosDelCable(fila);
        Assert.Equal("cable detectado", fila.ConceptoDetectado);
        Assert.Equal(0, _repositorio.ConsultasAlCatalogo);
        Assert.Equal(0, _repositorio.GuardadosEnBase);
    }

    [Fact]
    public async Task Material_IgnoraDescripcionImporteYMonedaEnviados()
    {
        Assert.Null(await EditarAsync(CableId, new(Cantidad: 7m, "Otro nombre", 1m, Moneda.UYU)));

        AssertValoresHistoricosDelCable(FilaPendiente(CableId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.00000000001")]
    [InlineData("1000000000000000000")]
    public async Task Material_CantidadInvalida_SeRechazaSinCambiarElBorrador(string? cantidad)
    {
        decimal? valor = cantidad == null ? null : decimal.Parse(cantidad, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Contains("cantidad", await EditarAsync(CableId, new(valor, null, null, null)));
        Assert.Null(_almacen.Obtener(PresupuestoId, _usuario.Id));
    }

    // ----- Editar conceptos con importe manual -----

    [Theory]
    [InlineData(TipoConcepto.ManoDeObraId)]
    [InlineData(TipoConcepto.AlquilerId)]
    [InlineData(TipoConcepto.TrasladoId)]
    [InlineData(TipoConcepto.CostosIndirectosId)]
    public async Task ImporteManual_CambiaDescripcionImporteYMonedaSinCambiarElTipo(int tipoId)
    {
        _repositorio.Fila(ManoDeObraId).TipoConceptoId = tipoId;

        Assert.Null(await EditarAsync(ManoDeObraId, new(Cantidad: 99m, "  Nueva cuadrilla ", 2000.125m, Moneda.USD)));

        ConceptoBorradorDto fila = FilaPendiente(ManoDeObraId);
        Assert.Equal((tipoId, "Nueva cuadrilla", 2000.125m, Moneda.USD),
            (fila.TipoConceptoId, fila.Concepto, fila.PrecioUnitario, fila.Moneda));
        Assert.Null(fila.Cantidad);
        Assert.True(fila.FueModificado);
    }

    [Fact]
    public async Task ImporteManual_LaDescripcionEsOpcional()
    {
        Assert.Null(await EditarAsync(ManoDeObraId, new(null, "   ", 1000m, Moneda.UYU)));

        Assert.Null(FilaPendiente(ManoDeObraId).Concepto);
    }

    [Theory]
    [InlineData(null, Moneda.UYU, "Ingresá el importe")]
    [InlineData(10.0, null, "Seleccioná USD o UYU")]
    [InlineData(10.0, (Moneda)7, "Seleccioná USD o UYU")]
    public async Task ImporteManual_DatosInvalidos_SeRechazan(double? importe, Moneda? moneda, string mensaje)
    {
        Assert.Contains(mensaje, await EditarAsync(ManoDeObraId, new(null, "Cuadrilla", (decimal?)importe, moneda)));
        Assert.Null(_almacen.Obtener(PresupuestoId, _usuario.Id));
    }

    [Fact]
    public async Task ImporteManual_DescripcionDeMasiadoLargaOConDemasiadosDecimales_SeRechaza()
    {
        Assert.Contains("200 caracteres", await EditarAsync(ManoDeObraId, new(null, new string('a', 201), 10m, Moneda.UYU)));
        Assert.Contains("10 decimales", await EditarAsync(ManoDeObraId, new(null, "Cuadrilla", 0.00000000001m, Moneda.UYU)));
        Assert.Null(_almacen.Obtener(PresupuestoId, _usuario.Id));
    }

    [Fact]
    public async Task EdicionSinCambios_SeInformaYNoDejaCambiosPendientes()
    {
        Assert.Contains("No cambiaste", await EditarAsync(CableId, new(10.000m, null, null, null)));
        Assert.Contains("No cambiaste", await EditarAsync(ManoDeObraId, new(null, "Cuadrilla", 1000m, Moneda.UYU)));
        Assert.Contains("No cambiaste", await EditarMargenAsync(10m, [TipoConcepto.AlquilerId, TipoConcepto.MaterialId]));
        Assert.Null(_almacen.Obtener(PresupuestoId, _usuario.Id));
    }

    [Fact]
    public async Task EditarConcepto_NoSirveParaElMargen_NiEditarMargenParaOtraFila()
    {
        Assert.Contains("su propia edición", await EditarAsync(MargenId, new(1m, "x", 1m, Moneda.UYU)));
        Assert.Contains("en el margen", await EditarMargenAsync(5m, [TipoConcepto.MaterialId], conceptoId: ManoDeObraId));
    }

    // ----- Editar el margen -----

    [Fact]
    public async Task Margen_CambiaPorcentajeYBaseEnLaMismaFila()
    {
        Assert.Null(await EditarMargenAsync(25.5m, [TipoConcepto.ManoDeObraId]));

        ConceptoBorradorDto margen = FilaPendiente(MargenId);
        Assert.Equal(25.5m, margen.PorcentajeMargen);
        Assert.Equal([TipoConcepto.ManoDeObraId], margen.TiposBaseMargen);
        Assert.True(margen.FueModificado);
        Assert.Single(_almacen.Obtener(PresupuestoId, _usuario.Id)!.Conceptos, c => c.TipoConceptoId == TipoConcepto.MargenId);
    }

    [Theory]
    [InlineData(null, new[] { TipoConcepto.MaterialId }, "Ingresá el porcentaje")]
    [InlineData(-1.0, new[] { TipoConcepto.MaterialId }, "entre 0 y")]
    [InlineData(10.12345, new[] { TipoConcepto.MaterialId }, "4 decimales")]
    [InlineData(10.0, new int[0], "al menos un tipo")]
    [InlineData(10.0, new[] { TipoConcepto.MaterialId, TipoConcepto.MaterialId }, "repetir")]
    [InlineData(10.0, new[] { TipoConcepto.MargenId }, "base de otro margen")]
    [InlineData(10.0, new[] { 99 }, "tipos de concepto válidos")]
    [InlineData(10.0, new[] { TipoConcepto.TrasladoId }, "presentes en el presupuesto")]
    public async Task Margen_DatosInvalidos_SeRechazan(double? porcentaje, int[] tiposBase, string mensaje)
    {
        Assert.Contains(mensaje, await EditarMargenAsync((decimal?)porcentaje, tiposBase));
        Assert.Null(_almacen.Obtener(PresupuestoId, _usuario.Id));
    }

    // ----- Eliminar -----

    [Fact]
    public async Task Eliminar_SinConfirmar_SeRechazaSinConsultarElRepositorio()
    {
        Assert.Contains("Confirmá", await EliminarAsync(ManoDeObraId, confirmado: false));
        Assert.Equal(0, _repositorio.ConsultasPermiso);
    }

    [Fact]
    public async Task Eliminar_FilaGuardada_QuedaPendienteHastaGuardar()
    {
        Assert.Null(await EliminarAsync(ManoDeObraId));

        BorradorPresupuestoDto borrador = _almacen.Obtener(PresupuestoId, _usuario.Id)!;
        Assert.Null(borrador.BuscarConcepto(ManoDeObraId));
        Assert.Equal([ManoDeObraId], borrador.IdsEliminados);
        Assert.True(borrador.TieneCambiosPendientes);
        Assert.Equal(3, borrador.Conceptos.Count);
        Assert.DoesNotContain(borrador.Conceptos, c => c.FueModificado || c.EsNuevo);
        Assert.Equal(0, _repositorio.GuardadosEnBase);
        Assert.Equal(0, _repositorio.ConsultasAlCatalogo);
    }

    [Fact]
    public async Task Eliminar_ElUltimoConceptoDeUnTipoBaseDelMargen_SeImpideYSeExplica()
    {
        string? error = await EliminarAsync(AlquilerId);

        Assert.Contains("último concepto de tipo Alquiler", error);
        Assert.Contains("editá el margen", error);
        Assert.Null(_almacen.Obtener(PresupuestoId, _usuario.Id));
    }

    [Fact]
    public async Task Eliminar_UnoDeVariosConceptosDelTipoBase_SePermiteYConservaLaBase()
    {
        _repositorio.BorradorBase.Conceptos.Add(new ConceptoBorradorDto
        {
            Id = 5, TipoConceptoId = TipoConcepto.AlquilerId, TipoNombre = "Alquiler", PrecioUnitario = 10m, Moneda = Moneda.UYU
        });

        Assert.Null(await EliminarAsync(AlquilerId));
        Assert.Equal([TipoConcepto.MaterialId, TipoConcepto.AlquilerId], FilaPendiente(MargenId).TiposBaseMargen);
    }

    [Fact]
    public async Task Eliminar_TrasSacarElTipoDeLaBaseOEliminarElMargen_SePermite()
    {
        Assert.Null(await EditarMargenAsync(10m, [TipoConcepto.MaterialId]));
        Assert.Null(await EliminarAsync(AlquilerId, contexto: ContextoVigente()));

        Assert.Null(await EliminarAsync(MargenId, contexto: ContextoVigente()));
        Assert.Null(await EliminarAsync(CableId, contexto: ContextoVigente()));

        BorradorPresupuestoDto borrador = _almacen.Obtener(PresupuestoId, _usuario.Id)!;
        Assert.Equal([AlquilerId, MargenId, CableId], borrador.IdsEliminados);
        Assert.Equal(4, borrador.Version);
        Assert.Null(ValidadorBorradorPresupuesto.ValidarBorrador(borrador));
    }

    [Fact]
    public async Task Eliminar_TodasLasFilas_DejaElBorradorVacioYPendiente()
    {
        foreach (int id in new[] { MargenId, CableId, ManoDeObraId, AlquilerId })
        {
            Assert.Null(await EliminarAsync(id, contexto: ContextoVigente()));
        }

        BorradorPresupuestoDto borrador = _almacen.Obtener(PresupuestoId, _usuario.Id)!;
        Assert.Empty(borrador.Conceptos);
        Assert.True(borrador.TieneCambiosPendientes);
    }

    [Fact]
    public async Task Eliminar_LaUnicaFilaNueva_NoDejaCambiosPendientesYLaOtraPestanaSabeQueSeDescartaron()
    {
        BorradorPresupuestoDto borrador = _repositorio.BorradorBase.Clonar();
        borrador.BorradorId = "borrador-1";
        borrador.Conceptos.Add(new ConceptoBorradorDto
        {
            Id = -1, TipoConceptoId = TipoConcepto.TrasladoId, TipoNombre = "Traslado", PrecioUnitario = 5m, Moneda = Moneda.UYU, EsNuevo = true
        });
        _almacen.Guardar(PresupuestoId, _usuario.Id, borrador);
        ContextoEdicionBorrador contexto = ContextoVigente();

        Assert.Null(await EliminarAsync(-1, contexto: contexto));
        Assert.Null(_almacen.Obtener(PresupuestoId, _usuario.Id));
        Assert.False(_almacen.QuedoMarcaDeCambiosPendientes(PresupuestoId, _usuario.Id));

        Assert.Equal(MensajesBorradorPresupuesto.CambiosDescartadosEnOtraPestana, await EliminarAsync(-1, contexto: contexto));
    }

    [Fact]
    public async Task EditarUnaFilaNueva_LaSigueTratandoComoNueva()
    {
        BorradorPresupuestoDto borrador = _repositorio.BorradorBase.Clonar();
        borrador.BorradorId = "borrador-1";
        borrador.Conceptos.Add(new ConceptoBorradorDto
        {
            Id = -1, TipoConceptoId = TipoConcepto.TrasladoId, TipoNombre = "Traslado", PrecioUnitario = 5m, Moneda = Moneda.UYU, EsNuevo = true
        });
        _almacen.Guardar(PresupuestoId, _usuario.Id, borrador);

        Assert.Null(await EditarAsync(-1, new(null, "Flete", 80m, Moneda.USD), ContextoVigente()));

        ConceptoBorradorDto fila = FilaPendiente(-1);
        Assert.Equal((true, false, 80m), (fila.EsNuevo, fila.FueModificado, fila.PrecioUnitario));
        Assert.Equal(2, _almacen.Obtener(PresupuestoId, _usuario.Id)!.Version);
    }

    // ----- Permisos, filas inexistentes y conflictos -----

    [Fact]
    public async Task SinPermiso_LasTresOperacionesSeRechazan()
    {
        _repositorio.PuedeEditar = false;

        await AssertLasTresOperacionesAsync(NoDisponible);
    }

    [Fact]
    public async Task FilaInexistente_LasTresOperacionesSeRechazan()
    {
        Assert.Contains("ya no existe", await EditarAsync(77, new(1m, null, 1m, Moneda.UYU)));
        Assert.Contains("ya no existe", await EditarMargenAsync(5m, [TipoConcepto.MaterialId], conceptoId: 77));
        Assert.Contains("ya no existe", await EliminarAsync(77));
    }

    [Fact]
    public async Task PantallaConVersionVieja_LasTresOperacionesSeRechazanSinPisarElBorrador()
    {
        Assert.Null(await EditarAsync(CableId, new(20m, null, null, null)));
        ContextoEdicionBorrador vigente = ContextoVigente();
        var vieja = vigente with { VersionBorradorEsperada = vigente.VersionBorradorEsperada - 1 };

        await AssertLasTresOperacionesAsync(MensajesBorradorPresupuesto.BorradorModificadoEnOtraPestana, vieja);
        Assert.Equal(20m, FilaPendiente(CableId).Cantidad);
    }

    [Fact]
    public async Task OtroUsuarioGuardoMientrasTanto_LasTresOperacionesSeRechazan()
    {
        var contexto = new ContextoEdicionBorrador(false, 0, "HUELLA-VIEJA");

        await AssertLasTresOperacionesAsync(MensajesBorradorPresupuesto.PresupuestoModificadoSinPendientes, contexto);
    }

    [Fact]
    public async Task CambiosPendientesPerdidos_LasTresOperacionesLoInforman()
    {
        var contexto = new ContextoEdicionBorrador(true, 2, "HUELLA", "borrador-perdido");

        await AssertLasTresOperacionesAsync(MensajesBorradorPresupuesto.CambiosPendientesPerdidos, contexto);
    }

    [Fact]
    public async Task LosCambiosSeAislanPorUsuarioYPresupuesto()
    {
        Assert.Null(await EliminarAsync(ManoDeObraId));

        Assert.Null(_almacen.Obtener(PresupuestoId, usuarioId: 2));
        Assert.Null(_almacen.Obtener(presupuestoId: 4, _usuario.Id));
    }

    // ----- Reglas del borrador completo -----

    [Fact]
    public async Task Clonar_CopiaLasEliminacionesSinCompartirLaLista()
    {
        Assert.Null(await EliminarAsync(ManoDeObraId));
        BorradorPresupuestoDto original = _almacen.Obtener(PresupuestoId, _usuario.Id)!;
        BorradorPresupuestoDto copia = original.Clonar();

        copia.IdsEliminados.Clear();

        Assert.Equal([ManoDeObraId], original.IdsEliminados);
        Assert.False(copia.TieneCambiosPendientes);
    }

    [Fact]
    public void ValidarBorrador_RechazaUnaFilaEliminadaQueSigueEnLaTabla()
    {
        BorradorPresupuestoDto borrador = _repositorio.BorradorBase.Clonar();
        borrador.IdsEliminados.Add(ManoDeObraId);

        Assert.Contains("fila eliminada", ValidadorBorradorPresupuesto.ValidarBorrador(borrador));
    }

    [Fact]
    public void ValidarBorrador_RechazaEliminacionQueDejaAlMargenSinUnTipoDeSuBase()
    {
        BorradorPresupuestoDto borrador = _repositorio.BorradorBase.Clonar();
        borrador.Conceptos.RemoveAll(c => c.Id == AlquilerId);
        borrador.IdsEliminados.Add(AlquilerId);

        Assert.Contains("presentes en el presupuesto", ValidadorBorradorPresupuesto.ValidarBorrador(borrador));
    }

    // ----- Ayudas -----

    private Task<string?> EditarAsync(int conceptoId, DatosEdicionConceptoDto datos, ContextoEdicionBorrador? contexto = null) =>
        new EditarConcepto(_repositorio, _almacen, _sincronizador, VerificadorImportesDePrueba.Crear())
            .EjecutarAsync(PresupuestoId, conceptoId, datos, _usuario, CancellationToken.None, contexto);

    private Task<string?> EditarMargenAsync(
        decimal? porcentaje, int[] tiposBase, int conceptoId = MargenId, ContextoEdicionBorrador? contexto = null) =>
        new EditarMargen(_repositorio, _almacen, _sincronizador, VerificadorImportesDePrueba.Crear())
            .EjecutarAsync(PresupuestoId, conceptoId, porcentaje, tiposBase, _usuario, CancellationToken.None, contexto);

    private Task<string?> EliminarAsync(int conceptoId, bool confirmado = true, ContextoEdicionBorrador? contexto = null) =>
        new EliminarConcepto(_repositorio, _almacen, _sincronizador, VerificadorImportesDePrueba.Crear())
            .EjecutarAsync(PresupuestoId, conceptoId, confirmado, _usuario, CancellationToken.None, contexto);

    private async Task AssertLasTresOperacionesAsync(string mensaje, ContextoEdicionBorrador? contexto = null)
    {
        Assert.Equal(mensaje, await EditarAsync(CableId, new(5m, null, null, null), contexto));
        Assert.Equal(mensaje, await EditarMargenAsync(5m, [TipoConcepto.MaterialId], contexto: contexto));
        Assert.Equal(mensaje, await EliminarAsync(ManoDeObraId, contexto: contexto));
    }

    private ConceptoBorradorDto FilaPendiente(int id) =>
        _almacen.Obtener(PresupuestoId, _usuario.Id)!.BuscarConcepto(id)!;

    private ContextoEdicionBorrador ContextoVigente()
    {
        BorradorPresupuestoDto? borrador = _almacen.Obtener(PresupuestoId, _usuario.Id);
        return borrador == null
            ? new ContextoEdicionBorrador(false, 0, "HUELLA")
            : new ContextoEdicionBorrador(true, borrador.Version, borrador.HuellaEstadoBase, borrador.BorradorId);
    }

    private static void AssertValoresHistoricosDelCable(ConceptoBorradorDto fila) =>
        Assert.Equal(
            ("Cable de cobre", 20, 7, UnidadMedida.Metro, 2.5m, Moneda.USD),
            (fila.Concepto, fila.MaterialId, fila.MaterialProveedorId, fila.Unidad, fila.PrecioUnitario, fila.Moneda));

    private sealed class RepositorioFalso : IRepositorioConceptosPresupuesto
    {
        public bool PuedeEditar { get; set; } = true;
        public int ConsultasPermiso { get; private set; }
        public int ConsultasAlCatalogo { get; private set; }
        public int GuardadosEnBase { get; private set; }

        public BorradorPresupuestoDto BorradorBase { get; } = new()
        {
            PresupuestoId = PresupuestoId,
            HuellaEstadoBase = "HUELLA",
            Conceptos =
            [
                new ConceptoBorradorDto
                {
                    Id = CableId, TipoConceptoId = TipoConcepto.MaterialId, TipoNombre = "Material",
                    ConceptoDetectado = "cable detectado", Concepto = "Cable de cobre",
                    MaterialId = 20, MaterialProveedorId = 7, ProveedorNombre = "Proveedor A",
                    Cantidad = 10m, Unidad = UnidadMedida.Metro, PrecioUnitario = 2.5m, Moneda = Moneda.USD
                },
                new ConceptoBorradorDto
                {
                    Id = ManoDeObraId, TipoConceptoId = TipoConcepto.ManoDeObraId, TipoNombre = "Mano de obra",
                    Concepto = "Cuadrilla", PrecioUnitario = 1000m, Moneda = Moneda.UYU
                },
                new ConceptoBorradorDto
                {
                    Id = AlquilerId, TipoConceptoId = TipoConcepto.AlquilerId, TipoNombre = "Alquiler",
                    Concepto = "Andamio", PrecioUnitario = 100m, Moneda = Moneda.USD
                },
                new ConceptoBorradorDto
                {
                    Id = MargenId, TipoConceptoId = TipoConcepto.MargenId, TipoNombre = "Margen",
                    PorcentajeMargen = 10m, TiposBaseMargen = [TipoConcepto.MaterialId, TipoConcepto.AlquilerId]
                }
            ]
        };

        public ConceptoBorradorDto Fila(int id) => BorradorBase.BuscarConcepto(id)!;

        public Task<Presupuesto?> ObtenerPresupuestoAsync(int presupuestoId, CancellationToken cancellationToken) =>
            Task.FromResult<Presupuesto?>(new Presupuesto { Id = presupuestoId });

        public Task<bool> PuedeEditarEnBaseAsync(int presupuestoId, Usuario usuario, CancellationToken cancellationToken)
        {
            ConsultasPermiso++;
            return Task.FromResult(PuedeEditar);
        }

        public Task<BorradorPresupuestoDto?> ObtenerBorradorBaseAsync(int presupuestoId, CancellationToken cancellationToken) =>
            Task.FromResult<BorradorPresupuestoDto?>(BorradorBase.Clonar());

        public Task<string?> ObtenerHuellaPersistidaAsync(int presupuestoId, CancellationToken cancellationToken) =>
            Task.FromResult<string?>(BorradorBase.HuellaEstadoBase);

        public Task<ReferenciaCatalogoPresupuestoDto?> ObtenerReferenciaCatalogoAsync(int referenciaId, CancellationToken cancellationToken)
        {
            ConsultasAlCatalogo++;
            return Task.FromResult<ReferenciaCatalogoPresupuestoDto?>(null);
        }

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
            return Task.FromResult(new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.Guardado, "NUEVA"));
        }
    }
}
