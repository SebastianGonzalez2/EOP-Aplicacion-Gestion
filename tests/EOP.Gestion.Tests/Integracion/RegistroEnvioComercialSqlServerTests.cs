using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T18 (US-018, RF-33, RF-34 y RF-36):
// Comprobamos el registro del envío utilizando SQL Server real.
// Verificamos la persistencia, los permisos, las restricciones
// de la base y el comportamiento ante solicitudes simultáneas.
public class RegistroEnvioComercialSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion =
        ServidorSqlDePrueba.CrearCadenaParaBaseNueva();

    private static readonly DateOnly FechaEnvio =
        new(2026, 12, 13);

    private static readonly DateTime FechaConfirmacion =
        new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

    private int _presupuestoId;

    private Usuario _usuario = null!;

    public async Task InitializeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();

        await contexto.Database.MigrateAsync();

        _usuario = new Usuario
        {
            NombreCompleto = "Supervisor de prueba",
            CorreoCorporativo = "supervisor@eop.com.uy",
            Rol = RolUsuario.Supervisor,
            Activo = true,
            EntraObjectId = Guid.NewGuid().ToString()
        };

        var cliente = new Cliente
        {
            Nombre = "Cliente de prueba S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };

        var tipoProyecto = new TipoProyecto
        {
            Nombre = "Iluminación"
        };

        contexto.AddRange(
            _usuario,
            cliente,
            tipoProyecto);

        await contexto.SaveChangesAsync();

        var presupuesto = new Presupuesto
        {
            Codigo = "PRES-20261212-PROYECTO-0001",
            NumeroCorrelativo = 1,
            NombreProyecto = "Proyecto de prueba",
            ClienteId = cliente.Id,
            TipoProyectoId = tipoProyecto.Id,
            ResponsableId = _usuario.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.ParaRevisionInterna,
            FechaCreacion = FechaConfirmacion.AddHours(-1)
        };

        presupuesto.ConfirmarDatosEconomicos(
            4000m,
            100m,
            40m,
            new DateOnly(2026, 12, 11),
            FechaConfirmacion);

        // Para comprobar el registro del envío no necesitamos
        // acceder a Azure. Usamos una referencia de prueba
        // únicamente dentro de esta base temporal.
        presupuesto.AsociarPdfComercial(
            "propuestas-comerciales/prueba.pdf",
            "Propuesta comercial.pdf",
            FechaConfirmacion.AddMinutes(30));

        contexto.Presupuestos.Add(presupuesto);

        await contexto.SaveChangesAsync();

        _presupuestoId = presupuesto.Id;
    }

    public async Task DisposeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        // Eliminamos únicamente la base temporal de pruebas.
        using EopDbContext contexto = CrearContexto();

        await contexto.Database.EnsureDeletedAsync();
    }

    private EopDbContext CrearContexto()
    {
        return new EopDbContext(
            new DbContextOptionsBuilder<EopDbContext>()
                .UseSqlServer(_cadenaConexion)
                .Options);
    }

    private async Task<Presupuesto> LeerPresupuestoAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return await contexto.Presupuestos
            .AsNoTracking()
            .SingleAsync(p => p.Id == _presupuestoId);
    }

    private async Task<ResultadoRegistroEnvioPresupuesto>
        RegistrarAsync(
            MedioEnvioPresupuesto medio,
            int? presupuestoId = null)
    {
        using EopDbContext contexto = CrearContexto();

        var repositorio = new RepositorioPresupuestos(contexto);

        return await repositorio.RegistrarEnvioAsync(
            presupuestoId ?? _presupuestoId,
            _usuario,
            medio,
            FechaEnvio,
            FechaEnvio);
    }

    // ----- Persistencia del registro -----

    [TheoryConSqlServer]
    [InlineData(MedioEnvioPresupuesto.CorreoElectronico)]
    [InlineData(MedioEnvioPresupuesto.WhatsApp)]
    public async Task RegistrarEnvio_GuardaTodosLosDatos(
        MedioEnvioPresupuesto medio)
    {
        ResultadoRegistroEnvioPresupuesto resultado =
            await RegistrarAsync(medio);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.Registrado,
            resultado.Estado);

        Assert.Null(resultado.MensajeError);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            presupuesto.Estado);

        Assert.Equal<MedioEnvioPresupuesto?>(
            medio,
            presupuesto.MedioEnvio);

        Assert.Equal<DateOnly?>(
            FechaEnvio,
            presupuesto.FechaEnvio);

        Assert.Equal<DateOnly?>(
            new DateOnly(2027, 1, 12),
            presupuesto.FechaVencimiento);

        // Los datos económicos deben permanecer intactos.
        Assert.Equal<decimal?>(
            4000m,
            presupuesto.TotalUYUConfirmado);

        Assert.Equal<decimal?>(
            100m,
            presupuesto.TotalUSDConfirmado);

        Assert.Equal<decimal?>(
            40m,
            presupuesto.CotizacionConfirmada);

        Assert.Equal<DateOnly?>(
            new DateOnly(2026, 12, 11),
            presupuesto.FechaCotizacionConfirmada);

        Assert.Equal<DateTime?>(
            FechaConfirmacion,
            presupuesto.FechaConfirmacion);

        Assert.False(
            presupuesto.ConfirmacionDesactualizada);

        // El registro no modifica el PDF comercial.
        Assert.Equal(
            "propuestas-comerciales/prueba.pdf",
            presupuesto.ReferenciaPdfComercial);

        Assert.Equal(
            "Propuesta comercial.pdf",
            presupuesto.NombrePdfComercial);

        Assert.Equal<DateTime?>(
            FechaConfirmacion.AddMinutes(30),
            presupuesto.FechaCargaPdfComercial);

        Assert.True(presupuesto.PdfComercialVigente);
    }

    // ----- Permisos actuales en la base -----

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, true)]
    [InlineData(RolUsuario.Supervisor, false)]
    [InlineData(RolUsuario.Administrador, false)]
    public async Task PermisosModificados_NoPermiteRegistrar(
        RolUsuario nuevoRol,
        bool activo)
    {
        // Simulamos que los permisos del usuario cambian
        // después de que abrió la pantalla de registro.
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Usuarios
                .Where(u => u.Id == _usuario.Id)
                .ExecuteUpdateAsync(cambios => cambios
                    .SetProperty(u => u.Rol, nuevoRol)
                    .SetProperty(u => u.Activo, activo));
        }

        ResultadoRegistroEnvioPresupuesto resultado =
            await RegistrarAsync(
                MedioEnvioPresupuesto.WhatsApp);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.AccesoNoPermitido,
            resultado.Estado);

        await ComprobarQueNoSeRegistroAsync();
    }

    // ----- Condiciones actuales del presupuesto -----

    [FactConSqlServer]
    public async Task PdfDesactualizado_NoPermiteRegistrar()
    {
        using (EopDbContext contexto = CrearContexto())
        {
            Presupuesto presupuesto =
                await contexto.Presupuestos.SingleAsync(
                    p => p.Id == _presupuestoId);

            presupuesto.MarcarPdfComercialDesactualizado();

            await contexto.SaveChangesAsync();
        }

        ResultadoRegistroEnvioPresupuesto resultado =
            await RegistrarAsync(
                MedioEnvioPresupuesto.WhatsApp);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.NotNull(resultado.MensajeError);

        await ComprobarQueNoSeRegistroAsync();
    }

    [FactConSqlServer]
    public async Task PresupuestoInexistente_InformaElMotivo()
    {
        ResultadoRegistroEnvioPresupuesto resultado =
            await RegistrarAsync(
                MedioEnvioPresupuesto.WhatsApp,
                int.MaxValue);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.PresupuestoNoEncontrado,
            resultado.Estado);

        Assert.NotNull(resultado.MensajeError);

        await ComprobarQueNoSeRegistroAsync();
    }

    // ----- Concurrencia -----

    [FactConSqlServer]
    public async Task DosEnviosSimultaneos_SoloUnoSeRegistra()
    {
        // Cada solicitud utiliza un contexto independiente,
        // como ocurre cuando dos usuarios operan simultáneamente.
        Task<ResultadoRegistroEnvioPresupuesto> primero =
            RegistrarAsync(
                MedioEnvioPresupuesto.CorreoElectronico);

        Task<ResultadoRegistroEnvioPresupuesto> segundo =
            RegistrarAsync(
                MedioEnvioPresupuesto.WhatsApp);

        ResultadoRegistroEnvioPresupuesto[] resultados =
            await Task.WhenAll(primero, segundo);

        Assert.Single(
            resultados,
            r => r.Estado ==
                EstadoRegistroEnvioPresupuesto.Registrado);

        Assert.Single(
            resultados,
            r => r.Estado ==
                EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        MedioEnvioPresupuesto medioEsperado =
            resultados[0].Estado ==
                EstadoRegistroEnvioPresupuesto.Registrado
                ? MedioEnvioPresupuesto.CorreoElectronico
                : MedioEnvioPresupuesto.WhatsApp;

        Assert.Equal<MedioEnvioPresupuesto?>(
            medioEsperado,
            presupuesto.MedioEnvio);

        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            presupuesto.Estado);

        Assert.Equal<DateOnly?>(
            FechaEnvio,
            presupuesto.FechaEnvio);

        Assert.Equal<DateOnly?>(
            new DateOnly(2027, 1, 12),
            presupuesto.FechaVencimiento);
    }

    // ----- Restricciones SQL Server -----

    [FactConSqlServer]
    public async Task EnvioIncompleto_LoRechazaLaBase()
    {
        using EopDbContext contexto = CrearContexto();

        SqlException excepcion =
            await Assert.ThrowsAsync<SqlException>(() =>
                contexto.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE Presupuestos
                    SET MedioEnvio = 1
                    WHERE Id = {_presupuestoId}
                    """));

        Assert.Contains(
            "CK_Presupuestos_EnvioCompleto",
            excepcion.Message);

        await ComprobarQueNoSeRegistroAsync();
    }

    [FactConSqlServer]
    public async Task MedioInvalido_LoRechazaLaBase()
    {
        using EopDbContext contexto = CrearContexto();

        SqlException excepcion =
            await Assert.ThrowsAsync<SqlException>(() =>
                contexto.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE Presupuestos
                    SET MedioEnvio = 99,
                        FechaEnvio = '20261213',
                        FechaVencimiento = '20270112'
                    WHERE Id = {_presupuestoId}
                    """));

        Assert.Contains(
            "CK_Presupuestos_MedioEnvioValido",
            excepcion.Message);

        await ComprobarQueNoSeRegistroAsync();
    }

    [FactConSqlServer]
    public async Task VencimientoInvalido_LoRechazaLaBase()
    {
        using EopDbContext contexto = CrearContexto();

        SqlException excepcion =
            await Assert.ThrowsAsync<SqlException>(() =>
                contexto.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE Presupuestos
                    SET MedioEnvio = 1,
                        FechaEnvio = '20261213',
                        FechaVencimiento = '20261212'
                    WHERE Id = {_presupuestoId}
                    """));

        Assert.Contains(
            "CK_Presupuestos_VencimientoPosteriorAlEnvio",
            excepcion.Message);

        await ComprobarQueNoSeRegistroAsync();
    }

    private async Task ComprobarQueNoSeRegistroAsync()
    {
        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        Assert.Equal(
            EstadoPresupuesto.ParaRevisionInterna,
            presupuesto.Estado);

        Assert.Null(presupuesto.MedioEnvio);
        Assert.Null(presupuesto.FechaEnvio);
        Assert.Null(presupuesto.FechaVencimiento);
    }
}