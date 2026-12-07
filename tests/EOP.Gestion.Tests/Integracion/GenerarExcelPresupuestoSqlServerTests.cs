using ClosedXML.Excel;
using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Consultas.Presupuestos;
using EOP.Gestion.Infrastructure.Excel;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T10 (US-014, RF-31, RF-37, RF-38): generación del Excel con SQL Server real, reutilizando la
// confirmación y el guardado de borradores del Sprint 3.
//
// Datos de base, confirmados con 40 UYU/USD:
//   Material  10 x USD 2,5 = USD 25 (Proveedor Excel)   Mano de obra UYU 1000
//   Alquiler USD 100      Margen 10 % sobre Material y Mano de obra = UYU 200
//   Total UYU = 1200 + 125 x 40 = 6200      Total USD = 125 + 1200 / 40 = 155
public class GenerarExcelPresupuestoSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private readonly CotizacionesFalsas _cotizaciones = new();
    private readonly DateOnly _fechaPublicacion = new(2026, 12, 4);

    private int _presupuestoId;
    private int _materialId;
    private int _referenciaId;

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
            NombreCompleto = "Responsable Excel",
            CorreoCorporativo = "responsable-excel@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        var cliente = new Cliente
        {
            Nombre = "Cliente Excel S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };
        var proveedor = DatosDePruebaProveedores.CrearProveedor("Proveedor Excel");
        var material = new Material { Nombre = "Cable de cobre", Unidad = UnidadMedida.Metro };
        contexto.AddRange(responsable, cliente, tipoProyecto, proveedor, material);
        await contexto.SaveChangesAsync();

        var referencia = new MaterialProveedor
        {
            MaterialId = material.Id,
            ProveedorId = proveedor.Id,
            PrecioUnitario = 2.5m,
            Moneda = Moneda.USD,
            FechaUltimaActualizacion = new DateTime(2026, 11, 1, 10, 0, 0)
        };
        contexto.MaterialProveedores.Add(referencia);

        var presupuesto = new Presupuesto
        {
            Codigo = "PRES-20261130-EXCEL-0001",
            NumeroCorrelativo = 1,
            NombreProyecto = "Proyecto Excel",
            ClienteId = cliente.Id,
            TipoProyectoId = tipoProyecto.Id,
            ResponsableId = responsable.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.Borrador,
            FechaCreacion = new DateTime(2026, 11, 30, 12, 0, 0)
        };
        contexto.Presupuestos.Add(presupuesto);
        await contexto.SaveChangesAsync();

        var filaMaterial = new ConceptoPresupuesto
        {
            PresupuestoId = presupuesto.Id,
            TipoConceptoId = TipoConcepto.MaterialId,
            ConceptoDetectado = "Cableado",
            Cantidad = 10m
        };
        filaMaterial.CopiarReferencia(material, referencia);
        var filaMargen = new ConceptoPresupuesto
        {
            PresupuestoId = presupuesto.Id,
            TipoConceptoId = TipoConcepto.MargenId,
            Concepto = "Margen comercial",
            PorcentajeMargen = 10m
        };
        contexto.ConceptosPresupuesto.AddRange(
            filaMaterial,
            new ConceptoPresupuesto
            {
                PresupuestoId = presupuesto.Id,
                TipoConceptoId = TipoConcepto.ManoDeObraId,
                Concepto = "Cuadrilla de instalación",
                PrecioUnitario = 1000m,
                Moneda = Moneda.UYU
            },
            new ConceptoPresupuesto
            {
                PresupuestoId = presupuesto.Id,
                TipoConceptoId = TipoConcepto.AlquilerId,
                Concepto = "Andamio",
                PrecioUnitario = 100m,
                Moneda = Moneda.USD
            },
            filaMargen);
        await contexto.SaveChangesAsync();

        contexto.MargenesBaseTipo.AddRange(
            new MargenBaseTipo { ConceptoPresupuestoId = filaMargen.Id, TipoConceptoId = TipoConcepto.MaterialId },
            new MargenBaseTipo { ConceptoPresupuestoId = filaMargen.Id, TipoConceptoId = TipoConcepto.ManoDeObraId });
        await contexto.SaveChangesAsync();

        _presupuestoId = presupuesto.Id;
        _materialId = material.Id;
        _referenciaId = referencia.Id;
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

    [FactConSqlServer]
    public async Task CicloDeConfirmacion_HabilitaYBloqueaLaGeneracionSegunCorresponda()
    {
        // 1. Nunca confirmado: no se genera.
        Assert.Equal(ResultadoGenerarExcel.SinDatosConfirmados, (await GenerarAsync()).Estado);

        // 2. Confirmado: se genera con los valores confirmados.
        await ConfirmarAsync(40m);
        var generado = await GenerarAsync();
        Assert.Equal(ResultadoGenerarExcel.Generado, generado.Estado);
        using (var libro = AbrirLibro(generado))
        {
            AssertTotales(libro, usd: 155, uyu: 6200, cotizacion: 40);
        }

        // 3. Guardar sin modificaciones no invalida la confirmación.
        using (EopDbContext contexto = CrearContexto())
        {
            var repositorio = new RepositorioConceptosPresupuesto(contexto);
            var borrador = (await repositorio.ObtenerBorradorBaseAsync(_presupuestoId, CancellationToken.None))!;
            var resultado = await repositorio.GuardarBorradorSiPuedeEditarAsync(borrador, await ResponsableAsync(), CancellationToken.None);
            Assert.Equal(ResultadoGuardarBorrador.SinCambios, resultado.Estado);
        }

        Assert.Equal(ResultadoGenerarExcel.Generado, (await GenerarAsync()).Estado);

        // 4. Guardar una modificación económica deja la confirmación desactualizada: no se genera.
        using (EopDbContext contexto = CrearContexto())
        {
            var repositorio = new RepositorioConceptosPresupuesto(contexto);
            var borrador = (await repositorio.ObtenerBorradorBaseAsync(_presupuestoId, CancellationToken.None))!;
            var manoDeObra = borrador.Conceptos.Single(concepto => concepto.TipoConceptoId == TipoConcepto.ManoDeObraId);
            manoDeObra.PrecioUnitario = 2000m;
            manoDeObra.FueModificado = true;

            var resultado = await repositorio.GuardarBorradorSiPuedeEditarAsync(borrador, await ResponsableAsync(), CancellationToken.None);
            Assert.Equal(ResultadoGuardarBorrador.Guardado, resultado.Estado);
        }

        var desactualizado = await GenerarAsync();
        Assert.Equal(ResultadoGenerarExcel.ConfirmacionDesactualizada, desactualizado.Estado);
        Assert.Null(desactualizado.Archivo);

        // 5. Una nueva confirmación vuelve a habilitar la generación, con los valores nuevos:
        //    margen (25 x 40 + 2000) x 10 % = 300 → UYU 2300 + 125 x 40 = 7300 · USD 125 + 2300 / 40 = 182,50.
        await ConfirmarAsync(40m);
        var reconfirmado = await GenerarAsync();
        Assert.Equal(ResultadoGenerarExcel.Generado, reconfirmado.Estado);
        using (var libro = AbrirLibro(reconfirmado))
        {
            AssertTotales(libro, usd: 182.50, uyu: 7300, cotizacion: 40);
            var detalle = libro.Worksheet(GeneradorExcelPresupuesto.HojaDetalle);
            Assert.Equal(2000, detalle.Cell(8, 11).GetDouble());
        }
    }

    // Una cotización nueva publicada después de confirmar no cambia lo exportado.
    [FactConSqlServer]
    public async Task NuevaPublicacionDeLaCotizacion_NoAlteraLosValoresExportados()
    {
        await ConfirmarAsync(40m);
        _cotizaciones.Cotizacion = new CotizacionUsd(45m, _fechaPublicacion.AddDays(3), _fechaPublicacion.AddDays(3));

        var resultado = await GenerarAsync();

        Assert.Equal(ResultadoGenerarExcel.Generado, resultado.Estado);
        using var libro = AbrirLibro(resultado);
        AssertTotales(libro, usd: 155, uyu: 6200, cotizacion: 40);
        var margen = libro.Worksheet(GeneradorExcelPresupuesto.HojaMargen);
        Assert.Equal(_fechaPublicacion.ToDateTime(TimeOnly.MinValue),
            Valor(margen, "Fecha de publicación de la cotización").GetDateTime());
        Assert.Equal(200, Valor(margen, "Importe del margen (UYU)").GetDouble());
        Assert.Equal(0, _cotizaciones.ConsultasDuranteLaGeneracion);
    }

    // Los datos históricos del presupuesto se exportan aunque el catálogo cambie después.
    [FactConSqlServer]
    public async Task UsaLosDatosHistoricosDelPresupuestoYNoLosActualesDelCatalogo()
    {
        await ConfirmarAsync(40m);

        using (EopDbContext contexto = CrearContexto())
        {
            MaterialProveedor referencia = await contexto.MaterialProveedores.SingleAsync(r => r.Id == _referenciaId);
            referencia.PrecioUnitario = 999m;
            referencia.Moneda = Moneda.UYU;
            Material material = await contexto.Materiales.SingleAsync(m => m.Id == _materialId);
            material.Nombre = "Cable renombrado";
            material.Unidad = UnidadMedida.Kilogramo;
            await contexto.SaveChangesAsync();
        }

        using var libro = AbrirLibro(await GenerarAsync());
        var hoja = libro.Worksheet(GeneradorExcelPresupuesto.HojaMateriales);

        Assert.Equal("Cable de cobre", hoja.Cell(8, 1).GetString());
        Assert.Equal("Proveedor Excel", hoja.Cell(8, 2).GetString());
        Assert.Equal(10, hoja.Cell(8, 3).GetDouble());
        Assert.Equal("m", hoja.Cell(8, 4).GetString());
        Assert.Equal(2.5, hoja.Cell(8, 5).GetDouble());
        Assert.StartsWith("\"USD \"", hoja.Cell(8, 5).Style.NumberFormat.Format);
        Assert.Equal(25, hoja.Cell(8, 6).GetDouble());
        Assert.True(hoja.Cell(8, 7).IsEmpty());

        var detalle = libro.Worksheet(GeneradorExcelPresupuesto.HojaDetalle);
        Assert.Equal("Cableado", detalle.Cell(7, 3).GetString());
    }

    // RF-38: la generación es de solo lectura y no guarda el archivo en ningún lado.
    [FactConSqlServer]
    public async Task GenerarNoModificaElPresupuestoNiGuardaElArchivo()
    {
        await ConfirmarAsync(40m);
        string antes = await FotoDeLaBaseAsync();

        var primero = await GenerarAsync();
        var segundo = await GenerarAsync();

        Assert.Equal(ResultadoGenerarExcel.Generado, primero.Estado);
        Assert.Equal(ResultadoGenerarExcel.Generado, segundo.Estado);
        Assert.Equal(antes, await FotoDeLaBaseAsync());
    }

    [FactConSqlServer]
    public async Task UnUsuarioSinAccesoAlPresupuesto_NoPuedeGenerarlo()
    {
        await ConfirmarAsync(40m);
        var otroOperador = new Usuario { Id = 9999, Rol = RolUsuario.Operador, Activo = true };

        var resultado = await GenerarAsync(otroOperador);

        Assert.Equal(ResultadoGenerarExcel.AccesoNoPermitido, resultado.Estado);
        Assert.Null(resultado.Archivo);
    }

    // La lectura espera a que termine un guardado en curso, así nunca mezcla dos momentos del
    // presupuesto (por ejemplo, conceptos nuevos con la confirmación anterior).
    [FactConSqlServer]
    public async Task EsperaAQueTermineUnGuardadoEnCursoAntesDeLeer()
    {
        await ConfirmarAsync(40m);

        using EopDbContext escritor = CrearContexto();
        await using var transaccion = await escritor.Database.BeginTransactionAsync();
        await escritor.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT Id FROM Presupuestos WITH (UPDLOCK) WHERE Id = {_presupuestoId}");
        await escritor.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ConceptosPresupuesto SET PrecioUnitario = 3000 WHERE PresupuestoId = {_presupuestoId} AND TipoConceptoId = {TipoConcepto.ManoDeObraId}");
        await escritor.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Presupuestos SET ConfirmacionDesactualizada = 1 WHERE Id = {_presupuestoId}");

        Task<ResultadoAccionGenerarExcel> generacion = GenerarAsync();
        await Task.Delay(500);
        Assert.False(generacion.IsCompleted);

        await transaccion.CommitAsync();

        var resultado = await generacion;
        Assert.Equal(ResultadoGenerarExcel.ConfirmacionDesactualizada, resultado.Estado);
    }

    // ----- Ayudas -----

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    private async Task<Usuario> ResponsableAsync()
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.Usuarios.AsNoTracking().SingleAsync(usuario => usuario.CorreoCorporativo == "responsable-excel@eop.com.uy");
    }

    // La misma confirmación del Sprint 3 (S3-T23), sin cambios pendientes.
    private async Task ConfirmarAsync(decimal cotizacion)
    {
        _cotizaciones.Cotizacion = new CotizacionUsd(cotizacion, _fechaPublicacion, _fechaPublicacion);
        Usuario responsable = await ResponsableAsync();

        using EopDbContext contexto = CrearContexto();
        var repositorio = new RepositorioConceptosPresupuesto(contexto);
        var calcularTotales = new CalcularTotalesPresupuesto(_cotizaciones, new CalcularMargenPresupuesto(_cotizaciones));
        var confirmar = new ConfirmarDatosPresupuesto(
            repositorio, new AlmacenBorradorEnMemoria(), new SincronizadorBorradorPresupuesto(), calcularTotales, TimeProvider.System);

        string? huella = await repositorio.ObtenerHuellaPersistidaAsync(_presupuestoId, CancellationToken.None);
        var resultado = await confirmar.EjecutarAsync(
            _presupuestoId,
            new ContextoEdicionBorrador(false, 0, huella, null),
            new CotizacionVistaDto(cotizacion, _fechaPublicacion),
            responsable,
            CancellationToken.None);

        Assert.Equal(ResultadoConfirmarDatos.Confirmado, resultado.Estado);
    }

    private async Task<ResultadoAccionGenerarExcel> GenerarAsync(Usuario? usuario = null)
    {
        usuario ??= await ResponsableAsync();
        int consultasAntes = _cotizaciones.Consultas;

        using EopDbContext contexto = CrearContexto();
        var generar = new GenerarExcelPresupuesto(
            new ConsultaDatosExcelPresupuesto(contexto), new GeneradorExcelPresupuesto(), TimeProvider.System);

        var resultado = await generar.EjecutarAsync(_presupuestoId, usuario, CancellationToken.None);
        _cotizaciones.ConsultasDuranteLaGeneracion += _cotizaciones.Consultas - consultasAntes;

        return resultado;
    }

    private static XLWorkbook AbrirLibro(ResultadoAccionGenerarExcel resultado)
    {
        Assert.Equal(ResultadoGenerarExcel.Generado, resultado.Estado);
        return new XLWorkbook(new MemoryStream(resultado.Archivo!));
    }

    private static void AssertTotales(XLWorkbook libro, double usd, double uyu, double cotizacion)
    {
        var margen = libro.Worksheet(GeneradorExcelPresupuesto.HojaMargen);
        Assert.Equal(usd, Valor(margen, "Importe total del presupuesto expresado en USD").GetDouble());
        Assert.Equal(uyu, Valor(margen, "Importe total del presupuesto expresado en UYU").GetDouble());
        Assert.Equal(cotizacion, Valor(margen, "Cotización aplicada (UYU por USD)").GetDouble());
    }

    private static IXLCell Valor(IXLWorksheet hoja, string etiqueta)
    {
        var celda = hoja.CellsUsed().First(c => c.DataType == XLDataType.Text && c.GetString() == etiqueta);
        return hoja.Cell(celda.Address.RowNumber, celda.MergedRange().LastColumn().ColumnNumber() + 1);
    }

    // Foto de todo lo que la generación podría tocar: el presupuesto, sus conceptos, la base del
    // margen y la cantidad de filas de las tablas de documentos y del catálogo.
    private async Task<string> FotoDeLaBaseAsync()
    {
        using EopDbContext contexto = CrearContexto();
        var presupuestos = await contexto.Presupuestos.AsNoTracking().OrderBy(p => p.Id)
            .Select(p => $"{p.Id}|{p.Estado}|{p.TotalUYUConfirmado}|{p.TotalUSDConfirmado}|{p.CotizacionConfirmada}|{p.FechaCotizacionConfirmada}|{p.FechaConfirmacion:O}|{p.ConfirmacionDesactualizada}")
            .ToListAsync();
        var conceptos = await contexto.ConceptosPresupuesto.AsNoTracking().OrderBy(c => c.Id)
            .Select(c => $"{c.Id}|{c.Concepto}|{c.Cantidad}|{c.PrecioUnitario}|{c.Moneda}|{c.PorcentajeMargen}")
            .ToListAsync();
        var bases = await contexto.MargenesBaseTipo.AsNoTracking()
            .OrderBy(b => b.ConceptoPresupuestoId).ThenBy(b => b.TipoConceptoId)
            .Select(b => $"{b.ConceptoPresupuestoId}|{b.TipoConceptoId}")
            .ToListAsync();
        int referencias = await contexto.MaterialProveedores.CountAsync();

        return string.Join("\n", presupuestos.Concat(conceptos).Concat(bases).Append(referencias.ToString()));
    }

    private sealed class CotizacionesFalsas : IServicioCotizaciones
    {
        public CotizacionUsd? Cotizacion { get; set; }

        public int Consultas { get; private set; }

        public int ConsultasDuranteLaGeneracion { get; set; }

        public Task<CotizacionUsd?> ObtenerCotizacionVigenteAsync(CancellationToken cancellationToken = default)
        {
            Consultas++;
            return Task.FromResult(Cotizacion);
        }

        public Task<CotizacionUsd?> ObtenerCotizacionHistoricaAsync(DateOnly fecha, CancellationToken cancellationToken = default)
        {
            Consultas++;
            return Task.FromResult(Cotizacion);
        }
    }
}
