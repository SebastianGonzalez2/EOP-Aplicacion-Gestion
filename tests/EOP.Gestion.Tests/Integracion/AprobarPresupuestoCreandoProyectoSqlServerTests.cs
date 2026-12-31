using EOP.Gestion.Core.CasosDeUso.Proyectos;
using EOP.Gestion.Core.CasosDeUso.Usuarios;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Usuarios;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T27 (US-027, RF-35 y RF-52): la aprobación y la creación del proyecto como una sola operación,
// contra un SQL Server real porque depende de sus transacciones y bloqueos.
public sealed class AprobarPresupuestoCreandoProyectoSqlServerTests : IAsyncLifetime
{
    private const string NombreProyecto = "Planta solar";
    private const int ErrorTiempoDeBloqueoAgotado = 1222;

    // A las 01:30 UTC en Uruguay todavía es el día anterior.
    private static readonly DateTimeOffset Ahora = new(2026, 12, 16, 1, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Inicio = new(2027, 1, 11);
    private static readonly DateOnly Finalizacion = new(2027, 3, 11);

    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();

    private int _clienteId;
    private int _tipoProyectoId;
    private int _responsableId;
    private int _presupuestoId;
    private Usuario _supervisor = null!;

    public async Task InitializeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync();

        var cliente = new Cliente
        {
            Nombre = "Cliente de prueba S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456",
            Activo = true
        };

        Usuario responsable = CrearUsuario(RolUsuario.Operador);
        _supervisor = CrearUsuario(RolUsuario.Supervisor);

        contexto.AddRange(cliente, responsable, _supervisor);
        await contexto.SaveChangesAsync();

        _clienteId = cliente.Id;
        _responsableId = responsable.Id;
        _tipoProyectoId = (await contexto.TiposProyecto.SingleAsync(tipo => tipo.Nombre == "Obra")).Id;
        _presupuestoId = await CrearPresupuestoEnviadoAsync();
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

    // ---------- Operación completa ----------

    // S4-T24 (US-019, RF-35 y RF-36):
    // Si el presupuesto vence antes de confirmar la
    // aprobación, no se debe crear ningún proyecto.
    [TheoryConSqlServer]
    [InlineData(0)]
    [InlineData(1)]
    public async Task PresupuestoVencido_NoCreaProyectoYGuardaVencimiento(
        int diasDespuesDelVencimiento)
    {
        Presupuesto antes = await LeerPresupuestoAsync();

        // El presupuesto vence el 12/01/2027.
        // A las 03:00 UTC son las 00:00 en Uruguay.
        DateTimeOffset fechaActual = new DateTimeOffset(
            2027, 1, 12, 3, 0, 0, TimeSpan.Zero)
            .AddDays(diasDespuesDelVencimiento);

        using EopDbContext contexto = CrearContexto();

        ResultadoCreacionDerivada resultado =
            await CrearCasoDeUso(
                contexto,
                reloj: new RelojFijo(fechaActual))
            .EjecutarAsync(
                _presupuestoId,
                _supervisor.EntraObjectId,
                _responsableId,
                Inicio,
                Finalizacion);

        Assert.Equal(
            SituacionCreacionDerivada.PresupuestoVencido,
            resultado.Situacion);

        Assert.Null(resultado.Proyecto);

        await ComprobarQueNoCambioNadaAsync(
            EstadoPresupuesto.Vencido);

        Presupuesto despues = await LeerPresupuestoAsync();

        // El único dato que debe cambiar es el estado.
        Assert.Equal(
            ["Estado"],
            DatosDistintos(antes, despues));
    }

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Supervisor)]
    [InlineData(RolUsuario.Administrador)]
    public async Task DatosValidos_CreaElProyectoYApruebaElPresupuesto(RolUsuario rol)
    {
        await CambiarUsuarioAsync(_supervisor.Id, rol, activo: true);
        Presupuesto antes = await LeerPresupuestoAsync();

        ResultadoCreacionDerivada resultado = await AprobarAsync();

        Assert.Equal(SituacionCreacionDerivada.ProyectoCreado, resultado.Situacion);

        Proyecto proyecto = Assert.Single(await LeerProyectosAsync());

        Assert.Equal(
            (resultado.Proyecto!.Id, resultado.Proyecto.Codigo),
            (proyecto.Id, proyecto.Codigo));

        Assert.Equal("PRO-20261215-PLANTA SOLAR-0001", proyecto.Codigo);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, proyecto.Estado);

        Assert.Equal(
            (NombreProyecto, _clienteId, _tipoProyectoId, _responsableId, Inicio, Finalizacion),
            (proyecto.Nombre, proyecto.ClienteId, proyecto.TipoProyectoId, proyecto.ResponsableId,
                proyecto.FechaInicio, proyecto.FechaEstimadaFinalizacion));

        Assert.Equal(_responsableId, Assert.Single(proyecto.Participantes).UsuarioId);

        Presupuesto despues = await LeerPresupuestoAsync();

        Assert.Equal(
            (EstadoPresupuesto.Aprobado, (int?)proyecto.Id),
            (despues.Estado, despues.ProyectoId));

        // Lo único que cambia del presupuesto son esos dos datos: la confirmación económica, la
        // cotización, el PDF y el envío se conservan.
        Assert.Equal(["Estado", "ProyectoId"], DatosDistintos(antes, despues));
    }

    [FactConSqlServer]
    public async Task FinalizacionElMismoDiaDelInicio_SePermite()
    {
        ResultadoCreacionDerivada resultado = await AprobarAsync(finalizacion: Inicio);

        Assert.Equal(SituacionCreacionDerivada.ProyectoCreado, resultado.Situacion);
    }

    [FactConSqlServer]
    public async Task ElCorrelativo_EsElMismoQueUsaElAltaManual()
    {
        var manual = new Proyecto
        {
            Nombre = "Obra manual",
            ClienteId = _clienteId,
            TipoProyectoId = _tipoProyectoId,
            ResponsableId = _responsableId,
            FechaInicio = Inicio,
            FechaEstimadaFinalizacion = Finalizacion
        };

        using (EopDbContext contexto = CrearContexto())
        {
            var altaManual = new CrearProyecto(
                CrearPreparacion(contexto),
                new RepositorioProyectos(contexto));

            Assert.Empty(await altaManual.EjecutarAsync(manual));
        }

        ResultadoCreacionDerivada resultado = await AprobarAsync();

        Assert.Equal(
            (1, 2),
            (manual.NumeroCorrelativo, resultado.Proyecto!.NumeroCorrelativo));
    }

    // ---------- Validaciones: ninguna deja cambios ----------

    [TheoryConSqlServer]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResponsableInactivoOInexistente_NoGuardaNada(bool inexistente)
    {
        await CambiarUsuarioAsync(
            _responsableId,
            RolUsuario.Operador,
            activo: false);

        ResultadoCreacionDerivada resultado = await AprobarAsync(
            responsableId: inexistente ? 999_999 : _responsableId);

        Assert.Equal(
            nameof(Proyecto.ResponsableId),
            Assert.Single(resultado.Errores).Campo);

        await ComprobarQueNoCambioNadaAsync();
    }

    [TheoryConSqlServer]
    [InlineData("2027-01-11", "2027-01-10", nameof(Proyecto.FechaEstimadaFinalizacion))]
    [InlineData("0001-01-01", "2027-01-10", nameof(Proyecto.FechaInicio))]
    [InlineData("2027-01-11", "0001-01-01", nameof(Proyecto.FechaEstimadaFinalizacion))]
    public async Task FechasInvalidas_NoGuardanNada(
        string inicio,
        string finalizacion,
        string campo)
    {
        ResultadoCreacionDerivada resultado =
            await AprobarAsync(
                inicio: DateOnly.Parse(inicio),
                finalizacion: DateOnly.Parse(finalizacion));

        Assert.Equal(campo, Assert.Single(resultado.Errores).Campo);

        await ComprobarQueNoCambioNadaAsync();
    }

    [FactConSqlServer]
    public async Task ClienteInactivo_NoGuardaNadaNiLoReactiva_YPermiteReintentarAlReactivarlo()
    {
        await CambiarClienteAsync(activo: false);

        ResultadoCreacionDerivada rechazado = await AprobarAsync();

        Assert.Equal(
            SituacionCreacionDerivada.ClienteInactivo,
            rechazado.Situacion);

        await ComprobarQueNoCambioNadaAsync();

        using (EopDbContext contexto = CrearContexto())
        {
            Assert.False((await contexto.Clientes.SingleAsync()).Activo);
        }

        await CambiarClienteAsync(activo: true);

        Assert.Equal(
            SituacionCreacionDerivada.ProyectoCreado,
            (await AprobarAsync()).Situacion);
    }

    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.Borrador)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public async Task PresupuestoQueYaNoEsperaRespuesta_NoGuardaNada(
        EstadoPresupuesto estado)
    {
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Presupuestos.ExecuteUpdateAsync(
                c => c.SetProperty(p => p.Estado, estado));
        }

        ResultadoCreacionDerivada resultado = await AprobarAsync();

        Assert.Equal(
            SituacionCreacionDerivada.PresupuestoNoPendienteDeRespuesta,
            resultado.Situacion);

        await ComprobarQueNoCambioNadaAsync(estado);
    }

    [FactConSqlServer]
    public async Task PresupuestoInexistente_LoInformaSinGuardarNada()
    {
        ResultadoCreacionDerivada resultado =
            await AprobarAsync(presupuestoId: 999_999);

        Assert.Equal(
            SituacionCreacionDerivada.PresupuestoNoEncontrado,
            resultado.Situacion);

        await ComprobarQueNoCambioNadaAsync();
    }

    // El usuario pudo perder el permiso con el formulario abierto: cuenta lo que dice la base.
    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, true)]
    [InlineData(RolUsuario.Supervisor, false)]
    [InlineData(RolUsuario.Administrador, false)]
    public async Task UsuarioSinPermiso_NoGuardaNada(
        RolUsuario rol,
        bool activo)
    {
        await CambiarUsuarioAsync(_supervisor.Id, rol, activo);

        ResultadoCreacionDerivada resultado = await AprobarAsync();

        Assert.Equal(
            SituacionCreacionDerivada.AccesoNoPermitido,
            resultado.Situacion);

        await ComprobarQueNoCambioNadaAsync();
    }

    [TheoryConSqlServer]
    [InlineData(null)]
    [InlineData("identidad-desconocida")]
    public async Task IdentidadSinUsuarioDeEop_NoGuardaNada(
        string? entraObjectId)
    {
        using EopDbContext contexto = CrearContexto();

        ResultadoCreacionDerivada resultado = await CrearCasoDeUso(contexto)
            .EjecutarAsync(
                _presupuestoId,
                entraObjectId,
                _responsableId,
                Inicio,
                Finalizacion);

        Assert.Equal(
            SituacionCreacionDerivada.AccesoNoPermitido,
            resultado.Situacion);

        await ComprobarQueNoCambioNadaAsync();
    }

    // ---------- Reversión completa ----------

    // El error aparece en el último paso, con el proyecto y su participante ya insertados.
    [FactConSqlServer]
    public async Task SiLaBaseRechazaLaAprobacion_TampocoQuedaElProyecto_YSePuedeReintentar()
    {
        await EjecutarSqlAsync(
            "CREATE TRIGGER TR_FallaDePrueba ON Presupuestos AFTER UPDATE AS THROW 50001, 'Falla de prueba', 1;");

        SqlException excepcion =
            await Assert.ThrowsAsync<SqlException>(() => AprobarAsync());

        Assert.Equal(50001, excepcion.Number);

        await ComprobarQueNoCambioNadaAsync();

        await EjecutarSqlAsync("DROP TRIGGER TR_FallaDePrueba;");

        Assert.Equal(
            SituacionCreacionDerivada.ProyectoCreado,
            (await AprobarAsync()).Situacion);

        Assert.Single(await LeerProyectosAsync());
    }

    [FactConSqlServer]
    public async Task SiLaBaseRechazaElGuardadoDelProyecto_ElPresupuestoSiguePendiente()
    {
        await EjecutarSqlAsync(
            "CREATE TRIGGER TR_FallaDePrueba ON ParticipantesProyecto AFTER INSERT AS THROW 50001, 'Falla de prueba', 1;");

        await Assert.ThrowsAsync<DbUpdateException>(() => AprobarAsync());

        await ComprobarQueNoCambioNadaAsync();
    }

    [FactConSqlServer]
    public async Task SiNoSePuedeVincularElPresupuesto_SeDescartaElProyectoYaGuardado()
    {
        bool seHabiaGuardado = false;

        ResultadoCreacionDerivada resultado = await AprobarAsync(
            repositorioProyectos: contexto =>
                new RepositorioConPasoPosterior(contexto, async () =>
                {
                    // Dentro de la misma transacción, el presupuesto deja de cumplir las condiciones.
                    seHabiaGuardado = await contexto.Proyectos.AnyAsync();

                    await contexto.Presupuestos.ExecuteUpdateAsync(
                        c => c.SetProperty(
                            p => p.Estado,
                            EstadoPresupuesto.Cancelado));
                }));

        Assert.True(seHabiaGuardado);

        Assert.Equal(
            SituacionCreacionDerivada.NoCompletada,
            resultado.Situacion);

        await ComprobarQueNoCambioNadaAsync();
    }

    [FactConSqlServer]
    public async Task SiSeCancelaElPedidoAMitadDeCamino_NoQuedaNada()
    {
        using var cancelacion = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AprobarAsync(
            repositorioProyectos: contexto =>
                new RepositorioConPasoPosterior(
                    contexto,
                    () => cancelacion.CancelAsync()),
            cancellationToken: cancelacion.Token));

        await ComprobarQueNoCambioNadaAsync();
    }

    // ---------- Concurrencia ----------

    [FactConSqlServer]
    public async Task MuchosEnviosSimultaneos_CreanUnSoloProyecto()
    {
        ResultadoCreacionDerivada[] resultados =
            await Task.WhenAll(
                Enumerable.Range(0, 10)
                    .Select(_ => Task.Run(() => AprobarAsync())));

        Assert.Single(
            resultados,
            r => r.Situacion == SituacionCreacionDerivada.ProyectoCreado);

        Assert.Equal(
            9,
            resultados.Count(
                r => r.Situacion == SituacionCreacionDerivada.PresupuestoConProyecto));

        Proyecto proyecto = Assert.Single(await LeerProyectosAsync());

        Assert.Equal(
            proyecto.Id,
            (await LeerPresupuestoAsync()).ProyectoId);
    }

    [FactConSqlServer]
    public async Task PresupuestosDistintosALaVez_SeCompletanTodos()
    {
        int[] presupuestos =
        [
            _presupuestoId,
            await CrearPresupuestoEnviadoAsync(),
            await CrearPresupuestoEnviadoAsync()
        ];

        ResultadoCreacionDerivada[] resultados =
            await Task.WhenAll(
                presupuestos.Select(
                    id => Task.Run(() => AprobarAsync(presupuestoId: id))));

        Assert.All(
            resultados,
            r => Assert.Equal(
                SituacionCreacionDerivada.ProyectoCreado,
                r.Situacion));

        Assert.Equal(
            [1, 2, 3],
            (await LeerProyectosAsync())
                .Select(p => p.NumeroCorrelativo)
                .Order());
    }

    [FactConSqlServer]
    public async Task AprobarYRechazarALaVez_SoloUnaRespuestaQuedaRegistrada()
    {
        Task<ResultadoCreacionDerivada> aprobacion =
            Task.Run(() => AprobarAsync());

        Task<ResultadoRegistroRespuestaPresupuesto> rechazo =
            Task.Run(async () =>
            {
                using EopDbContext contexto = CrearContexto();

                // S4-T24: utilizamos un reloj fijo para evitar
                // que la prueba dependa de la fecha real.
                return await new RepositorioPresupuestos(
                    contexto,
                    new RelojFijo(Ahora)).RegistrarRespuestaAsync(
                        _presupuestoId,
                        _supervisor,
                        RespuestaClientePresupuesto.Rechazar,
                        MotivoRechazoPresupuesto.Otro);
            });

        bool seAprobo =
            (await aprobacion).Situacion ==
            SituacionCreacionDerivada.ProyectoCreado;

        bool seRechazo =
            (await rechazo).Estado ==
            EstadoRegistroRespuestaPresupuesto.Registrada;

        Assert.NotEqual(seAprobo, seRechazo);

        Presupuesto presupuesto = await LeerPresupuestoAsync();

        Assert.Equal(
            seAprobo
                ? EstadoPresupuesto.Aprobado
                : EstadoPresupuesto.Rechazado,
            presupuesto.Estado);

        Assert.Equal(
            seAprobo,
            presupuesto.ProyectoId.HasValue);

        Assert.Equal(
            seAprobo ? 1 : 0,
            (await LeerProyectosAsync()).Count);
    }

    // Una vez comprobados, el cliente, el responsable, el usuario y el presupuesto no pueden cambiar
    // hasta que la operación termine: el cambio que llega en el medio se queda esperando.
    [TheoryConSqlServer]
    [InlineData("cliente")]
    [InlineData("responsable")]
    [InlineData("usuario")]
    [InlineData("presupuesto")]
    public async Task LoYaComprobado_NoPuedeCambiarMientrasSeCompletaLaOperacion(
        string dato)
    {
        string cambio = dato switch
        {
            "cliente" => $"UPDATE Clientes SET Activo = 0 WHERE Id = {_clienteId}",
            "responsable" => $"UPDATE Usuarios SET Activo = 0 WHERE Id = {_responsableId}",
            "usuario" => $"UPDATE Usuarios SET Activo = 0 WHERE Id = {_supervisor.Id}",
            _ => $"UPDATE Presupuestos SET Estado = {(int)EstadoPresupuesto.Cancelado} WHERE Id = {_presupuestoId}"
        };

        SqlException? espera = null;

        ResultadoCreacionDerivada resultado = await AprobarAsync(
            repositorioProyectos: contexto =>
                new RepositorioConPasoPrevio(contexto, async () =>
                    espera = await Assert.ThrowsAsync<SqlException>(
                        () => EjecutarSqlAsync("SET LOCK_TIMEOUT 300; " + cambio))));

        Assert.Equal(
            ErrorTiempoDeBloqueoAgotado,
            espera!.Number);

        Assert.Equal(
            SituacionCreacionDerivada.ProyectoCreado,
            resultado.Situacion);
    }

    // ---------- Ayudas ----------

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>()
            .UseSqlServer(_cadenaConexion)
            .Options);

    private static PrepararProyectoNuevo CrearPreparacion(
        EopDbContext contexto) => new(
        new ConsultaReferenciasPresupuesto(contexto),
        new RepositorioUsuarios(contexto),
        new RelojFijo(Ahora));

    // S4-T24: podemos indicar la fecha actual para comprobar
    // el vencimiento sin depender del reloj del sistema.
    private static AprobarPresupuestoCreandoProyecto CrearCasoDeUso(
        EopDbContext contexto,
        IRepositorioProyectos? repositorioProyectos = null,
        TimeProvider? reloj = null) => new(
        new RepositorioPresupuestos(
            contexto,
            reloj ?? new RelojFijo(Ahora)),
        new VerificarUsuarioHabilitado(
            new RepositorioUsuarios(contexto)),
        new PrepararProyectoDerivado(
            new RepositorioConceptosPresupuesto(contexto),
            new ConsultaReferenciasPresupuesto(contexto),
            CrearPreparacion(contexto)),
        repositorioProyectos ?? new RepositorioProyectos(contexto));

    // Cada llamada usa su propio contexto, como si fuera un pedido distinto.
    private async Task<ResultadoCreacionDerivada> AprobarAsync(
        int? presupuestoId = null,
        int? responsableId = null,
        DateOnly? inicio = null,
        DateOnly? finalizacion = null,
        Func<EopDbContext, IRepositorioProyectos>? repositorioProyectos = null,
        CancellationToken cancellationToken = default)
    {
        using EopDbContext contexto = CrearContexto();

        return await CrearCasoDeUso(
            contexto,
            repositorioProyectos?.Invoke(contexto)).EjecutarAsync(
                presupuestoId ?? _presupuestoId,
                _supervisor.EntraObjectId,
                responsableId ?? _responsableId,
                inicio ?? Inicio,
                finalizacion ?? Finalizacion,
                cancellationToken);
    }

    private static Usuario CrearUsuario(RolUsuario rol) => new()
    {
        NombreCompleto = $"{rol} de prueba",
        CorreoCorporativo = $"{Guid.NewGuid():N}@eop.com.uy",
        EntraObjectId = Guid.NewGuid().ToString(),
        Rol = rol,
        Activo = true
    };

    private async Task<int> CrearPresupuestoEnviadoAsync()
    {
        var confirmacion = new DateTime(2026, 12, 12, 12, 0, 0);
        var envio = new DateOnly(2026, 12, 13);

        var presupuesto = new Presupuesto
        {
            NombreProyecto = NombreProyecto,
            ClienteId = _clienteId,
            TipoProyectoId = _tipoProyectoId,
            ResponsableId = _supervisor.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.ParaRevisionInterna,
            FechaCreacion = confirmacion.AddHours(-1)
        };

        presupuesto.ConfirmarDatosEconomicos(
            4000m,
            100m,
            40m,
            new DateOnly(2026, 12, 11),
            confirmacion);

        presupuesto.AsociarPdfComercial(
            "propuestas-comerciales/prueba.pdf",
            "Propuesta.pdf",
            confirmacion.AddMinutes(30));

        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.WhatsApp,
            envio,
            envio);

        using EopDbContext contexto = CrearContexto();

        await new RepositorioPresupuestos(contexto)
            .AgregarConCodigoAsignadoAsync(presupuesto);

        return presupuesto.Id;
    }

    private async Task<Presupuesto> LeerPresupuestoAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return await contexto.Presupuestos
            .AsNoTracking()
            .SingleAsync(p => p.Id == _presupuestoId);
    }

    private async Task<List<Proyecto>> LeerProyectosAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return await contexto.Proyectos
            .AsNoTracking()
            .Include(p => p.Participantes)
            .ToListAsync();
    }

    private static string[] DatosDistintos(
        Presupuesto antes,
        Presupuesto despues) =>
        [.. typeof(Presupuesto).GetProperties()
            .Where(propiedad =>
                !Equals(
                    propiedad.GetValue(antes),
                    propiedad.GetValue(despues)))
            .Select(propiedad => propiedad.Name)
            .Order(StringComparer.Ordinal)];

    private async Task ComprobarQueNoCambioNadaAsync(
        EstadoPresupuesto estado = EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)
    {
        Presupuesto presupuesto = await LeerPresupuestoAsync();

        Assert.Equal(
            (estado, (int?)null),
            (presupuesto.Estado, presupuesto.ProyectoId));

        Assert.True(presupuesto.PdfComercialVigente);

        Assert.Empty(await LeerProyectosAsync());

        using EopDbContext contexto = CrearContexto();

        Assert.Equal(
            0,
            await contexto.ParticipantesProyecto.CountAsync());
    }

    private async Task CambiarUsuarioAsync(
        int usuarioId,
        RolUsuario rol,
        bool activo)
    {
        using EopDbContext contexto = CrearContexto();

        await contexto.Usuarios
            .Where(u => u.Id == usuarioId)
            .ExecuteUpdateAsync(
                c => c
                    .SetProperty(u => u.Rol, rol)
                    .SetProperty(u => u.Activo, activo));
    }

    private async Task CambiarClienteAsync(bool activo)
    {
        using EopDbContext contexto = CrearContexto();

        await contexto.Clientes.ExecuteUpdateAsync(
            c => c.SetProperty(cliente => cliente.Activo, activo));
    }

    private async Task EjecutarSqlAsync(string sql)
    {
        // Sin pool, para que LOCK_TIMEOUT no quede puesto en una conexión que use otra prueba.
        var cadena = new SqlConnectionStringBuilder(_cadenaConexion)
        {
            Pooling = false
        };

        await using var conexion =
            new SqlConnection(cadena.ConnectionString);

        await conexion.OpenAsync();

        await using var comando =
            new SqlCommand(sql, conexion);

        await comando.ExecuteNonQueryAsync();
    }

    // El repositorio real, con un paso extra justo antes o justo después de guardar el proyecto.
    private class RepositorioInterceptado(
        EopDbContext contexto,
        Func<Task>? antes,
        Func<Task>? despues) : IRepositorioProyectos
    {
        private readonly RepositorioProyectos _real = new(contexto);

        public async Task AgregarConCodigoAsignadoAsync(
            Proyecto proyecto,
            CancellationToken cancellationToken = default)
        {
            await (antes?.Invoke() ?? Task.CompletedTask);

            await _real.AgregarConCodigoAsignadoAsync(
                proyecto,
                cancellationToken);

            await (despues?.Invoke() ?? Task.CompletedTask);
        }

        public Task<Proyecto?> ObtenerPorIdAsync(
            int proyectoId,
            CancellationToken cancellationToken = default) =>
            _real.ObtenerPorIdAsync(
                proyectoId,
                cancellationToken);

        public Task<Proyecto?> ObtenerConParticipantesAsync(
            int proyectoId,
            CancellationToken cancellationToken = default) =>
            _real.ObtenerConParticipantesAsync(
                proyectoId,
                cancellationToken);

        public Task<bool> ActualizarDatosGeneralesAsync(
            int proyectoId,
            int responsableIdComprobado,
            string nombre,
            int tipoProyectoId,
            DateOnly fechaInicio,
            DateOnly fechaEstimadaFinalizacion,
            CancellationToken cancellationToken = default) =>
            _real.ActualizarDatosGeneralesAsync(
                proyectoId,
                responsableIdComprobado,
                nombre,
                tipoProyectoId,
                fechaInicio,
                fechaEstimadaFinalizacion,
                cancellationToken);

        public Task<bool> ActualizarEstadoAsync(
            int proyectoId,
            int responsableIdComprobado,
            EstadoProyecto nuevoEstado,
            CancellationToken cancellationToken = default) =>
            _real.ActualizarEstadoAsync(
                proyectoId,
                responsableIdComprobado,
                nuevoEstado,
                cancellationToken);
    }

    private sealed class RepositorioConPasoPrevio(
        EopDbContext contexto,
        Func<Task> paso)
        : RepositorioInterceptado(contexto, paso, null);

    private sealed class RepositorioConPasoPosterior(
        EopDbContext contexto,
        Func<Task> paso)
        : RepositorioInterceptado(contexto, null, paso);
}