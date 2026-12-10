using EOP.Gestion.Core.CasosDeUso.Proyectos;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Usuarios;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T05: reglas del caso de uso de alta manual de proyectos (US-026, RF-48 y RF-56).
public sealed class CrearProyectoTests : IDisposable
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 8, 1, 30, 0, TimeSpan.Zero);

    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly EopDbContext _contexto;
    private readonly Cliente _cliente;
    private readonly Usuario _responsable;
    private readonly int _tipoProyectoId;

    public CrearProyectoTests()
    {
        _conexion.Open();
        _contexto = new EopDbContext(new DbContextOptionsBuilder<EopDbContext>().UseSqlite(_conexion).Options);
        _contexto.Database.EnsureCreated();

        _cliente = new Cliente
        {
            Nombre = "Cliente de prueba",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456",
            Activo = true
        };
        _responsable = new Usuario
        {
            NombreCompleto = "Ana Pereira",
            CorreoCorporativo = "ana@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        _contexto.AddRange(_cliente, _responsable);
        _contexto.SaveChanges();

        _tipoProyectoId = _contexto.TiposProyecto.First().Id;
    }

    public void Dispose()
    {
        _contexto.Dispose();
        _conexion.Dispose();
    }

    private PrepararProyectoNuevo CrearPreparacion() => new(
        new ConsultaReferenciasPresupuesto(_contexto),
        new RepositorioUsuarios(_contexto),
        new RelojFijo(Ahora));

    private CrearProyecto CrearCasoDeUso() => new(
        CrearPreparacion(),
        new RepositorioProyectosSinSecuencia(_contexto));

    private Proyecto CrearProyectoValido() => new()
    {
        Nombre = "Instalación solar",
        ClienteId = _cliente.Id,
        TipoProyectoId = _tipoProyectoId,
        ResponsableId = _responsable.Id,
        FechaInicio = new DateOnly(2026, 12, 10),
        FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20)
    };

    [Fact]
    public async Task DatosValidos_CompletaLoQuePoneElSistemaYGuardaAlResponsableComoUnicoParticipante()
    {
        Proyecto proyecto = CrearProyectoValido();
        proyecto.Nombre = "  Instalación solar  ";
        proyecto.Estado = EstadoProyecto.Finalizado;
        proyecto.FechaCreacion = new DateTime(2000, 1, 1);

        var errores = await CrearCasoDeUso().EjecutarAsync(proyecto);

        Assert.Empty(errores);
        _contexto.ChangeTracker.Clear();
        Proyecto guardado = await _contexto.Proyectos.Include(p => p.Participantes).SingleAsync();
        Assert.Equal("Instalación solar", guardado.Nombre);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, guardado.Estado);
        Assert.Equal(Ahora.UtcDateTime, guardado.FechaCreacion);
        // A las 01:30 UTC en Uruguay todavía es el día anterior.
        Assert.StartsWith("PRO-20261207-", guardado.Codigo);
        Assert.Equal(_responsable.Id, Assert.Single(guardado.Participantes).UsuarioId);
    }

    // S4-T26: la preparación es lo que va a reutilizar la aprobación de presupuestos (US-027),
    // que necesita decidir ella cuándo guardar.
    [Fact]
    public async Task Preparar_DatosValidos_DejaElProyectoListoSinGuardarloNiAsignarleCodigo()
    {
        Proyecto proyecto = CrearProyectoValido();
        proyecto.Nombre = "  Instalación solar  ";
        proyecto.Estado = EstadoProyecto.Finalizado;

        var errores = await CrearPreparacion().EjecutarAsync(proyecto);

        Assert.Empty(errores);
        Assert.Equal("Instalación solar", proyecto.Nombre);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, proyecto.Estado);
        Assert.Equal(Ahora.UtcDateTime, proyecto.FechaCreacion);
        Assert.Equal(_responsable.Id, Assert.Single(proyecto.Participantes).UsuarioId);

        Assert.Equal((0, 0, string.Empty), (proyecto.Id, proyecto.NumeroCorrelativo, proyecto.Codigo));
        // Tampoco queda anotado en el contexto: un SaveChanges ajeno no puede guardarlo sin querer.
        Assert.Equal(EntityState.Detached, _contexto.Entry(proyecto).State);
        Assert.Equal(0, await _contexto.SaveChangesAsync());
        Assert.Equal(0, await _contexto.Proyectos.CountAsync());
    }

    [Fact]
    public async Task Preparar_DosVecesElMismoProyecto_NoRepiteAlResponsableComoParticipante()
    {
        Proyecto proyecto = CrearProyectoValido();
        PrepararProyectoNuevo preparacion = CrearPreparacion();

        Assert.Empty(await preparacion.EjecutarAsync(proyecto));
        Assert.Empty(await preparacion.EjecutarAsync(proyecto));

        Assert.Equal(_responsable.Id, Assert.Single(proyecto.Participantes).UsuarioId);
    }

    [Fact]
    public async Task Preparar_ConErrores_DejaElProyectoComoEstaba()
    {
        Proyecto proyecto = CrearProyectoValido();
        proyecto.Nombre = "  Instalación solar  ";
        proyecto.Estado = EstadoProyecto.Finalizado;
        proyecto.ClienteId = 9999;

        var errores = await CrearPreparacion().EjecutarAsync(proyecto);

        Assert.Equal(nameof(Proyecto.ClienteId), Assert.Single(errores).Campo);
        Assert.Equal("  Instalación solar  ", proyecto.Nombre);
        Assert.Equal(EstadoProyecto.Finalizado, proyecto.Estado);
        Assert.Equal(default, proyecto.FechaCreacion);
        Assert.Empty(proyecto.Participantes);
    }

    [Fact]
    public void IncorporarParticipante_NoRepiteAlMismoUsuario()
    {
        var proyecto = new Proyecto();

        proyecto.IncorporarParticipante(7);
        proyecto.IncorporarParticipante(7);
        proyecto.IncorporarParticipante(8);

        Assert.Equal([7, 8], proyecto.Participantes.Select(p => p.UsuarioId));
    }

    [Theory]
    [InlineData("nombre vacío", nameof(Proyecto.Nombre))]
    [InlineData("nombre largo", nameof(Proyecto.Nombre))]
    [InlineData("sin fecha de inicio", nameof(Proyecto.FechaInicio))]
    [InlineData("sin fecha de finalización", nameof(Proyecto.FechaEstimadaFinalizacion))]
    [InlineData("termina antes de empezar", nameof(Proyecto.FechaEstimadaFinalizacion))]
    [InlineData("cliente inexistente", nameof(Proyecto.ClienteId))]
    [InlineData("cliente inactivo", nameof(Proyecto.ClienteId))]
    [InlineData("tipo inexistente", nameof(Proyecto.TipoProyectoId))]
    [InlineData("responsable inexistente", nameof(Proyecto.ResponsableId))]
    [InlineData("responsable inactivo", nameof(Proyecto.ResponsableId))]
    public async Task DatoInvalido_InformaElCampoYNoGuardaNada(string caso, string campo)
    {
        Proyecto proyecto = CrearProyectoValido();
        switch (caso)
        {
            case "nombre vacío": proyecto.Nombre = "   "; break;
            case "nombre largo": proyecto.Nombre = new string('a', 201); break;
            case "sin fecha de inicio": proyecto.FechaInicio = default; break;
            case "sin fecha de finalización": proyecto.FechaEstimadaFinalizacion = default; break;
            case "termina antes de empezar": proyecto.FechaEstimadaFinalizacion = proyecto.FechaInicio.AddDays(-1); break;
            case "cliente inexistente": proyecto.ClienteId = 9999; break;
            case "cliente inactivo": _cliente.Activo = false; break;
            case "tipo inexistente": proyecto.TipoProyectoId = 9999; break;
            case "responsable inexistente": proyecto.ResponsableId = 9999; break;
            case "responsable inactivo": _responsable.Activo = false; break;
        }

        await _contexto.SaveChangesAsync();

        var errores = await CrearCasoDeUso().EjecutarAsync(proyecto);

        Assert.Equal(campo, Assert.Single(errores).Campo);
        Assert.Equal(0, await _contexto.Proyectos.CountAsync());
        Assert.Equal(0, await _contexto.ParticipantesProyecto.CountAsync());
    }

    [Fact]
    public async Task TerminarElMismoDiaQueEmpieza_EsValido()
    {
        Proyecto proyecto = CrearProyectoValido();
        proyecto.FechaEstimadaFinalizacion = proyecto.FechaInicio;

        Assert.Empty(await CrearCasoDeUso().EjecutarAsync(proyecto));
    }

    [Fact]
    public async Task VariosDatosInvalidos_SeInformanTodosJuntos()
    {
        Proyecto proyecto = CrearProyectoValido();
        proyecto.FechaEstimadaFinalizacion = proyecto.FechaInicio.AddDays(-1);
        proyecto.ClienteId = 9999;

        var errores = await CrearCasoDeUso().EjecutarAsync(proyecto);

        Assert.Equal(2, errores.Count);
        Assert.Contains(errores, e => e.Mensaje == ValidadorFechasProyecto.MensajeFinalizacionAnteriorAlInicio);
    }
}
