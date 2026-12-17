using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T20 (US-019, RF-35 y RF-73):
// Comprobamos el registro de las respuestas comerciales
// utilizando SQL Server real.
//
// Verificamos la persistencia, los permisos, los estados,
// la conservación de los datos y las operaciones concurrentes.
public class RegistroRespuestaComercialSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion =
        ServidorSqlDePrueba.CrearCadenaParaBaseNueva();

    private static readonly DateOnly FechaEnvio =
        new(2026, 12, 13);

    private static readonly DateTime FechaConfirmacion =
        new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

    private int _presupuestoId;

    private int _clienteId;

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
            NumeroWhatsApp = "+59899123456",
            Activo = true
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

        _clienteId = cliente.Id;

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

        // No necesitamos conectarnos a Azure.
        // Utilizamos una referencia ficticia dentro
        // de la base temporal de pruebas.
        presupuesto.AsociarPdfComercial(
            "propuestas-comerciales/prueba.pdf",
            "Propuesta comercial.pdf",
            FechaConfirmacion.AddMinutes(30));

        // Registramos el envío antes de probar
        // las respuestas del cliente.
        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.WhatsApp,
            FechaEnvio,
            FechaEnvio);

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

        // Eliminamos únicamente la base temporal
        // creada para esta prueba.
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

    private async Task<int> ContarProyectosAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return await contexto.Proyectos.CountAsync();
    }

    private async Task<ResultadoRegistroRespuestaPresupuesto>
        RegistrarAsync(
            RespuestaClientePresupuesto respuesta,
            MotivoRechazoPresupuesto? motivo = null,
            DateTimeOffset? fechaActual = null)
    {
        using EopDbContext contexto = CrearContexto();

        // S4-T24:
        // Utilizamos un reloj fijo para que las pruebas
        // no dependan de la fecha real de ejecución.
        var reloj = new RelojFijo(
            fechaActual ?? new DateTimeOffset(
                2026, 12, 15, 12, 0, 0, TimeSpan.Zero));

        var repositorio = new RepositorioPresupuestos(
            contexto,
            reloj);

        return await repositorio.RegistrarRespuestaAsync(
            _presupuestoId,
            _usuario,
            respuesta,
            motivo);
    }

    // ----- S4-T24: vencimiento del presupuesto -----

    [TheoryConSqlServer]
    [InlineData(RespuestaClientePresupuesto.Aprobar, 0)]
    [InlineData(RespuestaClientePresupuesto.Rechazar, 0)]
    [InlineData(RespuestaClientePresupuesto.SolicitudDeModificacion, 0)]
    [InlineData(RespuestaClientePresupuesto.Aprobar, 1)]
    [InlineData(RespuestaClientePresupuesto.Rechazar, 1)]
    [InlineData(RespuestaClientePresupuesto.SolicitudDeModificacion, 1)]
    public async Task ResponderPresupuestoVencido_MarcaVencidoYBloqueaRespuesta(
        RespuestaClientePresupuesto respuesta,
        int diasDespuesDelVencimiento)
    {
        // El presupuesto de prueba vence el 12/01/2027.
        // Comprobamos el día del vencimiento y el día siguiente.
        DateTimeOffset fechaActual = new DateTimeOffset(
            2027, 1, 12, 12, 0, 0, TimeSpan.Zero)
            .AddDays(diasDespuesDelVencimiento);

        MotivoRechazoPresupuesto? motivo = null;

        if (respuesta == RespuestaClientePresupuesto.Rechazar)
        {
            motivo = MotivoRechazoPresupuesto.PrecioElevado;
        }

        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(
                respuesta,
                motivo,
                fechaActual);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.PresupuestoVencido,
            resultado.Estado);

        Assert.NotNull(resultado.MensajeError);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        Assert.Equal(
            EstadoPresupuesto.Vencido,
            presupuesto.Estado);

        Assert.Null(presupuesto.MotivoRechazo);

        Assert.Null(presupuesto.ProyectoId);

        Assert.True(presupuesto.PdfComercialVigente);

        Assert.Equal(0, await ContarProyectosAsync());

        // El vencimiento solamente modifica el estado.
        ComprobarDatosConservados(presupuesto);
    }

    [FactConSqlServer]
    public async Task AntesDelVencimientoEnUruguay_PermiteRespuesta()
    {
        // En UTC ya es 12/01/2027, pero en Uruguay
        // todavía es 11/01/2027 a las 23:59.
        var fechaActual = new DateTimeOffset(
            2027, 1, 12, 2, 59, 0, TimeSpan.Zero);

        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(
                RespuestaClientePresupuesto.Rechazar,
                MotivoRechazoPresupuesto.PrecioElevado,
                fechaActual);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.Registrada,
            resultado.Estado);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        Assert.Equal(
            EstadoPresupuesto.Rechazado,
            presupuesto.Estado);
    }

    // ----- Registro del rechazo -----

    [TheoryConSqlServer]
    [InlineData(MotivoRechazoPresupuesto.PrecioElevado)]
    [InlineData(MotivoRechazoPresupuesto.Otro)]
    public async Task Rechazar_GuardaEstadoYMotivo(
        MotivoRechazoPresupuesto motivo)
    {
        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(
                RespuestaClientePresupuesto.Rechazar,
                motivo);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.Registrada,
            resultado.Estado);

        Assert.Null(resultado.MensajeError);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        Assert.Equal(
            EstadoPresupuesto.Rechazado,
            presupuesto.Estado);

        Assert.Equal<MotivoRechazoPresupuesto?>(
            motivo,
            presupuesto.MotivoRechazo);

        Assert.Null(presupuesto.ProyectoId);

        Assert.True(presupuesto.PdfComercialVigente);

        Assert.Equal(0, await ContarProyectosAsync());

        ComprobarDatosConservados(presupuesto);
    }

    [TheoryConSqlServer]
    [InlineData(null)]
    [InlineData((MotivoRechazoPresupuesto)0)]
    [InlineData((MotivoRechazoPresupuesto)99)]
    public async Task Rechazar_SinMotivoValido_NoGuardaCambios(
        MotivoRechazoPresupuesto? motivo)
    {
        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(
                RespuestaClientePresupuesto.Rechazar,
                motivo);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.NotNull(resultado.MensajeError);

        await ComprobarQueSiguePendienteAsync();
    }

    // ----- Solicitud de modificación -----

    [FactConSqlServer]
    public async Task SolicitudDeModificacion_GuardaEstadoYDesactualizaPdf()
    {
        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(
                RespuestaClientePresupuesto.SolicitudDeModificacion);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.Registrada,
            resultado.Estado);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        Assert.Equal(
            EstadoPresupuesto.SolicitudDeModificacionDelCliente,
            presupuesto.Estado);

        Assert.Null(presupuesto.MotivoRechazo);

        // El documento se conserva, pero no queda vigente.
        Assert.True(presupuesto.TienePdfComercial);

        Assert.True(presupuesto.PdfComercialDesactualizado);

        Assert.False(presupuesto.PdfComercialVigente);

        // La solicitud no cambia automáticamente
        // la confirmación económica.
        Assert.False(presupuesto.ConfirmacionDesactualizada);

        Assert.Equal(0, await ContarProyectosAsync());

        ComprobarDatosConservados(presupuesto);
    }

    // ----- Aprobación con proyecto existente -----

    [TheoryConSqlServer]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AprobarConProyecto_NoCreaOtroProyecto(
        bool clienteActivo)
    {
        int proyectoId = await AsociarProyectoAsync();

        await CambiarEstadoClienteAsync(clienteActivo);

        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(
                RespuestaClientePresupuesto.Aprobar);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.Registrada,
            resultado.Estado);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        Assert.Equal(
            EstadoPresupuesto.Aprobado,
            presupuesto.Estado);

        Assert.Equal<int?>(
            proyectoId,
            presupuesto.ProyectoId);

        Assert.Null(presupuesto.MotivoRechazo);

        // No se debe crear un segundo proyecto.
        Assert.Equal(1, await ContarProyectosAsync());

        // Si el cliente estaba inactivo,
        // no se debe reactivar automáticamente.
        using EopDbContext contexto = CrearContexto();

        Cliente cliente = await contexto.Clientes
            .AsNoTracking()
            .SingleAsync(c => c.Id == _clienteId);

        Assert.Equal(clienteActivo, cliente.Activo);

        ComprobarDatosConservados(presupuesto);
    }

    // ----- Aprobación sin proyecto existente -----

    [FactConSqlServer]
    public async Task AprobarSinProyecto_RequiereCreacionYNoCambiaEstado()
    {
        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(
                RespuestaClientePresupuesto.Aprobar);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.RequiereCrearProyecto,
            resultado.Estado);

        // El proyecto y la aprobación se registran juntos
        // recién al completar el formulario (S4-T27).
        await ComprobarQueSiguePendienteAsync();
    }

    [FactConSqlServer]
    public async Task AprobarSinProyectoYClienteInactivo_SeRechaza()
    {
        await CambiarEstadoClienteAsync(false);

        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(
                RespuestaClientePresupuesto.Aprobar);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.NotNull(resultado.MensajeError);

        Assert.Contains(
            "reactivado",
            resultado.MensajeError);

        await ComprobarQueSiguePendienteAsync();

        using EopDbContext contexto = CrearContexto();

        Cliente cliente = await contexto.Clientes
            .AsNoTracking()
            .SingleAsync(c => c.Id == _clienteId);

        Assert.False(cliente.Activo);
    }

    // ----- Permisos actuales del usuario -----

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, true)]
    [InlineData(RolUsuario.Supervisor, false)]
    [InlineData(RolUsuario.Administrador, false)]
    public async Task PermisosModificados_NoPermiteRegistrar(
        RolUsuario rol,
        bool activo)
    {
        // Simulamos que el usuario perdió los permisos
        // después de abrir la pantalla de confirmación.
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Usuarios
                .Where(u => u.Id == _usuario.Id)
                .ExecuteUpdateAsync(cambios => cambios
                    .SetProperty(u => u.Rol, rol)
                    .SetProperty(u => u.Activo, activo));
        }

        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(
                RespuestaClientePresupuesto.Rechazar,
                MotivoRechazoPresupuesto.Otro);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.AccesoNoPermitido,
            resultado.Estado);

        await ComprobarQueSiguePendienteAsync();
    }

    // ----- Presupuestos vencidos -----

    [TheoryConSqlServer]
    [InlineData(RespuestaClientePresupuesto.Aprobar)]
    [InlineData(RespuestaClientePresupuesto.Rechazar)]
    [InlineData(RespuestaClientePresupuesto.SolicitudDeModificacion)]
    public async Task PresupuestoVencido_NoPermiteRegistrarRespuesta(
        RespuestaClientePresupuesto respuesta)
    {
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Presupuestos
                .Where(p => p.Id == _presupuestoId)
                .ExecuteUpdateAsync(cambios => cambios
                    .SetProperty(
                        p => p.Estado,
                        EstadoPresupuesto.Vencido));
        }

        MotivoRechazoPresupuesto? motivo =
            respuesta == RespuestaClientePresupuesto.Rechazar
                ? MotivoRechazoPresupuesto.Otro
                : null;

        ResultadoRegistroRespuestaPresupuesto resultado =
            await RegistrarAsync(respuesta, motivo);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        Assert.Equal(
            EstadoPresupuesto.Vencido,
            presupuesto.Estado);

        Assert.Null(presupuesto.MotivoRechazo);

        Assert.Null(presupuesto.ProyectoId);

        Assert.Equal(0, await ContarProyectosAsync());

        ComprobarDatosConservados(presupuesto);
    }

    // ----- Concurrencia -----

    [FactConSqlServer]
    public async Task DosRespuestasSimultaneas_SoloUnaSeRegistra()
    {
        // Cada operación utiliza un contexto independiente,
        // simulando dos solicitudes simultáneas.
        Task<ResultadoRegistroRespuestaPresupuesto> primera =
            RegistrarAsync(
                RespuestaClientePresupuesto.Rechazar,
                MotivoRechazoPresupuesto.PrecioElevado);

        Task<ResultadoRegistroRespuestaPresupuesto> segunda =
            RegistrarAsync(
                RespuestaClientePresupuesto.SolicitudDeModificacion);

        ResultadoRegistroRespuestaPresupuesto[] resultados =
            await Task.WhenAll(primera, segunda);

        Assert.Single(
            resultados,
            r => r.Estado ==
                EstadoRegistroRespuestaPresupuesto.Registrada);

        Assert.Single(
            resultados,
            r => r.Estado ==
                EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        if (resultados[0].Estado ==
            EstadoRegistroRespuestaPresupuesto.Registrada)
        {
            Assert.Equal(
                EstadoPresupuesto.Rechazado,
                presupuesto.Estado);

            Assert.Equal<MotivoRechazoPresupuesto?>(
                MotivoRechazoPresupuesto.PrecioElevado,
                presupuesto.MotivoRechazo);

            Assert.True(presupuesto.PdfComercialVigente);
        }
        else
        {
            Assert.Equal(
                EstadoPresupuesto.SolicitudDeModificacionDelCliente,
                presupuesto.Estado);

            Assert.Null(presupuesto.MotivoRechazo);

            Assert.True(
                presupuesto.PdfComercialDesactualizado);
        }

        ComprobarDatosConservados(presupuesto);
    }

    // ----- Restricciones de SQL Server -----

    [FactConSqlServer]
    public async Task MotivoInexistente_LoRechazaLaBase()
    {
        using EopDbContext contexto = CrearContexto();

        SqlException excepcion =
            await Assert.ThrowsAsync<SqlException>(() =>
                contexto.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE Presupuestos
                    SET Estado = 5,
                        MotivoRechazo = 99
                    WHERE Id = {_presupuestoId}
                    """));

        Assert.Contains(
            "CK_Presupuestos_MotivoRechazoValido",
            excepcion.Message);

        await ComprobarQueSiguePendienteAsync();
    }

    [FactConSqlServer]
    public async Task MotivoSinEstadoRechazado_LoRechazaLaBase()
    {
        using EopDbContext contexto = CrearContexto();

        SqlException excepcion =
            await Assert.ThrowsAsync<SqlException>(() =>
                contexto.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE Presupuestos
                    SET MotivoRechazo = 1
                    WHERE Id = {_presupuestoId}
                    """));

        Assert.Contains(
            "CK_Presupuestos_MotivoRechazoValido",
            excepcion.Message);

        await ComprobarQueSiguePendienteAsync();
    }

    // ----- Métodos auxiliares -----

    private async Task CambiarEstadoClienteAsync(bool activo)
    {
        using EopDbContext contexto = CrearContexto();

        await contexto.Clientes
            .Where(c => c.Id == _clienteId)
            .ExecuteUpdateAsync(cambios => cambios
                .SetProperty(c => c.Activo, activo));
    }

    private async Task<int> AsociarProyectoAsync()
    {
        using EopDbContext contexto = CrearContexto();

        Presupuesto presupuesto =
            await contexto.Presupuestos
                .SingleAsync(p => p.Id == _presupuestoId);

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261213-PROYECTO-0001",
            NumeroCorrelativo = 1,
            Nombre = presupuesto.NombreProyecto,
            ClienteId = presupuesto.ClienteId,
            TipoProyectoId = presupuesto.TipoProyectoId,
            ResponsableId = _usuario.Id,
            FechaInicio = new DateOnly(2026, 12, 15),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 15),
            FechaCreacion = FechaConfirmacion,
            Estado = EstadoProyecto.PendienteDeInicio
        };

        contexto.Proyectos.Add(proyecto);

        await contexto.SaveChangesAsync();

        // Preparamos un presupuesto que ya tiene proyecto.
        // Esto es únicamente para la prueba: no usamos
        // la creación transaccional de S4-T27.
        contexto.Entry(presupuesto)
            .Property(p => p.ProyectoId)
            .CurrentValue = proyecto.Id;

        await contexto.SaveChangesAsync();

        return proyecto.Id;
    }

    private async Task ComprobarQueSiguePendienteAsync()
    {
        Presupuesto presupuesto =
            await LeerPresupuestoAsync();

        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            presupuesto.Estado);

        Assert.Null(presupuesto.MotivoRechazo);

        Assert.Null(presupuesto.ProyectoId);

        Assert.True(presupuesto.PdfComercialVigente);

        Assert.Equal(0, await ContarProyectosAsync());

        ComprobarDatosConservados(presupuesto);
    }

    private static void ComprobarDatosConservados(
        Presupuesto presupuesto)
    {
        // Datos económicos confirmados.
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

        // Datos del último envío comercial.
        Assert.Equal<MedioEnvioPresupuesto?>(
            MedioEnvioPresupuesto.WhatsApp,
            presupuesto.MedioEnvio);

        Assert.Equal<DateOnly?>(
            FechaEnvio,
            presupuesto.FechaEnvio);

        Assert.Equal<DateOnly?>(
            new DateOnly(2027, 1, 12),
            presupuesto.FechaVencimiento);

        // Documento comercial almacenado.
        Assert.Equal(
            "propuestas-comerciales/prueba.pdf",
            presupuesto.ReferenciaPdfComercial);

        Assert.Equal(
            "Propuesta comercial.pdf",
            presupuesto.NombrePdfComercial);

        Assert.Equal<DateTime?>(
            FechaConfirmacion.AddMinutes(30),
            presupuesto.FechaCargaPdfComercial);
    }
}