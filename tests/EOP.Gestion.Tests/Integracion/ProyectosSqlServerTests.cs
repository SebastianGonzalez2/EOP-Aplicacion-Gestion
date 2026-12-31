using EOP.Gestion.Core.CasosDeUso.Proyectos;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Consultas.Presupuestos;
using EOP.Gestion.Infrastructure.Consultas.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Usuarios;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T03: la entidad Proyecto, su código interno y su correlativo global contra un SQL Server real.
// Las restricciones se prueban guardando directo con el contexto para verificar la defensa de la base.
public class ProyectosSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();

    private int _clienteId;
    private int _responsableId;
    private int _tipoProyectoId;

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
            Nombre = "Cliente de prueba",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var responsable = new Usuario
        {
            NombreCompleto = "Ana Pereira",
            CorreoCorporativo = "ana@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        var tipoProyecto = new TipoProyecto { Nombre = "Tipo de prueba" };

        contexto.AddRange(cliente, responsable, tipoProyecto);
        await contexto.SaveChangesAsync();

        _clienteId = cliente.Id;
        _responsableId = responsable.Id;
        _tipoProyectoId = tipoProyecto.Id;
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

    private Proyecto CrearProyecto(string nombre = "Instalación solar") => new()
    {
        Nombre = nombre,
        ClienteId = _clienteId,
        TipoProyectoId = _tipoProyectoId,
        ResponsableId = _responsableId,
        FechaInicio = new DateOnly(2026, 12, 14),
        FechaEstimadaFinalizacion = new DateOnly(2027, 2, 12),
        FechaCreacion = new DateTime(2026, 12, 7, 15, 30, 0)
    };

    // Un proyecto con código y correlativo ya puestos, para guardar directo sin pasar por el repositorio.
    private Proyecto CrearProyectoConCodigo(string codigo = "PRO-20261207-OBRA-0001", int correlativo = 1)
    {
        Proyecto proyecto = CrearProyecto("Obra");
        proyecto.Codigo = codigo;
        proyecto.NumeroCorrelativo = correlativo;

        return proyecto;
    }

    private static PrepararProyectoNuevo CrearPreparacion(EopDbContext contexto) => new(
        new ConsultaReferenciasPresupuesto(contexto),
        new RepositorioUsuarios(contexto),
        TimeProvider.System);

    private async Task<Proyecto> AgregarConContextoNuevoAsync(Proyecto proyecto)
    {
        using EopDbContext contexto = CrearContexto();
        await new RepositorioProyectos(contexto).AgregarConCodigoAsignadoAsync(proyecto);

        return proyecto;
    }

    private async Task GuardarDirectoAsync(Proyecto proyecto)
    {
        using EopDbContext contexto = CrearContexto();
        contexto.Proyectos.Add(proyecto);
        await contexto.SaveChangesAsync();
    }

    private async Task<int> ContarAsync()
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.Proyectos.CountAsync();
    }

    private async Task ComprobarQueLaBaseRechazaAsync(Proyecto proyecto, string motivoEsperado)
    {
        DbUpdateException excepcion = await Assert.ThrowsAsync<DbUpdateException>(() => GuardarDirectoAsync(proyecto));

        Assert.Contains(motivoEsperado, excepcion.GetBaseException().Message);
    }

    [FactConSqlServer]
    public async Task ProyectoValido_SeGuardaPendienteDeInicioConSuCodigoYSusDatos()
    {
        Proyecto guardado = await AgregarConContextoNuevoAsync(CrearProyecto());

        using EopDbContext contexto = CrearContexto();
        Proyecto leido = await contexto.Proyectos.SingleAsync();

        Assert.Equal(guardado.Id, leido.Id);
        Assert.Equal("PRO-20261207-INSTALACIÓN SOLAR-0001", leido.Codigo);
        Assert.Equal(1, leido.NumeroCorrelativo);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, leido.Estado);
        Assert.Equal(_clienteId, leido.ClienteId);
        Assert.Equal(_tipoProyectoId, leido.TipoProyectoId);
        Assert.Equal(_responsableId, leido.ResponsableId);
        Assert.Equal(new DateOnly(2026, 12, 14), leido.FechaInicio);
        Assert.Equal(new DateOnly(2027, 2, 12), leido.FechaEstimadaFinalizacion);
        Assert.Equal(new DateTime(2026, 12, 7, 15, 30, 0), leido.FechaCreacion);
    }

    [FactConSqlServer]
    public async Task ElCorrelativoEsGlobal_YNoSeReiniciaPorFechaNiNombre()
    {
        Proyecto primero = await AgregarConContextoNuevoAsync(CrearProyecto("Obra norte"));
        Proyecto segundo = CrearProyecto("Obra sur");
        segundo.FechaCreacion = new DateTime(2027, 1, 2, 12, 0, 0);
        await AgregarConContextoNuevoAsync(segundo);

        Assert.Equal([1, 2], [primero.NumeroCorrelativo, segundo.NumeroCorrelativo]);
        Assert.Equal("PRO-20270102-OBRA SUR-0002", segundo.Codigo);
    }

    [FactConSqlServer]
    public async Task ElCorrelativoDeProyectos_EsIndependienteDelDePresupuestos()
    {
        var presupuesto = new Presupuesto
        {
            NombreProyecto = "Obra",
            ClienteId = _clienteId,
            TipoProyectoId = _tipoProyectoId,
            ResponsableId = _responsableId,
            PlazoVigenciaDias = 30,
            FechaCreacion = new DateTime(2026, 12, 7, 15, 30, 0)
        };
        using (EopDbContext contexto = CrearContexto())
        {
            await new RepositorioPresupuestos(contexto).AgregarConCodigoAsignadoAsync(presupuesto);
        }

        Proyecto proyecto = await AgregarConContextoNuevoAsync(CrearProyecto());

        Assert.Equal(1, presupuesto.NumeroCorrelativo);
        Assert.Equal(1, proyecto.NumeroCorrelativo);
    }

    [FactConSqlServer]
    public async Task ElCodigoNoCambiaAlModificarDespuesElProyecto()
    {
        Proyecto guardado = await AgregarConContextoNuevoAsync(CrearProyecto("Nombre original"));

        using (EopDbContext contexto = CrearContexto())
        {
            Proyecto leido = await contexto.Proyectos.SingleAsync();
            leido.Nombre = "Nombre modificado";
            await contexto.SaveChangesAsync();
        }

        using EopDbContext contextoDeLectura = CrearContexto();
        Assert.Equal(guardado.Codigo, (await contextoDeLectura.Proyectos.SingleAsync()).Codigo);
    }

    [FactConSqlServer]
    public async Task MuchasAltasSimultaneas_RecibenCorrelativosTodosDistintos()
    {
        const int cantidadDeAltas = 25;

        Proyecto[] guardados = await Task.WhenAll(Enumerable.Range(0, cantidadDeAltas)
            .Select(_ => Task.Run(() => AgregarConContextoNuevoAsync(CrearProyecto("Misma obra")))));

        Assert.Equal(Enumerable.Range(1, cantidadDeAltas), guardados.Select(p => p.NumeroCorrelativo).Order());
        Assert.Equal(cantidadDeAltas, guardados.Select(p => p.Codigo).Distinct().Count());
    }

    [FactConSqlServer]
    public async Task DespuesDel9999_LaSecuenciaSeAgotaYNoSeGuardaNada()
    {
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.ExecuteSqlRawAsync($"ALTER SEQUENCE [{EopDbContext.NombreSecuenciaProyectos}] RESTART WITH 9999");
        }

        Proyecto ultimo = await AgregarConContextoNuevoAsync(CrearProyecto());
        SqlException excepcion = await Assert.ThrowsAsync<SqlException>(() => AgregarConContextoNuevoAsync(CrearProyecto()));

        Assert.EndsWith("-9999", ultimo.Codigo);
        Assert.Contains(EopDbContext.NombreSecuenciaProyectos, excepcion.Message);
        Assert.Equal(1, await ContarAsync());
    }

    [FactConSqlServer]
    public async Task NombreDe200Caracteres_EntraEnLaColumnaYEnElCodigo()
    {
        Proyecto guardado = await AgregarConContextoNuevoAsync(CrearProyecto(new string('a', 200)));

        Assert.Equal(218, guardado.Codigo.Length);
    }

    [FactConSqlServer]
    public async Task CodigoRepetido_LoRechazaElIndiceUnico()
    {
        await GuardarDirectoAsync(CrearProyectoConCodigo(correlativo: 1));

        await ComprobarQueLaBaseRechazaAsync(CrearProyectoConCodigo(correlativo: 2), "IX_Proyectos_Codigo");
    }

    [FactConSqlServer]
    public async Task CorrelativoRepetido_LoRechazaElIndiceUnico()
    {
        await GuardarDirectoAsync(CrearProyectoConCodigo());

        await ComprobarQueLaBaseRechazaAsync(CrearProyectoConCodigo("PRO-20261208-OTRA-0001"), "IX_Proyectos_NumeroCorrelativo");
    }

    [TheoryConSqlServer]
    [InlineData(0)]
    [InlineData(6)]
    public async Task EstadoQueNoEsUnoDeLosCinco_LoRechazaLaBase(int estado)
    {
        Proyecto proyecto = CrearProyectoConCodigo();
        proyecto.Estado = (EstadoProyecto)estado;

        await ComprobarQueLaBaseRechazaAsync(proyecto, "CK_Proyectos_EstadoValido");
    }

    [TheoryConSqlServer]
    [InlineData(0)]
    [InlineData(10000)]
    public async Task CorrelativoFueraDeCuatroCifras_LoRechazaLaBase(int correlativo)
    {
        await ComprobarQueLaBaseRechazaAsync(CrearProyectoConCodigo(correlativo: correlativo), "CK_Proyectos_CorrelativoDeCuatroCifras");
    }

    [FactConSqlServer]
    public async Task CrearProyecto_GuardaElProyectoYAlResponsableComoParticipante_YLaFichaLosConsulta()
    {
        Proyecto proyecto = CrearProyecto();
        using (EopDbContext contexto = CrearContexto())
        {
            var casoDeUso = new CrearProyecto(CrearPreparacion(contexto), new RepositorioProyectos(contexto));

            Assert.Empty(await casoDeUso.EjecutarAsync(proyecto));
        }

        using EopDbContext contextoDeLectura = CrearContexto();
        ParticipanteProyecto participante = await contextoDeLectura.ParticipantesProyecto.SingleAsync();
        ProyectoDetalleDto ficha = (await new ConsultarProyectoDetalle(contextoDeLectura).EjecutarAsync(proyecto.Id))!;

        Assert.Equal((proyecto.Id, _responsableId), (participante.ProyectoId, participante.UsuarioId));
        Assert.Equal(proyecto.Codigo, ficha.Codigo);
        Assert.Equal("Cliente de prueba", ficha.NombreCliente);
        Assert.Equal("Tipo de prueba", ficha.NombreTipoProyecto);
        Assert.Equal("Ana Pereira", ficha.NombreResponsable);
        Assert.Equal(["Ana Pereira"], ficha.NombresParticipantes);
    }

    // S4-T26: preparar no gasta números. El proyecto preparado por fuera del alta manual toma su
    // código recién al guardarse, de la misma secuencia y sin saltos.
    [FactConSqlServer]
    public async Task PrepararNoGastaCorrelativos_YLosDosCaminosDeCreacionCompartenLaSecuencia()
    {
        Proyecto manual = CrearProyecto("Obra manual");
        Proyecto preparado = CrearProyecto("Obra preparada");

        using (EopDbContext contexto = CrearContexto())
        {
            PrepararProyectoNuevo preparacion = CrearPreparacion(contexto);
            Assert.Empty(await preparacion.EjecutarAsync(preparado));
            Assert.Empty(await preparacion.EjecutarAsync(preparado));

            Assert.Empty(await new CrearProyecto(preparacion, new RepositorioProyectos(contexto)).EjecutarAsync(manual));
        }

        Assert.Equal(1, await ContarAsync());

        await AgregarConContextoNuevoAsync(preparado);

        Assert.Equal((1, 2), (manual.NumeroCorrelativo, preparado.NumeroCorrelativo));
        using EopDbContext contextoDeLectura = CrearContexto();
        Assert.Equal(1, await contextoDeLectura.ParticipantesProyecto.CountAsync(p => p.ProyectoId == preparado.Id));
    }

    [FactConSqlServer]
    public async Task Listado_TraeLosSieteDatosDeCadaProyectoConLosMasRecientesPrimero()
    {
        Proyecto anterior = await AgregarConContextoNuevoAsync(CrearProyecto("Obra anterior"));
        Proyecto reciente = CrearProyecto("Obra reciente");
        reciente.FechaCreacion = anterior.FechaCreacion.AddDays(1);
        reciente.Estado = EstadoProyecto.Cancelado;
        await AgregarConContextoNuevoAsync(reciente);

        using EopDbContext contexto = CrearContexto();
        List<ProyectoListadoDto> listado = await new ConsultarProyectos(contexto).EjecutarAsync();

        Assert.Equal(["Obra reciente", "Obra anterior"], listado.Select(p => p.Nombre));
        ProyectoListadoDto primero = listado[0];
        Assert.Equal(reciente.Codigo, primero.Codigo);
        Assert.Equal("Cliente de prueba", primero.NombreCliente);
        Assert.Equal(EstadoProyecto.Cancelado, primero.Estado);
        Assert.Equal("Tipo de prueba", primero.NombreTipoProyecto);
        Assert.Equal("Ana Pereira", primero.NombreResponsable);
        Assert.Equal(new DateOnly(2026, 12, 14), primero.FechaInicio);
    }

    [TheoryConSqlServer]
    [InlineData("SOLAR", new[] { "Instalación solar" })]
    [InlineData("instalación sol", new[] { "Instalación solar" })]
    [InlineData("100%", new[] { "Ahorro 100% LED" })]
    [InlineData("_", new string[0])]
    [InlineData("[a-z]", new string[0])]
    public async Task Busqueda_IgnoraMayusculasYTomaLosComodinesComoTextoComun(string busqueda, string[] esperados)
    {
        await AgregarConContextoNuevoAsync(CrearProyecto("Instalación solar"));
        await AgregarConContextoNuevoAsync(CrearProyecto("Ahorro 100% LED"));

        using EopDbContext contexto = CrearContexto();
        List<ProyectoListadoDto> listado = await new ConsultarProyectos(contexto).EjecutarAsync(nombre: busqueda);

        Assert.Equal(esperados, listado.Select(p => p.Nombre));
    }

    [FactConSqlServer]
    public async Task BusquedaYFiltrosCombinados_DevuelvenSoloLoQueCumpleTodoSinModificarNada()
    {
        Proyecto buscado = await AgregarConContextoNuevoAsync(CrearProyecto("Obra buscada"));
        await AgregarConContextoNuevoAsync(CrearProyecto("Obra distinta"));
        Proyecto cancelado = CrearProyecto("Obra buscada cancelada");
        cancelado.Estado = EstadoProyecto.Cancelado;
        await AgregarConContextoNuevoAsync(cancelado);

        using EopDbContext contexto = CrearContexto();
        var consulta = new ConsultarProyectos(contexto);
        List<ProyectoListadoDto> listado = await consulta.EjecutarAsync(
            "buscada", _clienteId, EstadoProyecto.PendienteDeInicio, _tipoProyectoId, _responsableId);

        Assert.Equal(buscado.Codigo, Assert.Single(listado).Codigo);
        Assert.Empty(await consulta.EjecutarAsync(clienteId: _clienteId + 1));
        Assert.Empty(await consulta.EjecutarAsync(tipoProyectoId: _tipoProyectoId + 1));
        Assert.Empty(await consulta.EjecutarAsync(responsableId: _responsableId + 1));
        Assert.Empty(contexto.ChangeTracker.Entries());
        Assert.Equal(3, await ContarAsync());
    }

    [FactConSqlServer]
    public async Task SiFallaElGuardadoDeUnParticipante_TampocoQuedaElProyecto()
    {
        Proyecto proyecto = CrearProyecto();
        proyecto.IncorporarParticipante(999_999);

        DbUpdateException excepcion = await Assert.ThrowsAsync<DbUpdateException>(() => AgregarConContextoNuevoAsync(proyecto));

        Assert.Contains("FK_ParticipantesProyecto_Usuarios", excepcion.GetBaseException().Message);
        Assert.Equal(0, await ContarAsync());
    }

    [FactConSqlServer]
    public async Task ActualizarEstado_GuardaCadaUnoDeLosCincoSinCambiarOtrosDatos()
    {
        Proyecto proyecto = await AgregarConContextoNuevoAsync(CrearProyecto());

        // Termina volviendo al estado inicial para recorrer también ese destino.
        foreach (EstadoProyecto estado in Enum.GetValues<EstadoProyecto>().Reverse())
        {
            using (EopDbContext contexto = CrearContexto())
            {
                Assert.True(await new RepositorioProyectos(contexto)
                    .ActualizarEstadoAsync(proyecto.Id, _responsableId, estado));
            }

            using EopDbContext contextoDeLectura = CrearContexto();
            Proyecto leido = (await new RepositorioProyectos(contextoDeLectura).ObtenerPorIdAsync(proyecto.Id))!;

            Assert.Equal(estado, leido.Estado);
            Assert.Equal(
                (proyecto.Codigo, proyecto.Nombre, _responsableId, proyecto.FechaCreacion),
                (leido.Codigo, leido.Nombre, leido.ResponsableId, leido.FechaCreacion));
        }
    }

    [FactConSqlServer]
    public async Task ActualizarEstado_SiCambioElResponsableONoExisteElProyecto_NoGuardaNada()
    {
        Proyecto proyecto = await AgregarConContextoNuevoAsync(CrearProyecto());

        using EopDbContext contexto = CrearContexto();
        var repositorio = new RepositorioProyectos(contexto);

        Assert.False(await repositorio.ActualizarEstadoAsync(proyecto.Id, _responsableId + 1, EstadoProyecto.Cancelado));
        Assert.False(await repositorio.ActualizarEstadoAsync(proyecto.Id + 1, _responsableId, EstadoProyecto.Cancelado));
        Assert.Equal(EstadoProyecto.PendienteDeInicio, (await repositorio.ObtenerPorIdAsync(proyecto.Id))!.Estado);
    }

    [FactConSqlServer]
    public async Task ParticipanteRepetido_LoRechazaLaClavePrimaria()
    {
        Proyecto proyecto = CrearProyecto();
        proyecto.IncorporarParticipante(_responsableId);
        await AgregarConContextoNuevoAsync(proyecto);

        using EopDbContext contexto = CrearContexto();
        contexto.ParticipantesProyecto.Add(new ParticipanteProyecto { ProyectoId = proyecto.Id, UsuarioId = _responsableId });
        DbUpdateException excepcion = await Assert.ThrowsAsync<DbUpdateException>(() => contexto.SaveChangesAsync());

        Assert.Contains("PK_ParticipantesProyecto", excepcion.GetBaseException().Message);
    }

    // Clientes y usuarios se inactivan, no se borran: la base no deja romper la relación.
    [TheoryConSqlServer]
    [InlineData("Clientes", "FK_Proyectos_Clientes")]
    [InlineData("TiposProyecto", "FK_Proyectos_TiposProyecto")]
    [InlineData("Responsable", "FK_")]
    [InlineData("Participante", "FK_ParticipantesProyecto_Usuarios")]
    public async Task BorrarUnRegistroQueUsaUnProyecto_LoRechazaLaBase(string registro, string restriccion)
    {
        int participanteId;
        using (EopDbContext contexto = CrearContexto())
        {
            var participante = new Usuario
            {
                NombreCompleto = "Bruno Díaz",
                CorreoCorporativo = "bruno@eop.com.uy",
                Rol = RolUsuario.Operador,
                Activo = true
            };
            contexto.Add(participante);
            await contexto.SaveChangesAsync();
            participanteId = participante.Id;
        }

        Proyecto proyecto = CrearProyecto();
        proyecto.IncorporarParticipante(_responsableId);
        proyecto.IncorporarParticipante(participanteId);
        await AgregarConContextoNuevoAsync(proyecto);

        using EopDbContext contextoDeBorrado = CrearContexto();
        Task<int> Borrar() => registro switch
        {
            "Clientes" => contextoDeBorrado.Clientes.Where(c => c.Id == _clienteId).ExecuteDeleteAsync(),
            "TiposProyecto" => contextoDeBorrado.TiposProyecto.Where(t => t.Id == _tipoProyectoId).ExecuteDeleteAsync(),
            "Responsable" => contextoDeBorrado.Usuarios.Where(u => u.Id == _responsableId).ExecuteDeleteAsync(),
            _ => contextoDeBorrado.Usuarios.Where(u => u.Id == participanteId).ExecuteDeleteAsync()
        };

        SqlException excepcion = await Assert.ThrowsAsync<SqlException>(Borrar);

        Assert.Contains(restriccion, excepcion.Message);
        Assert.Equal(1, await ContarAsync());
        Assert.Equal(2, await contextoDeBorrado.ParticipantesProyecto.CountAsync());
    }

    [Fact]
    public void EstadosDeProyecto_SonExactamenteLosCinco() =>
        Assert.Equal([1, 2, 3, 4, 5], Enum.GetValues<EstadoProyecto>().Select(e => (int)e));

    [TheoryConSqlServer]
    [InlineData("   ", "PRO-20261207-OBRA-0001", "CK_Proyectos_NombreNoVacio")]
    [InlineData("Obra", "   ", "CK_Proyectos_CodigoNoVacio")]
    public async Task TextosEnBlanco_LosRechazaLaBase(string nombre, string codigo, string restriccion)
    {
        Proyecto proyecto = CrearProyectoConCodigo(codigo);
        proyecto.Nombre = nombre;

        await ComprobarQueLaBaseRechazaAsync(proyecto, restriccion);
    }

    [TheoryConSqlServer]
    [InlineData("cliente")]
    [InlineData("tipo")]
    [InlineData("responsable")]
    public async Task RelacionConUnRegistroInexistente_LoRechazaLaClaveForanea(string relacion)
    {
        Proyecto proyecto = CrearProyecto();
        if (relacion == "cliente")
        {
            proyecto.ClienteId = 999_999;
        }
        else if (relacion == "tipo")
        {
            proyecto.TipoProyectoId = 999_999;
        }
        else
        {
            proyecto.ResponsableId = 999_999;
        }

        DbUpdateException excepcion = await Assert.ThrowsAsync<DbUpdateException>(() => AgregarConContextoNuevoAsync(proyecto));

        Assert.Contains("FK_Proyectos_", excepcion.GetBaseException().Message);
        Assert.Equal(0, await ContarAsync());
    }

    // S4-T25 (US-027): preparar el proyecto de un presupuesto no guarda ni gasta un correlativo.
    [FactConSqlServer]
    public async Task PrepararElProyectoDeUnPresupuesto_NoGuardaNadaNiConsumeElCorrelativo()
    {
        int presupuestoId = await CrearPresupuestoPendienteAsync();

        using (EopDbContext contexto = CrearContexto())
        {
            var preparacion = new PrepararProyectoDerivado(
                new RepositorioConceptosPresupuesto(contexto),
                new ConsultaReferenciasPresupuesto(contexto),
                CrearPreparacion(contexto));

            ResultadoCreacionDerivada resultado = await preparacion.EjecutarAsync(
                presupuestoId, _responsableId, new DateOnly(2026, 12, 14), new DateOnly(2027, 2, 12));

            Assert.Equal(SituacionCreacionDerivada.Disponible, resultado.Situacion);
            Assert.Empty(resultado.Errores);
            Proyecto proyecto = resultado.Proyecto!;
            Assert.Equal(
                ("Obra del presupuesto", _clienteId, _tipoProyectoId, EstadoProyecto.PendienteDeInicio, 0, ""),
                (proyecto.Nombre, proyecto.ClienteId, proyecto.TipoProyectoId, proyecto.Estado, proyecto.Id, proyecto.Codigo));
            Assert.Equal(_responsableId, Assert.Single(proyecto.Participantes).UsuarioId);
            Assert.False(contexto.ChangeTracker.HasChanges());
        }

        Assert.Equal(0, await ContarAsync());
        Assert.Equal(1, (await AgregarConContextoNuevoAsync(CrearProyecto())).NumeroCorrelativo);
    }

    [FactConSqlServer]
    public async Task DosPresupuestosNoPuedenCompartirProyecto()
    {
        int primero = await CrearPresupuestoPendienteAsync();
        int segundo = await CrearPresupuestoPendienteAsync();
        Proyecto proyecto = await AgregarConContextoNuevoAsync(CrearProyecto());
        await AsignarProyectoAsync(primero, proyecto.Id);

        DbUpdateException excepcion =
            await Assert.ThrowsAsync<DbUpdateException>(() => AsignarProyectoAsync(segundo, proyecto.Id));

        Assert.Contains("IX_Presupuestos_ProyectoId", excepcion.GetBaseException().Message);
    }

    private async Task<int> CrearPresupuestoPendienteAsync()
    {
        var presupuesto = new Presupuesto
        {
            NombreProyecto = "Obra del presupuesto",
            ClienteId = _clienteId,
            TipoProyectoId = _tipoProyectoId,
            ResponsableId = _responsableId,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            FechaCreacion = new DateTime(2026, 12, 1, 12, 0, 0)
        };

        using EopDbContext contexto = CrearContexto();
        await new RepositorioPresupuestos(contexto).AgregarConCodigoAsignadoAsync(presupuesto);

        return presupuesto.Id;
    }

    private async Task AsignarProyectoAsync(int presupuestoId, int proyectoId)
    {
        using EopDbContext contexto = CrearContexto();
        Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == presupuestoId);
        contexto.Entry(presupuesto).Property(p => p.ProyectoId).CurrentValue = proyectoId;
        await contexto.SaveChangesAsync();
    }


    [FactConSqlServer]
    public async Task ActualizarDatosGenerales_ModificaSoloLosCamposPermitidos()
    {
        Proyecto proyecto = CrearProyecto();

        proyecto.IncorporarParticipante(_responsableId);

        await AgregarConContextoNuevoAsync(proyecto);

        using EopDbContext contexto = CrearContexto();

        var repositorio = new RepositorioProyectos(contexto);

        int nuevoTipoId = await contexto.TiposProyecto
            .Where(tipo => tipo.Id != _tipoProyectoId)
            .Select(tipo => tipo.Id)
            .FirstAsync();

        bool resultado = await repositorio.ActualizarDatosGeneralesAsync(
            proyecto.Id,
            _responsableId,
            "Proyecto modificado",
            nuevoTipoId,
            new DateOnly(2027, 1, 10),
            new DateOnly(2027, 1, 20));

        Assert.True(resultado);

        Proyecto leido = (await repositorio
            .ObtenerConParticipantesAsync(proyecto.Id))!;

        Assert.Equal("Proyecto modificado", leido.Nombre);
        Assert.Equal(nuevoTipoId, leido.TipoProyectoId);
        Assert.Equal(new DateOnly(2027, 1, 10), leido.FechaInicio);
        Assert.Equal(new DateOnly(2027, 1, 20), leido.FechaEstimadaFinalizacion);

        Assert.Equal(proyecto.Codigo, leido.Codigo);
        Assert.Equal(proyecto.NumeroCorrelativo, leido.NumeroCorrelativo);
        Assert.Equal(proyecto.ClienteId, leido.ClienteId);
        Assert.Equal(proyecto.ResponsableId, leido.ResponsableId);
        Assert.Equal(proyecto.Estado, leido.Estado);
        Assert.Equal(proyecto.FechaCreacion, leido.FechaCreacion);

        Assert.Single(leido.Participantes);
        Assert.Equal(_responsableId, leido.Participantes[0].UsuarioId);

        Assert.Equal(1, await ContarAsync());
    }

    [FactConSqlServer]
    public async Task ActualizarDatosGenerales_SiNoCoincideElResponsable_NoGuardaCambios()
    {
        Proyecto proyecto = await AgregarConContextoNuevoAsync(CrearProyecto());

        using EopDbContext contexto = CrearContexto();

        var repositorio = new RepositorioProyectos(contexto);

        bool resultado = await repositorio.ActualizarDatosGeneralesAsync(
            proyecto.Id,
            _responsableId + 1,
            "Proyecto modificado",
            _tipoProyectoId,
            new DateOnly(2027, 1, 10),
            new DateOnly(2027, 1, 20));

        Assert.False(resultado);

        Proyecto leido = (await repositorio
            .ObtenerPorIdAsync(proyecto.Id))!;

        Assert.Equal(proyecto.Nombre, leido.Nombre);
        Assert.Equal(proyecto.TipoProyectoId, leido.TipoProyectoId);
        Assert.Equal(proyecto.FechaInicio, leido.FechaInicio);
        Assert.Equal(
            proyecto.FechaEstimadaFinalizacion,
            leido.FechaEstimadaFinalizacion);
    }

}
