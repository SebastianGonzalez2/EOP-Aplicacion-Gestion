using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EOP.Gestion.Tests.Integracion;

// S4-T15 (decisión de S4-T29, RF-34): fecha de carga del PDF comercial en la base.
// Se comprueba que la migración completa la fecha de los PDF que ya estaban cargados
// y que la restricción no deja un PDF sin fecha ni una fecha sin PDF.
public class FechaCargaPdfComercialSqlServerTests : IAsyncLifetime
{
    private const string MigracionAnterior = "S4_T15_AgregarVigenciaPdfComercial";

    private static readonly DateTime Confirmacion = new(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Carga = new(2026, 12, 1, 15, 30, 0, DateTimeKind.Utc);

    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();

    private int _conPdfConfirmadoId;
    private int _conPdfSinConfirmarId;
    private int _sinPdfId;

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
            NombreCompleto = "Responsable PDF",
            CorreoCorporativo = "responsable-pdf@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        var cliente = new Cliente
        {
            Nombre = "Cliente PDF S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };
        contexto.AddRange(responsable, cliente, tipoProyecto);
        await contexto.SaveChangesAsync();

        Presupuesto CrearPresupuesto(string codigo, int correlativo) => new()
        {
            Codigo = codigo,
            NumeroCorrelativo = correlativo,
            NombreProyecto = "Proyecto PDF",
            ClienteId = cliente.Id,
            TipoProyectoId = tipoProyecto.Id,
            ResponsableId = responsable.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.Borrador,
            FechaCreacion = new DateTime(2026, 11, 30, 12, 0, 0)
        };

        // El caso normal: se confirmó y después se cargó el PDF.
        Presupuesto conPdfConfirmado = CrearPresupuesto("PRES-20261130-PDF-0001", 1);
        conPdfConfirmado.ConfirmarDatosEconomicos(6200m, 155m, 40m, new DateOnly(2026, 11, 30), Confirmacion);
        conPdfConfirmado.AsociarPdfComercial("propuestas-comerciales/uno.pdf", "Pres. 20261130 - Proyecto PDF.pdf", Carga);

        // No debería pasar en la aplicación, pero la base lo admite: PDF sin confirmación.
        Presupuesto conPdfSinConfirmar = CrearPresupuesto("PRES-20261130-PDF-0002", 2);
        conPdfSinConfirmar.AsociarPdfComercial("propuestas-comerciales/dos.pdf", "Pres. 20261130 - Proyecto PDF.pdf", Carga);

        Presupuesto sinPdf = CrearPresupuesto("PRES-20261130-PDF-0003", 3);

        contexto.Presupuestos.AddRange(conPdfConfirmado, conPdfSinConfirmar, sinPdf);
        await contexto.SaveChangesAsync();

        _conPdfConfirmadoId = conPdfConfirmado.Id;
        _conPdfSinConfirmarId = conPdfSinConfirmar.Id;
        _sinPdfId = sinPdf.Id;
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

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    private async Task<Presupuesto> LeerAsync(int id)
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.Presupuestos.AsNoTracking().SingleAsync(p => p.Id == id);
    }

    [FactConSqlServer]
    public async Task PdfCargado_GuardaSuFechaDeCarga()
    {
        Presupuesto conPdf = await LeerAsync(_conPdfConfirmadoId);
        Presupuesto sinPdf = await LeerAsync(_sinPdfId);

        Assert.Equal(Carga, conPdf.FechaCargaPdfComercial);
        Assert.Null(sinPdf.FechaCargaPdfComercial);
    }

    [FactConSqlServer]
    public async Task Migracion_CompletaLaFechaDeLosPdfQueYaEstabanCargados()
    {
        // Volvemos a la migración anterior (se borra la columna) y la aplicamos de nuevo,
        // como pasaría con una base que ya tenía PDF cargados en S4-T14.
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.GetService<IMigrator>().MigrateAsync(MigracionAnterior);
        }

        DateTime antesDeMigrar = DateTime.UtcNow;

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.MigrateAsync();
            Assert.Empty(await contexto.Database.GetPendingMigrationsAsync());
        }

        DateTime despuesDeMigrar = DateTime.UtcNow;

        Presupuesto conPdfConfirmado = await LeerAsync(_conPdfConfirmadoId);
        Presupuesto conPdfSinConfirmar = await LeerAsync(_conPdfSinConfirmarId);
        Presupuesto sinPdf = await LeerAsync(_sinPdfId);

        // Con confirmación, se usa su fecha: es lo más cercano a la carga real.
        Assert.Equal(Confirmacion, conPdfConfirmado.FechaCargaPdfComercial);

        // Sin confirmación, la fecha de la migración (con margen por si los relojes difieren un poco).
        Assert.NotNull(conPdfSinConfirmar.FechaCargaPdfComercial);
        Assert.InRange(
            conPdfSinConfirmar.FechaCargaPdfComercial.Value,
            antesDeMigrar.AddSeconds(-5),
            despuesDeMigrar.AddSeconds(5));

        // Sin PDF no hay fecha.
        Assert.Null(sinPdf.FechaCargaPdfComercial);
    }

    [FactConSqlServer]
    public async Task PdfSinFechaDeCarga_LoRechazaLaBase()
    {
        using EopDbContext contexto = CrearContexto();

        Microsoft.Data.SqlClient.SqlException excepcion =
            await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
                contexto.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Presupuestos SET FechaCargaPdfComercial = NULL WHERE Id = {_conPdfConfirmadoId}"));

        Assert.Contains("CK_Presupuestos_PdfComercialConFechaCarga", excepcion.Message);
    }

    [FactConSqlServer]
    public async Task FechaDeCargaSinPdf_LaRechazaLaBase()
    {
        using EopDbContext contexto = CrearContexto();

        Microsoft.Data.SqlClient.SqlException excepcion =
            await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
                contexto.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Presupuestos SET FechaCargaPdfComercial = SYSUTCDATETIME() WHERE Id = {_sinPdfId}"));

        Assert.Contains("CK_Presupuestos_PdfComercialConFechaCarga", excepcion.Message);
    }
}
