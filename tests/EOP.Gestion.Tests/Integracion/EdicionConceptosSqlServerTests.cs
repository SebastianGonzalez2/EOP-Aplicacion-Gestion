using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Integraciones.DatosUruguay;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S3-T37 (RF-27 a RF-31, US-003, US-010A, US-012): editar y eliminar conceptos ya incorporados, de punta a
// punta contra SQL Server. Cubre los escenarios bloqueados CP-S3-131 (margen) y CP-S3-132 (filas).
//
// Cotización 40. Cable 10 × USD 2,5 · Cuadrilla UYU 1000 · Andamio USD 100 · Margen 10 % sobre Material y
// Mano de obra = (25 × 40 + 1000) × 10 % = UYU 200. Total UYU 6.200 y USD 155.
public partial class EdicionConceptosSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private readonly ProveedorDatosUruguaySimulado _datosUruguay = new();
    private readonly DateOnly _fechaPublicacion =
        DateOnly.FromDateTime(ZonaHorariaUruguay.ConvertirUtcALocal(DateTime.UtcNow)).AddDays(-1);

    private int _presupuestoId;
    private int _otroPresupuestoId;
    private int _filaDeOtroPresupuestoId;
    private int _materialId;
    private int _referenciaAId;
    private int _referenciaBId;
    private int _cableId;
    private int _cuadrillaId;
    private int _andamioId;
    private int _margenId;

    public async Task InitializeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync();

        var responsable = new Usuario
        {
            NombreCompleto = "Otro responsable",
            CorreoCorporativo = "otro-responsable@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        var cliente = new Cliente
        {
            Nombre = "Cliente Edición S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };
        var proveedorA = DatosDePruebaProveedores.CrearProveedor("Proveedor A", "215521750017");
        var proveedorB = DatosDePruebaProveedores.CrearProveedor("Proveedor B", "210000000019");
        var material = new Material { Nombre = "Cable de cobre", Unidad = UnidadMedida.Metro };
        contexto.AddRange(responsable, cliente, tipoProyecto, proveedorA, proveedorB, material);
        await contexto.SaveChangesAsync();

        MaterialProveedor CrearReferencia(int proveedorId, decimal precio, Moneda moneda) => new()
        {
            MaterialId = material.Id,
            ProveedorId = proveedorId,
            PrecioUnitario = precio,
            Moneda = moneda,
            FechaUltimaActualizacion = new DateTime(2026, 11, 1, 10, 0, 0)
        };

        Presupuesto CrearPresupuesto(string codigo, int correlativo) => new()
        {
            Codigo = codigo,
            NumeroCorrelativo = correlativo,
            NombreProyecto = "Proyecto Edición",
            ClienteId = cliente.Id,
            TipoProyectoId = tipoProyecto.Id,
            ResponsableId = responsable.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.Borrador,
            FechaCreacion = new DateTime(2026, 12, 1, 12, 0, 0)
        };

        var referenciaA = CrearReferencia(proveedorA.Id, 2.5m, Moneda.USD);
        var referenciaB = CrearReferencia(proveedorB.Id, 90m, Moneda.UYU);
        var presupuesto = CrearPresupuesto("PRES-20261201-EDICION-0001", 1);
        var otroPresupuesto = CrearPresupuesto("PRES-20261201-OTRO-0002", 2);
        contexto.AddRange(referenciaA, referenciaB, presupuesto, otroPresupuesto);
        await contexto.SaveChangesAsync();

        var cable = new ConceptoPresupuesto
        {
            PresupuestoId = presupuesto.Id,
            TipoConceptoId = TipoConcepto.MaterialId,
            ConceptoDetectado = "cable detectado",
            Cantidad = 10m
        };
        cable.CopiarReferencia(material, referenciaA);

        ConceptoPresupuesto CrearImporte(int presupuestoId, int tipoId, string nombre, decimal importe, Moneda moneda) => new()
        {
            PresupuestoId = presupuestoId,
            TipoConceptoId = tipoId,
            Concepto = nombre,
            PrecioUnitario = importe,
            Moneda = moneda
        };

        var cuadrilla = CrearImporte(presupuesto.Id, TipoConcepto.ManoDeObraId, "Cuadrilla", 1000m, Moneda.UYU);
        var andamio = CrearImporte(presupuesto.Id, TipoConcepto.AlquilerId, "Andamio", 100m, Moneda.USD);
        var margen = new ConceptoPresupuesto
        {
            PresupuestoId = presupuesto.Id,
            TipoConceptoId = TipoConcepto.MargenId,
            PorcentajeMargen = 10m
        };
        var filaDeOtroPresupuesto = CrearImporte(otroPresupuesto.Id, TipoConcepto.TrasladoId, "Flete ajeno", 700m, Moneda.UYU);
        contexto.AddRange(cable, cuadrilla, andamio, margen, filaDeOtroPresupuesto);
        await contexto.SaveChangesAsync();

        contexto.AddRange(
            new MargenBaseTipo { ConceptoPresupuestoId = margen.Id, TipoConceptoId = TipoConcepto.MaterialId },
            new MargenBaseTipo { ConceptoPresupuestoId = margen.Id, TipoConceptoId = TipoConcepto.ManoDeObraId });
        await contexto.SaveChangesAsync();

        (_presupuestoId, _otroPresupuestoId) = (presupuesto.Id, otroPresupuesto.Id);
        (_materialId, _referenciaAId, _referenciaBId) = (material.Id, referenciaA.Id, referenciaB.Id);
        (_cableId, _cuadrillaId, _andamioId, _margenId) = (cable.Id, cuadrilla.Id, andamio.Id, margen.Id);
        _filaDeOtroPresupuestoId = filaDeOtroPresupuesto.Id;

        _datosUruguay.ConPublicacion(_fechaPublicacion.ToString("yyyy-MM-dd"), 40m);
    }

    public async Task DisposeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.EnsureDeletedAsync();
    }

    // ----- CP-S3-131: editar el margen -----

    [FactConSqlServer]
    public async Task CpS3131_EditarPorcentajeYBaseDelMargen_RecalculaYSeRecuperaAlVolver()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        string catalogoAntes = await FotoDelCatalogoAsync();
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 200", "6.200,00", "155,00");

        // Porcentaje 10 % → 25,5 %: 2000 × 25,5 % = 510.
        await EditarMargenAsync(navegador, "25,5", TipoConcepto.MaterialId, TipoConcepto.ManoDeObraId);
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 510", "6.510,00", "162,75");

        // Base Material + Alquiler: (25 + 100) × 40 × 20 % = 1000.
        await EditarMargenAsync(navegador, "20", TipoConcepto.MaterialId, TipoConcepto.AlquilerId);
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 1000", "7.000,00", "175,00");
        Assert.Equal(10m, (await LeerFilaAsync(_margenId))!.PorcentajeMargen);

        await GuardarAsync(navegador);

        var otraSesion = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        AssertImportes(await LeerPantallaAsync(otraSesion), "UYU 1000", "7.000,00", "175,00");

        ConceptoPresupuesto margen = (await LeerFilasAsync()).Single(f => f.TipoConceptoId == TipoConcepto.MargenId);
        Assert.Equal((_margenId, 20m), (margen.Id, margen.PorcentajeMargen));
        Assert.Equal([TipoConcepto.MaterialId, TipoConcepto.AlquilerId], await LeerBaseDelMargenAsync());
        Assert.Equal(catalogoAntes, await FotoDelCatalogoAsync());
    }

    [FactConSqlServer]
    public async Task CpS3131_MargenInvalido_SeRechazaYVuelveElModalConLoEscrito()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        string conceptosAntes = await FotoDeLosConceptosAsync();

        string sinTipos = await EditarConErrorAsync(navegador, _margenId, new() { ["Edicion.PorcentajeMargen"] = "33" });
        Assert.Contains("Seleccioná al menos un tipo", sinTipos);
        Assert.Contains("value=\"33\"", sinTipos);

        string tipoAusente = await EditarConErrorAsync(navegador, _margenId, new()
        {
            ["Edicion.PorcentajeMargen"] = "33",
            ["Edicion.TiposBaseSeleccionados"] = TipoConcepto.TrasladoId.ToString()
        });
        Assert.Contains("presentes en el presupuesto", tipoAusente);

        string textoEnPorcentaje = await EditarConErrorAsync(navegador, _margenId, new()
        {
            ["Edicion.PorcentajeMargen"] = "diez",
            ["Edicion.TiposBaseSeleccionados"] = TipoConcepto.MaterialId.ToString()
        });
        Assert.Contains("Ingresá un porcentaje válido", textoEnPorcentaje);

        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
    }

    // ----- CP-S3-132: editar y eliminar filas -----

    [FactConSqlServer]
    public async Task CpS3132_EditarFilasDentroYFueraDeLaBase_RecalculaSoloLoQueCorresponde()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        // Material dentro de la base: 20 × 2,5 = USD 50 → margen (2000 + 1000) × 10 % = 300.
        await EditarAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "20" });
        string pantalla = await LeerPantallaAsync(navegador);
        Assert.Contains("USD 50 ", TextoVisible(pantalla));
        AssertImportes(pantalla, "UYU 300", "7.300,00", "182,50");

        // Mano de obra dentro de la base: 3000 → margen (2000 + 3000) × 10 % = 500.
        await EditarImporteAsync(navegador, _cuadrillaId, "Cuadrilla nueva", "3000", "UYU");
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 500", "9.500,00", "237,50");

        // Alquiler fuera de la base: el margen no cambia, el total sí.
        await EditarImporteAsync(navegador, _andamioId, "Andamio", "200", "USD");
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 500", "13.500,00", "337,50");

        // Cambiar la moneda de una fila también recalcula: UYU 200 en lugar de USD 200.
        await EditarImporteAsync(navegador, _andamioId, "Andamio", "200", "UYU");
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 500", "5.700,00", "142,50");

        // El resumen usa las mismas filas pendientes.
        string resumen = TextoVisible(await LeerPaginaAsync(
            navegador, $"/ConceptosPresupuesto/Resumen/{_presupuestoId}?esperabaCambiosPendientes=true"));
        Assert.Contains("5.700,00", resumen);

        await GuardarAsync(navegador);

        List<ConceptoPresupuesto> filas = await LeerFilasAsync();
        Assert.Equal([_cableId, _cuadrillaId, _andamioId, _margenId], filas.Select(f => f.Id));
        Assert.Equal(20m, filas[0].Cantidad);
        Assert.Equal(("Cuadrilla nueva", 3000m, Moneda.UYU), (filas[1].Concepto, filas[1].PrecioUnitario, filas[1].Moneda));
        Assert.Equal((200m, Moneda.UYU), (filas[2].PrecioUnitario, filas[2].Moneda));
    }

    [FactConSqlServer]
    public async Task CpS3132_EliminarFilasYMargen_RecalculaYNoTocaElCatalogo()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        string catalogoAntes = await FotoDelCatalogoAsync();

        // Andamio está fuera de la base: el margen sigue en 200.
        await EliminarAsync(navegador, _andamioId);
        string pantalla = await LeerPantallaAsync(navegador);
        Assert.DoesNotContain("Andamio", TextoVisible(pantalla));
        Assert.Contains("data-cambios-pendientes=\"true\"", pantalla);
        AssertImportes(pantalla, "UYU 200", "2.200,00", "55,00");
        Assert.Equal(4, (await LeerFilasAsync()).Count);

        await EliminarAsync(navegador, _margenId);
        pantalla = await LeerPantallaAsync(navegador);
        Assert.Contains("2.000,00", TextoVisible(pantalla));
        Assert.Contains("data-seccion=\"margen\">Margen", pantalla);

        await EliminarAsync(navegador, _cableId);
        Assert.Contains("1.000,00", TextoVisible(await LeerPantallaAsync(navegador)));

        await GuardarAsync(navegador);

        Assert.Equal([_cuadrillaId], (await LeerFilasAsync()).Select(f => f.Id));
        Assert.Empty(await LeerBaseDelMargenAsync());
        Assert.NotNull(await LeerFilaAsync(_filaDeOtroPresupuestoId));
        Assert.Equal(catalogoAntes, await FotoDelCatalogoAsync());
    }

    [FactConSqlServer]
    public async Task EliminarUnaFilaDeLaBase_RecalculaElMargenSiQuedanOtrasDelMismoTipo()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await AgregarImporteAsync(navegador, TipoConcepto.ManoDeObraId, "Segunda cuadrilla", "500");
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 250", "6.750,00", "168,75");

        await EliminarAsync(navegador, _cuadrillaId);

        // (1000 + 500) × 10 % = 150.
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 150", "5.650,00", "141,25");
        await GuardarAsync(navegador);
        Assert.Equal([TipoConcepto.MaterialId, TipoConcepto.ManoDeObraId], await LeerBaseDelMargenAsync());
    }

    [FactConSqlServer]
    public async Task EliminarElUltimoConceptoDeUnTipoBase_SeImpideHastaQueSeCorrijaElMargen()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        await EliminarAsync(navegador, _cuadrillaId);
        string pantalla = await LeerPantallaAsync(navegador);
        Assert.Contains("es el último concepto de tipo Mano de obra y el margen lo usa como base", pantalla);
        Assert.Contains("data-cambios-pendientes=\"false\"", pantalla);
        AssertImportes(pantalla, "UYU 200", "6.200,00", "155,00");

        await EditarMargenAsync(navegador, "10", TipoConcepto.MaterialId);
        await EliminarAsync(navegador, _cuadrillaId);
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 100", "5.100,00", "127,50");

        await GuardarAsync(navegador);
        Assert.Null(await LeerFilaAsync(_cuadrillaId));
        Assert.Equal([TipoConcepto.MaterialId], await LeerBaseDelMargenAsync());
    }

    [FactConSqlServer]
    public async Task EliminarTodo_GuardaElPresupuestoVacioYNoPermiteConfirmarlo()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        foreach (int id in new[] { _margenId, _cableId, _cuadrillaId, _andamioId })
        {
            await EliminarAsync(navegador, id);
        }

        Assert.Contains("Todavía no hay conceptos registrados.", await LeerPantallaAsync(navegador));
        await GuardarAsync(navegador);
        Assert.Empty(await LeerFilasAsync());

        // El servidor es el que impide confirmar un presupuesto sin conceptos.
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        await navegador.PostAsync($"/ConceptosPresupuesto/ConfirmarDatos/{_presupuestoId}", campos);
        Assert.Contains(
            ValidadorConfirmacionPresupuesto.MensajeSinConceptos,
            await LeerPaginaAsync(navegador, $"/ConceptosPresupuesto/Resumen/{_presupuestoId}"));
        Assert.Equal((null, false), await LeerConfirmacionAsync());
    }

    [FactConSqlServer]
    public async Task EditarCantidad_ConservaLosValoresHistoricosAunqueCambieElCatalogo()
    {
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Materiales.Where(m => m.Id == _materialId)
                .ExecuteUpdateAsync(c => c.SetProperty(m => m.Nombre, "Cable renombrado").SetProperty(m => m.Unidad, UnidadMedida.Litro));
            await contexto.MaterialProveedores.Where(r => r.Id == _referenciaAId)
                .ExecuteUpdateAsync(c => c.SetProperty(r => r.PrecioUnitario, 999m).SetProperty(r => r.Moneda, Moneda.UYU));
        }

        string catalogoAntes = await FotoDelCatalogoAsync();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        // Los valores históricos no se pueden pisar aunque se manden en el formulario.
        await EditarAsync(navegador, _cableId, new()
        {
            ["Edicion.Cantidad"] = "4,25",
            ["Edicion.Descripcion"] = "Nombre inventado",
            ["Edicion.Importe"] = "1",
            ["Edicion.Moneda"] = "UYU"
        });
        await GuardarAsync(navegador);

        ConceptoPresupuesto cable = (await LeerFilaAsync(_cableId))!;
        Assert.Equal(
            (4.25m, "Cable de cobre", UnidadMedida.Metro, 2.5m, Moneda.USD, _materialId, _referenciaAId, "cable detectado"),
            (cable.Cantidad, cable.Concepto, cable.Unidad, cable.PrecioUnitario, cable.Moneda, cable.MaterialId,
                cable.MaterialProveedorId, cable.ConceptoDetectado));
        Assert.Equal(catalogoAntes, await FotoDelCatalogoAsync());
    }

    [FactConSqlServer]
    public async Task DatosInvalidosDeUnaFila_SeRechazanYVuelveElModalConLoEscrito()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        string conceptosAntes = await FotoDeLosConceptosAsync();

        Assert.Contains("Ingresá una cantidad mayor que cero.",
            await EditarConErrorAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "0" }));
        Assert.Contains("Ingresá una cantidad válida",
            await EditarConErrorAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "muchos" }));

        string importe = await EditarConErrorAsync(navegador, _cuadrillaId, new()
        {
            ["Edicion.Descripcion"] = "Descripción conservada",
            ["Edicion.Importe"] = "1.000,50",
            ["Edicion.Moneda"] = "UYU"
        });
        Assert.Contains("Ingresá un importe válido", importe);
        Assert.Contains("value=\"Descripción conservada\"", importe);

        Assert.Contains("Seleccioná USD o UYU.", await EditarConErrorAsync(navegador, _cuadrillaId, new()
        {
            ["Edicion.Descripcion"] = "Cuadrilla",
            ["Edicion.Importe"] = "10"
        }));
        Assert.Contains("No cambiaste ningún dato",
            await EditarConErrorAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "10,00" }));

        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
        Assert.Contains("data-cambios-pendientes=\"false\"", await LeerPantallaAsync(navegador));
    }

    // ----- Borrador: descartar, filas nuevas y varias operaciones en un mismo guardado -----

    [FactConSqlServer]
    public async Task DescartarCambios_RecuperaLoEliminadoYLoEditado()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        string conceptosAntes = await FotoDeLosConceptosAsync();
        await EliminarAsync(navegador, _andamioId);
        await EditarAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "99" });

        string aviso = await LeerPaginaAsync(navegador, "/Cuenta/CambiosPendientes");
        Assert.Contains("PRES-20261201-EDICION-0001", aviso);

        Dictionary<string, string> campos = await LeerFormularioAsync(navegador, "formulario-descartar-cambios");
        await navegador.PostAsync($"/ConceptosPresupuesto/DescartarCambios/{_presupuestoId}", campos);

        AssertImportes(await LeerPantallaAsync(navegador), "UYU 200", "6.200,00", "155,00");
        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
    }

    [FactConSqlServer]
    public async Task FilaNueva_SePuedeEditarYEliminarAntesDeGuardar()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await AgregarImporteAsync(navegador, TipoConcepto.TrasladoId, "Flete", "500");

        await EditarImporteAsync(navegador, -1, "Flete corregido", "800", "UYU");
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 200", "7.000,00", "175,00");

        // Era lo único pendiente: al eliminarla no queda nada por guardar.
        await EliminarAsync(navegador, -1);
        string pantalla = await LeerPantallaAsync(navegador);
        Assert.Contains("El concepto se eliminó del borrador.", pantalla);
        Assert.Contains("data-cambios-pendientes=\"false\"", pantalla);
        AssertImportes(pantalla, "UYU 200", "6.200,00", "155,00");
        Assert.Equal(4, (await LeerFilasAsync()).Count);
    }

    [FactConSqlServer]
    public async Task EliminarYVolverAAgregarElMismoMaterialYOtroMargen_SeGuardaSinFalsosDuplicados()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await EliminarAsync(navegador, _margenId);
        await EliminarAsync(navegador, _cableId);

        await AgregarAsync(navegador, new()
        {
            ["Entrada.TipoId"] = TipoConcepto.MaterialId.ToString(),
            ["Entrada.ReferenciaId"] = _referenciaAId.ToString(),
            ["Entrada.Cantidad"] = "4"
        });
        await AgregarAsync(navegador, new()
        {
            ["Entrada.TipoId"] = TipoConcepto.MargenId.ToString(),
            ["Entrada.PorcentajeMargen"] = "50",
            ["Entrada.TiposBaseSeleccionados"] = TipoConcepto.MaterialId.ToString()
        });
        AssertImportes(await LeerPantallaAsync(navegador), "UYU 200", "5.600,00", "140,00");
        await GuardarAsync(navegador);

        List<ConceptoPresupuesto> filas = await LeerFilasAsync();
        Assert.Equal(4, filas.Count);
        Assert.DoesNotContain(filas, f => f.Id == _cableId || f.Id == _margenId);
        Assert.Equal(4m, filas.Single(f => f.MaterialProveedorId == _referenciaAId).Cantidad);
        Assert.Equal(50m, filas.Single(f => f.TipoConceptoId == TipoConcepto.MargenId).PorcentajeMargen);
    }

    [FactConSqlServer]
    public async Task LaReferenciaDeUnaFilaEliminada_LaPuedeTomarOtraFilaEnElMismoGuardado()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await AgregarAsync(navegador, new()
        {
            ["Entrada.TipoId"] = TipoConcepto.MaterialId.ToString(),
            ["Entrada.ReferenciaId"] = _referenciaBId.ToString(),
            ["Entrada.Cantidad"] = "3"
        });
        await GuardarAsync(navegador);
        int segundoCableId = (await LeerFilasAsync()).Single(f => f.MaterialProveedorId == _referenciaBId).Id;

        await EliminarAsync(navegador, _cableId);
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        campos["conceptoId"] = segundoCableId.ToString();
        campos["referenciaId"] = _referenciaAId.ToString();
        await navegador.PostAsync($"/ConceptosPresupuesto/CambiarProveedor/{_presupuestoId}", campos);
        await GuardarAsync(navegador);

        ConceptoPresupuesto fila = Assert.Single(await LeerFilasAsync(), f => f.TipoConceptoId == TipoConcepto.MaterialId);
        Assert.Equal((segundoCableId, _referenciaAId, 2.5m, 3m), (fila.Id, fila.MaterialProveedorId, fila.PrecioUnitario, fila.Cantidad));
    }

    [FactConSqlServer]
    public async Task SiElGuardadoFalla_NoSeBorraNadaYLosCambiosSiguenPendientes()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await EliminarAsync(navegador, _andamioId);
        await EditarImporteAsync(navegador, _cuadrillaId, "Cuadrilla que falla", "777", "UYU");
        string conceptosAntes = await FotoDeLosConceptosAsync();

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.ExecuteSqlRawAsync(
                "ALTER TABLE ConceptosPresupuesto WITH NOCHECK ADD CONSTRAINT CK_QA_Fallo CHECK (PrecioUnitario <> 777)");
        }

        await EnviarGuardadoAsync(navegador);

        string pantalla = await LeerPantallaAsync(navegador);
        Assert.Contains("No se pudo guardar el borrador", pantalla);
        Assert.Contains("Cuadrilla que falla", pantalla);
        Assert.DoesNotContain("Andamio", TextoVisible(pantalla));
        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
    }

    // ----- Datos económicos confirmados -----

    [FactConSqlServer]
    public async Task EditarOEliminarDespuesDeConfirmar_ConservaLoConfirmadoYLoMarcaDesactualizado()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await ConfirmarAsync(navegador);
        Assert.Equal((6200m, false), await LeerConfirmacionAsync());

        await EditarMargenAsync(navegador, "20", TipoConcepto.MaterialId, TipoConcepto.ManoDeObraId);
        Assert.Equal((6200m, false), await LeerConfirmacionAsync());
        await GuardarAsync(navegador);
        Assert.Equal((6200m, true), await LeerConfirmacionAsync());

        // Confirmar de nuevo guarda también lo pendiente: 1000 + 400 + 25 × 40 (sin Andamio) = 2400.
        await EliminarAsync(navegador, _andamioId);
        await ConfirmarAsync(navegador);
        Assert.Equal((2400m, false), await LeerConfirmacionAsync());
        Assert.Null(await LeerFilaAsync(_andamioId));

        await EliminarAsync(navegador, _margenId);
        await GuardarAsync(navegador);
        Assert.Equal((2400m, true), await LeerConfirmacionAsync());
    }

    // ----- Permisos, estados y aislamiento -----

    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public async Task EstadoNoEditable_RechazaEditarYEliminarYNoOfreceLasAcciones(EstadoPresupuesto estado)
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        await CambiarEstadoAsync(estado);

        await AssertTodoDenegadoAsync(navegador, campos);

        string pantalla = await LeerPantallaAsync(navegador);
        Assert.DoesNotContain("data-editar-concepto", pantalla);
        Assert.DoesNotContain("data-eliminar-concepto", pantalla);
        Assert.DoesNotContain("modalEditarConcepto", pantalla);
    }

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, EstadoPresupuesto.Borrador)]
    [InlineData(RolUsuario.Supervisor, EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(RolUsuario.Administrador, EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    public async Task EstadoEditableYUsuarioAutorizado_EditaYEliminaSinCambiarElEstado(RolUsuario rol, EstadoPresupuesto estado)
    {
        await CambiarEstadoAsync(estado);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, rol, esResponsable: rol == RolUsuario.Operador);

        await EditarAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "11" });
        await EliminarAsync(navegador, _andamioId);
        await GuardarAsync(navegador);

        Assert.Equal(11m, (await LeerFilaAsync(_cableId))!.Cantidad);
        Assert.Null(await LeerFilaAsync(_andamioId));
        using EopDbContext contexto = CrearContexto();
        Assert.Equal(estado, (await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId)).Estado);
    }

    [FactConSqlServer]
    public async Task OperadorNoResponsable_NoPuedeEditarNiEliminar()
    {
        await using var fabrica = CrearFabrica();
        var responsable = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        Dictionary<string, string> campos = await LeerFormularioAsync(responsable);
        var ajeno = await IniciarSesionAsync(fabrica, RolUsuario.Operador);
        campos["__RequestVerificationToken"] = await ajeno.ObtenerTokenAntifalsificacionAsync();

        await AssertTodoDenegadoAsync(ajeno, campos);
    }

    [FactConSqlServer]
    public async Task PermisoPerdidoDespuesDeEliminar_NoPermiteGuardar()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await EliminarAsync(navegador, _andamioId);
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        await CambiarEstadoAsync(EstadoPresupuesto.Aprobado);

        AssertDenegado(await navegador.PostAsync($"/ConceptosPresupuesto/GuardarBorrador/{_presupuestoId}", campos));
        Assert.NotNull(await LeerFilaAsync(_andamioId));
    }

    [FactConSqlServer]
    public async Task SinTokenSinConfirmarODeOtroPresupuesto_NoSeModificaNada()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        string conceptosAntes = await FotoDeLosConceptosAsync();
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);

        // Sin token antifalsificación.
        var sinToken = new Dictionary<string, string> { ["conceptoId"] = _cableId.ToString(), ["confirmar"] = "true" };
        Assert.Equal(HttpStatusCode.BadRequest, (await navegador.PostAsync(RutaEliminar, sinToken)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await navegador.PostAsync(RutaEditar, new Dictionary<string, string> { ["Edicion.ConceptoId"] = _cableId.ToString() })).StatusCode);

        // Sin la confirmación explícita.
        await navegador.PostAsync(RutaEliminar, new Dictionary<string, string>(campos) { ["conceptoId"] = _cableId.ToString() });
        Assert.Contains("Confirmá que querés eliminar", await LeerPantallaAsync(navegador));

        // Una fila de otro presupuesto.
        await EliminarAsync(navegador, _filaDeOtroPresupuestoId);
        Assert.Contains("La fila que querés eliminar ya no existe", await LeerPantallaAsync(navegador));
        await EditarImporteAsync(navegador, _filaDeOtroPresupuestoId, "Robado", "1", "UYU");
        Assert.Contains("La fila que querés modificar ya no existe", await LeerPantallaAsync(navegador));

        // Un presupuesto inexistente.
        Assert.Equal(HttpStatusCode.NotFound,
            (await navegador.PostAsync("/ConceptosPresupuesto/EliminarConcepto/99999", new Dictionary<string, string>(campos) { ["confirmar"] = "true" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await navegador.PostAsync("/ConceptosPresupuesto/EditarConcepto/99999", campos)).StatusCode);

        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
        Assert.Contains("data-cambios-pendientes=\"false\"", await LeerPantallaAsync(navegador));
    }

    [FactConSqlServer]
    public async Task LosCambiosPendientesNoSeMezclanEntreUsuariosNiPresupuestos()
    {
        await using var fabrica = CrearFabrica();
        var supervisor = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        var administrador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);

        await EliminarAsync(supervisor, _andamioId);

        Assert.Contains("Andamio", await LeerPantallaAsync(administrador));
        Assert.Contains("data-cambios-pendientes=\"false\"", await LeerPantallaAsync(administrador));
        Assert.Contains("Flete ajeno", await LeerPaginaAsync(supervisor, $"/ConceptosPresupuesto/Index/{_otroPresupuestoId}"));
    }

    // ----- Conflictos -----

    [FactConSqlServer]
    public async Task PestanaDesactualizada_NoPuedeEditarNiEliminarNiPierdeLoQueHizoLaOtra()
    {
        await using var fabrica = CrearFabrica();
        var pestana1 = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        Dictionary<string, string> formularioViejo = await LeerFormularioAsync(pestana1);
        await EditarAsync(pestana1, _cableId, new() { ["Edicion.Cantidad"] = "20" });
        var pestana2 = pestana1.ClonarPestana();

        await pestana2.PostAsync(RutaEliminar, new Dictionary<string, string>(formularioViejo) { ["conceptoId"] = _andamioId.ToString(), ["confirmar"] = "true" });
        Assert.Contains(MensajesBorradorPresupuesto.BorradorModificadoEnOtraPestana, await LeerPantallaAsync(pestana2));

        await pestana2.PostAsync(RutaEditar, new Dictionary<string, string>(formularioViejo) { ["Edicion.ConceptoId"] = _cableId.ToString(), ["Edicion.Cantidad"] = "1" });
        Assert.Contains(MensajesBorradorPresupuesto.BorradorModificadoEnOtraPestana, await LeerPantallaAsync(pestana2));

        await GuardarAsync(pestana1);
        Assert.Equal(20m, (await LeerFilaAsync(_cableId))!.Cantidad);
        Assert.NotNull(await LeerFilaAsync(_andamioId));
    }

    [FactConSqlServer]
    public async Task DosPestanasEnviandoALaVez_UnaGanaYLaOtraSeRechaza()
    {
        await using var fabrica = CrearFabrica();
        var pestana1 = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await AgregarImporteAsync(pestana1, TipoConcepto.TrasladoId, "Flete", "500");
        Dictionary<string, string> campos = await LeerFormularioAsync(pestana1);
        var pestana2 = pestana1.ClonarPestana();

        await Task.WhenAll(
            pestana1.PostAsync(RutaEliminar, new Dictionary<string, string>(campos) { ["conceptoId"] = _andamioId.ToString(), ["confirmar"] = "true" }),
            pestana2.PostAsync(RutaEditar, new Dictionary<string, string>(campos) { ["Edicion.ConceptoId"] = _cableId.ToString(), ["Edicion.Cantidad"] = "20" }));

        await GuardarAsync(pestana1);
        bool seElimino = await LeerFilaAsync(_andamioId) == null;
        bool seEdito = (await LeerFilaAsync(_cableId))!.Cantidad == 20m;
        Assert.True(seElimino ^ seEdito, "Tenía que aplicarse exactamente una de las dos operaciones.");
    }

    [FactConSqlServer]
    public async Task OtroUsuarioEliminaYGuardaPrimero_ElSegundoRecibeConflictoYConservaLoSuyo()
    {
        await using var fabrica = CrearFabrica();
        var supervisor = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        var administrador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        Dictionary<string, string> formularioViejo = await LeerFormularioAsync(administrador);
        await EditarImporteAsync(administrador, _andamioId, "Andamio grande", "150", "USD");

        await EliminarAsync(supervisor, _andamioId);
        await GuardarAsync(supervisor);

        await EnviarGuardadoAsync(administrador);
        string pantalla = await LeerPantallaAsync(administrador);
        Assert.Contains(MensajesBorradorPresupuesto.PresupuestoModificadoConPendientesConservados, pantalla);
        Assert.Contains("Andamio grande", pantalla);
        Assert.Null(await LeerFilaAsync(_andamioId));

        // Y una pantalla abierta antes del guardado ajeno no puede empezar a editar.
        var otroAdministrador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        formularioViejo["__RequestVerificationToken"] = await otroAdministrador.ObtenerTokenAntifalsificacionAsync();
        await otroAdministrador.PostAsync(
            RutaEditar, new Dictionary<string, string>(formularioViejo) { ["Edicion.ConceptoId"] = _cableId.ToString(), ["Edicion.Cantidad"] = "5" });
        Assert.Contains(
            MensajesBorradorPresupuesto.PresupuestoModificadoSinPendientes, await LeerPantallaAsync(otroAdministrador));
    }

    // ----- Repositorio: no confía en el borrador -----

    [FactConSqlServer]
    public async Task Repositorio_RechazaBorradorAlteradoQueCambiaElTipoBorraUnaFilaAjenaORepiteElMargen()
    {
        using EopDbContext contexto = CrearContexto();
        Usuario supervisor = new()
        {
            NombreCompleto = "Supervisor directo",
            CorreoCorporativo = "supervisor-directo@eop.com.uy",
            EntraObjectId = Guid.NewGuid().ToString(),
            Rol = RolUsuario.Supervisor,
            Activo = true
        };
        contexto.Usuarios.Add(supervisor);
        await contexto.SaveChangesAsync();
        var repositorio = new RepositorioConceptosPresupuesto(contexto);
        string conceptosAntes = await FotoDeLosConceptosAsync();

        async Task<ResultadoGuardarBorrador> GuardarConAsync(Action<BorradorPresupuestoDto> alterar)
        {
            BorradorPresupuestoDto borrador = (await repositorio.ObtenerBorradorBaseAsync(_presupuestoId, CancellationToken.None))!;
            alterar(borrador);
            return (await repositorio.GuardarBorradorSiPuedeEditarAsync(borrador, supervisor, CancellationToken.None)).Estado;
        }

        Assert.Equal(ResultadoGuardarBorrador.DatosInvalidos, await GuardarConAsync(b =>
        {
            b.BuscarConcepto(_cuadrillaId)!.TipoConceptoId = TipoConcepto.TrasladoId;
            b.BuscarConcepto(_cuadrillaId)!.FueModificado = true;
            b.BuscarConcepto(_margenId)!.TiposBaseMargen = [TipoConcepto.MaterialId];
        }));
        Assert.Equal(ResultadoGuardarBorrador.ConflictoConcurrencia,
            await GuardarConAsync(b => b.IdsEliminados.Add(_filaDeOtroPresupuestoId)));
        Assert.Equal(ResultadoGuardarBorrador.DatosInvalidos,
            await GuardarConAsync(b => b.IdsEliminados.Add(_andamioId)));
        Assert.Equal(ResultadoGuardarBorrador.DatosInvalidos, await GuardarConAsync(b => b.Conceptos.Add(new ConceptoBorradorDto
        {
            Id = -1, TipoConceptoId = TipoConcepto.MargenId, PorcentajeMargen = 5m, TiposBaseMargen = [TipoConcepto.MaterialId], EsNuevo = true
        })));
        Assert.Equal(ResultadoGuardarBorrador.DatosInvalidos, await GuardarConAsync(b =>
        {
            b.Conceptos.Remove(b.BuscarConcepto(_cuadrillaId)!);
            b.IdsEliminados.Add(_cuadrillaId);
        }));

        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
    }

    // ----- Ayudas -----

    private string RutaPantalla => $"/ConceptosPresupuesto/Index/{_presupuestoId}";

    private string RutaEditar => $"/ConceptosPresupuesto/EditarConcepto/{_presupuestoId}";

    private string RutaEliminar => $"/ConceptosPresupuesto/EliminarConcepto/{_presupuestoId}";

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    private FabricaConEntraSimulado CrearFabrica() =>
        new(_cadenaConexion, servicios =>
            servicios.AddHttpClient<ClienteDatosUruguay>().ConfigurePrimaryHttpMessageHandler(() => _datosUruguay));

    private async Task<FabricaConEntraSimulado.Navegador> IniciarSesionAsync(
        FabricaConEntraSimulado fabrica, RolUsuario rol, bool esResponsable = false)
    {
        string objectId = Guid.NewGuid().ToString();
        string correo = $"{Guid.NewGuid():N}@eop.com.uy";
        int usuarioId = await fabrica.GuardarUsuarioAsync(correo, objectId, rol);

        if (esResponsable)
        {
            using EopDbContext contexto = CrearContexto();
            await contexto.Presupuestos.Where(p => p.Id == _presupuestoId)
                .ExecuteUpdateAsync(c => c.SetProperty(p => p.ResponsableId, usuarioId));
        }

        var navegador = fabrica.CrearNavegador();
        await navegador.IniciarSesionAsync(new Dictionary<string, object>
        {
            ["sub"] = objectId,
            ["oid"] = objectId,
            ["name"] = "Usuario de prueba",
            ["preferred_username"] = correo
        });

        return navegador;
    }

    private static async Task<string> LeerPaginaAsync(FabricaConEntraSimulado.Navegador navegador, string ruta)
    {
        HttpResponseMessage respuesta = await navegador.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private Task<string> LeerPantallaAsync(FabricaConEntraSimulado.Navegador navegador) =>
        LeerPaginaAsync(navegador, RutaPantalla);

    private static string TextoVisible(string pagina)
    {
        string contenido = Regex.Match(pagina, "<main[^>]*>(.*)</main>", RegexOptions.Singleline).Groups[1].Value;
        return Regex.Replace(Regex.Replace(contenido, "<[^>]+>", " "), @"\s+", " ");
    }

    // El subtotal del margen es la última celda numérica de su fila; los totales están en el pie de la tabla.
    private static void AssertImportes(string pagina, string subtotalMargen, string totalUyu, string totalUsd)
    {
        string cuerpo = Regex.Match(pagina, "<table class=\"table table-hover tabla tabla-conceptos.*?</table>", RegexOptions.Singleline).Value;
        string filaMargen = Regex.Match(cuerpo, "<td>Margen</td>.*?</tr>", RegexOptions.Singleline).Value;
        string pie = Regex.Match(cuerpo, "<tfoot>.*?</tfoot>", RegexOptions.Singleline).Value;

        Assert.Contains($"<td class=\"text-end num\">{subtotalMargen}</td>", filaMargen);
        Assert.Contains($"UYU {totalUyu}", pie);
        Assert.Contains($"USD {totalUsd}", pie);
    }

    // Los campos ocultos que enviaría ese formulario de la pantalla.
    private async Task<Dictionary<string, string>> LeerFormularioAsync(
        FabricaConEntraSimulado.Navegador navegador, string idFormulario = "formulario-guardar-borrador")
    {
        string pagina = await LeerPantallaAsync(navegador);
        Match formulario = Regex.Match(pagina, $"<form[^>]*id=\"{idFormulario}\"[^>]*>(.*?)</form>", RegexOptions.Singleline);
        Assert.True(formulario.Success, $"La pantalla no tiene el formulario {idFormulario}.");

        return Regex.Matches(formulario.Groups[1].Value, "<input[^>]*type=\"hidden\"[^>]*>").ToDictionary(
            campo => Regex.Match(campo.Value, "name=\"([^\"]+)\"").Groups[1].Value,
            campo => Regex.Match(campo.Value, "value=\"([^\"]*)\"").Groups[1].Value);
    }

    private async Task<HttpResponseMessage> EnviarEdicionAsync(
        FabricaConEntraSimulado.Navegador navegador, int conceptoId, Dictionary<string, string> datos)
    {
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        campos["Edicion.ConceptoId"] = conceptoId.ToString();

        foreach (var (nombre, valor) in datos)
        {
            campos[nombre] = valor;
        }

        return await navegador.PostAsync(RutaEditar, campos);
    }

    private async Task EditarAsync(FabricaConEntraSimulado.Navegador navegador, int conceptoId, Dictionary<string, string> datos) =>
        Assert.Equal(HttpStatusCode.Redirect, (await EnviarEdicionAsync(navegador, conceptoId, datos)).StatusCode);

    private Task EditarImporteAsync(
        FabricaConEntraSimulado.Navegador navegador, int conceptoId, string descripcion, string importe, string moneda) =>
        EditarAsync(navegador, conceptoId, new()
        {
            ["Edicion.Descripcion"] = descripcion,
            ["Edicion.Importe"] = importe,
            ["Edicion.Moneda"] = moneda
        });

    private Task EditarMargenAsync(FabricaConEntraSimulado.Navegador navegador, string porcentaje, params int[] tiposBase)
    {
        var datos = new Dictionary<string, string> { ["Edicion.PorcentajeMargen"] = porcentaje };
        for (int i = 0; i < tiposBase.Length; i++)
        {
            datos[$"Edicion.TiposBaseSeleccionados[{i}]"] = tiposBase[i].ToString();
        }

        return EditarAsync(navegador, _margenId, datos);
    }

    // El servidor rechazó la edición: vuelve la pantalla con el modal de edición abierto y el de alta cerrado.
    private async Task<string> EditarConErrorAsync(
        FabricaConEntraSimulado.Navegador navegador, int conceptoId, Dictionary<string, string> datos)
    {
        HttpResponseMessage respuesta = await EnviarEdicionAsync(navegador, conceptoId, datos);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        string pagina = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Matches("id=\"modalEditarConcepto\"[^>]*data-abrir-al-cargar=\"true\"", pagina);
        Assert.Matches("id=\"modalAgregarConcepto\"[^>]*data-abrir-al-cargar=\"false\"", pagina);
        Assert.Contains($"name=\"Edicion.ConceptoId\" value=\"{conceptoId}\"", pagina);
        string modalAgregar = Regex.Match(pagina, "id=\"modalAgregarConcepto\".*?</form>", RegexOptions.Singleline).Value;
        Assert.DoesNotContain("validation-summary-errors", modalAgregar);

        return pagina;
    }

    private async Task EliminarAsync(FabricaConEntraSimulado.Navegador navegador, int conceptoId)
    {
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador, "formulario-eliminar-concepto");
        Assert.Equal("true", campos["confirmar"]);
        campos["conceptoId"] = conceptoId.ToString();

        Assert.Equal(HttpStatusCode.Redirect, (await navegador.PostAsync(RutaEliminar, campos)).StatusCode);
    }

    private async Task AgregarAsync(FabricaConEntraSimulado.Navegador navegador, Dictionary<string, string> datos)
    {
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        foreach (var (nombre, valor) in datos)
        {
            campos[nombre] = valor;
        }

        HttpResponseMessage respuesta = await navegador.PostAsync($"/ConceptosPresupuesto/Agregar/{_presupuestoId}", campos);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
    }

    private Task AgregarImporteAsync(FabricaConEntraSimulado.Navegador navegador, int tipoId, string descripcion, string importe) =>
        AgregarAsync(navegador, new()
        {
            ["Entrada.TipoId"] = tipoId.ToString(),
            ["Entrada.Descripcion"] = descripcion,
            ["Entrada.Importe"] = importe,
            ["Entrada.Moneda"] = "UYU"
        });

    private async Task EnviarGuardadoAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        Assert.Equal(HttpStatusCode.Redirect,
            (await navegador.PostAsync($"/ConceptosPresupuesto/GuardarBorrador/{_presupuestoId}", campos)).StatusCode);
    }

    private async Task GuardarAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        await EnviarGuardadoAsync(navegador);
        Assert.Contains("El borrador se guardó correctamente.", await LeerPantallaAsync(navegador));
    }

    private async Task ConfirmarAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        string resumen = await LeerPaginaAsync(
            navegador, $"/ConceptosPresupuesto/Resumen/{_presupuestoId}");
        string formulario = Regex.Match(
            resumen, "<form[^>]*id=\"formulario-confirmar-datos\"[^>]*>(.*?)</form>", RegexOptions.Singleline).Groups[1].Value;
        Dictionary<string, string> campos = Regex.Matches(formulario, "<input[^>]*>").ToDictionary(
            campo => Regex.Match(campo.Value, "name=\"([^\"]+)\"").Groups[1].Value,
            campo => Regex.Match(campo.Value, "value=\"([^\"]*)\"").Groups[1].Value);

        HttpResponseMessage respuesta = await navegador.PostAsync($"/ConceptosPresupuesto/ConfirmarDatos/{_presupuestoId}", campos);
        Assert.Contains("/Documentos/", respuesta.Headers.Location!.ToString());
    }

    private async Task AssertTodoDenegadoAsync(FabricaConEntraSimulado.Navegador navegador, Dictionary<string, string> campos)
    {
        string conceptosAntes = await FotoDeLosConceptosAsync();

        AssertDenegado(await navegador.PostAsync(
            RutaEditar, new Dictionary<string, string>(campos) { ["Edicion.ConceptoId"] = _cableId.ToString(), ["Edicion.Cantidad"] = "99" }));
        AssertDenegado(await navegador.PostAsync(
            RutaEditar, new Dictionary<string, string>(campos)
            {
                ["Edicion.ConceptoId"] = _margenId.ToString(),
                ["Edicion.PorcentajeMargen"] = "99",
                ["Edicion.TiposBaseSeleccionados"] = TipoConcepto.MaterialId.ToString()
            }));
        AssertDenegado(await navegador.PostAsync(
            RutaEliminar, new Dictionary<string, string>(campos) { ["conceptoId"] = _cableId.ToString(), ["confirmar"] = "true" }));

        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
    }

    private static void AssertDenegado(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
    }

    private async Task CambiarEstadoAsync(EstadoPresupuesto estado)
    {
        using EopDbContext contexto = CrearContexto();
        await contexto.Presupuestos.Where(p => p.Id == _presupuestoId)
            .ExecuteUpdateAsync(c => c.SetProperty(p => p.Estado, estado));
    }

    private async Task<(decimal? TotalUyu, bool Desactualizada)> LeerConfirmacionAsync()
    {
        using EopDbContext contexto = CrearContexto();
        Presupuesto presupuesto = await contexto.Presupuestos.AsNoTracking().SingleAsync(p => p.Id == _presupuestoId);
        return (presupuesto.TotalUYUConfirmado, presupuesto.ConfirmacionDesactualizada);
    }

    private async Task<ConceptoPresupuesto?> LeerFilaAsync(int id)
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.ConceptosPresupuesto.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id);
    }

    private async Task<List<ConceptoPresupuesto>> LeerFilasAsync()
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.ConceptosPresupuesto.AsNoTracking()
            .Where(c => c.PresupuestoId == _presupuestoId).OrderBy(c => c.Id).ToListAsync();
    }

    private async Task<List<int>> LeerBaseDelMargenAsync()
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.MargenesBaseTipo.AsNoTracking()
            .OrderBy(b => b.TipoConceptoId).Select(b => b.TipoConceptoId).ToListAsync();
    }

    private async Task<string> FotoDeLosConceptosAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return JsonSerializer.Serialize(new
        {
            Conceptos = await contexto.ConceptosPresupuesto.AsNoTracking().OrderBy(c => c.Id).ToListAsync(),
            BaseDelMargen = await contexto.MargenesBaseTipo.AsNoTracking()
                .OrderBy(b => b.ConceptoPresupuestoId).ThenBy(b => b.TipoConceptoId).ToListAsync()
        });
    }

    private async Task<string> FotoDelCatalogoAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return JsonSerializer.Serialize(new
        {
            Materiales = await contexto.Materiales.AsNoTracking().OrderBy(m => m.Id).ToListAsync(),
            Referencias = await contexto.MaterialProveedores.AsNoTracking().OrderBy(r => r.Id).ToListAsync(),
            Proveedores = await contexto.Proveedores.AsNoTracking().OrderBy(p => p.Id).ToListAsync()
        });
    }
}
