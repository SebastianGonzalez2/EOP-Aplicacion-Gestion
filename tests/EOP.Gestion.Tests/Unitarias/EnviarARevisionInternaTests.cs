using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T16 (US-017, RF-02, RF-32, RF-44, RF-73): enviar un presupuesto a revisión interna.
public class EnviarARevisionInternaTests
{
    private const int IdResponsable = 7;

    private static readonly DateTime Confirmacion = new(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Publicacion = new(2026, 11, 30);

    private static Presupuesto CrearListoParaRevision(
        EstadoPresupuesto estado = EstadoPresupuesto.Borrador)
    {
        var presupuesto = new Presupuesto
        {
            Id = 1,
            NombreProyecto = "Proyecto",
            ResponsableId = IdResponsable,
            Estado = estado
        };

        presupuesto.ConfirmarDatosEconomicos(6200m, 155m, 40m, Publicacion, Confirmacion);
        presupuesto.AsociarPdfComercial("propuestas-comerciales/uno.pdf", "Pres. 20261201 - Proyecto.pdf", Confirmacion.AddMinutes(30));

        return presupuesto;
    }

    private static Usuario CrearUsuario(RolUsuario rol, int id = 1, bool activo = true) => new()
    {
        Id = id,
        Rol = rol,
        Activo = activo,
        EntraObjectId = "entra-" + id
    };

    // ----- Estados -----

    [Theory]
    [InlineData(EstadoPresupuesto.Borrador, true)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente, true)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna, false)]
    [InlineData(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, false)]
    [InlineData(EstadoPresupuesto.Aprobado, false)]
    [InlineData(EstadoPresupuesto.Rechazado, false)]
    [InlineData(EstadoPresupuesto.Vencido, false)]
    [InlineData(EstadoPresupuesto.Cancelado, false)]
    public void SoloBorradorYSolicitudDeModificacionPermitenElEnvio(EstadoPresupuesto estado, bool permitido)
    {
        Assert.Equal(permitido, ReglasRevisionInternaPresupuesto.EstadoPermiteEnviarARevisionInterna(estado));

        EstadoEnviarARevisionInterna? motivo =
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(CrearListoParaRevision(estado));

        if (permitido)
        {
            Assert.Null(motivo);
        }
        else
        {
            Assert.Equal(EstadoEnviarARevisionInterna.EstadoNoPermitido, motivo);
        }
    }

    [Theory]
    [InlineData(EstadoPresupuesto.Borrador)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    public void PasarARevisionInterna_DesdeUnEstadoPermitido_CambiaElEstado(EstadoPresupuesto estado)
    {
        Presupuesto presupuesto = CrearListoParaRevision(estado);

        presupuesto.PasarARevisionInterna();

        Assert.Equal(EstadoPresupuesto.ParaRevisionInterna, presupuesto.Estado);
    }

    [Theory]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public void PasarARevisionInterna_DesdeOtroEstado_Lanza(EstadoPresupuesto estado)
    {
        Presupuesto presupuesto = CrearListoParaRevision(estado);

        Assert.Throws<InvalidOperationException>(presupuesto.PasarARevisionInterna);
        Assert.Equal(estado, presupuesto.Estado);
    }

    // ----- Datos confirmados y PDF -----

    [Fact]
    public void SinDatosConfirmados_SeRechaza()
    {
        var presupuesto = new Presupuesto { Estado = EstadoPresupuesto.Borrador };

        Assert.Equal(
            EstadoEnviarARevisionInterna.SinDatosConfirmados,
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    [Fact]
    public void ConfirmacionDesactualizada_SeRechaza()
    {
        Presupuesto presupuesto = CrearListoParaRevision();
        presupuesto.MarcarConfirmacionDesactualizada();

        Assert.Equal(
            EstadoEnviarARevisionInterna.ConfirmacionDesactualizada,
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    [Fact]
    public void SinPdf_SeRechaza()
    {
        var presupuesto = new Presupuesto { Estado = EstadoPresupuesto.Borrador };
        presupuesto.ConfirmarDatosEconomicos(6200m, 155m, 40m, Publicacion, Confirmacion);

        Assert.Equal(
            EstadoEnviarARevisionInterna.SinPdfVigente,
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    [Fact]
    public void PdfDesactualizadoAunConDatosReconfirmados_SeRechaza()
    {
        Presupuesto presupuesto = CrearListoParaRevision();

        // Se guardan cambios y después se vuelve a confirmar: el PDF sigue desactualizado.
        presupuesto.MarcarPdfComercialDesactualizado();
        presupuesto.ConfirmarDatosEconomicos(6700m, 167.5m, 40m, Publicacion, Confirmacion.AddHours(1));

        Assert.Equal(
            EstadoEnviarARevisionInterna.SinPdfVigente,
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    [Fact]
    public void PdfSustituidoDespuesDeLaModificacion_VuelveAPermitirElEnvio()
    {
        Presupuesto presupuesto = CrearListoParaRevision(EstadoPresupuesto.SolicitudDeModificacionDelCliente);

        presupuesto.MarcarPdfComercialDesactualizado();
        presupuesto.AsociarPdfComercial("propuestas-comerciales/dos.pdf", "Pres. 20261201 - Proyecto.pdf", Confirmacion.AddHours(2));

        Assert.Null(ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    // ----- Permisos (RF-73) -----

    [Theory]
    [InlineData(RolUsuario.Administrador, 1, true)]
    [InlineData(RolUsuario.Supervisor, 1, true)]
    [InlineData(RolUsuario.Operador, IdResponsable, true)]
    [InlineData(RolUsuario.Operador, 1, false)]
    public void Permisos_SegunRolYResponsabilidad(RolUsuario rol, int idUsuario, bool permitido)
    {
        Presupuesto presupuesto = CrearListoParaRevision();

        Assert.Equal(
            permitido,
            PermisosConceptosPresupuesto.PuedeEnviarARevisionInterna(presupuesto, CrearUsuario(rol, idUsuario)));
    }

    [Theory]
    [InlineData(RolUsuario.Administrador)]
    [InlineData(RolUsuario.Supervisor)]
    public void UsuarioInactivo_NoPuede(RolUsuario rol)
    {
        Presupuesto presupuesto = CrearListoParaRevision();

        Assert.False(PermisosConceptosPresupuesto.PuedeEnviarARevisionInterna(
            presupuesto, CrearUsuario(rol, activo: false)));
    }

    // ----- Caso de uso -----

    [Theory]
    [InlineData(RolUsuario.Administrador, 1)]
    [InlineData(RolUsuario.Supervisor, 1)]
    [InlineData(RolUsuario.Operador, IdResponsable)]
    public async Task UsuarioAutorizado_ConTodoEnOrden_EnviaARevision(RolUsuario rol, int idUsuario)
    {
        var escenario = new Escenario(CrearListoParaRevision());

        ResultadoEnviarARevisionInterna resultado =
            await escenario.CasoDeUso.EjecutarAsync(1, CrearUsuario(rol, idUsuario));

        Assert.Equal(EstadoEnviarARevisionInterna.Enviado, resultado.Estado);
        Assert.Null(resultado.MensajeError);
        Assert.Equal(1, escenario.Repositorio.Llamadas);
    }

    [Fact]
    public async Task OperadorNoResponsable_SeRechazaSinLlegarAlRepositorio()
    {
        var escenario = new Escenario(CrearListoParaRevision());

        ResultadoEnviarARevisionInterna resultado =
            await escenario.CasoDeUso.EjecutarAsync(1, CrearUsuario(RolUsuario.Operador, 99));

        Assert.Equal(EstadoEnviarARevisionInterna.AccesoNoPermitido, resultado.Estado);
        Assert.Equal(0, escenario.Repositorio.Llamadas);
    }

    [Fact]
    public async Task PresupuestoInexistente_Informa()
    {
        var escenario = new Escenario(null);

        ResultadoEnviarARevisionInterna resultado =
            await escenario.CasoDeUso.EjecutarAsync(1, CrearUsuario(RolUsuario.Administrador));

        Assert.Equal(EstadoEnviarARevisionInterna.PresupuestoNoEncontrado, resultado.Estado);
        Assert.Equal(0, escenario.Repositorio.Llamadas);
    }

    [Fact]
    public async Task CuandoNoSeCumplenLasCondiciones_NoSeLlamaAlRepositorio()
    {
        Presupuesto sinPdf = new() { Id = 1, Estado = EstadoPresupuesto.Borrador };
        sinPdf.ConfirmarDatosEconomicos(6200m, 155m, 40m, Publicacion, Confirmacion);

        var escenario = new Escenario(sinPdf);

        ResultadoEnviarARevisionInterna resultado =
            await escenario.CasoDeUso.EjecutarAsync(1, CrearUsuario(RolUsuario.Supervisor));

        Assert.Equal(EstadoEnviarARevisionInterna.SinPdfVigente, resultado.Estado);
        Assert.NotNull(resultado.MensajeError);
        Assert.Equal(0, escenario.Repositorio.Llamadas);
    }

    [Fact]
    public async Task CuandoElRepositorioDetectaUnCambio_InformaElMotivo()
    {
        var escenario = new Escenario(CrearListoParaRevision());
        escenario.Repositorio.Respuesta = EstadoEnviarARevisionInterna.SinPdfVigente;

        ResultadoEnviarARevisionInterna resultado =
            await escenario.CasoDeUso.EjecutarAsync(1, CrearUsuario(RolUsuario.Administrador));

        Assert.Equal(EstadoEnviarARevisionInterna.SinPdfVigente, resultado.Estado);
        Assert.Equal(
            EnviarARevisionInternaPresupuesto.ObtenerMensaje(EstadoEnviarARevisionInterna.SinPdfVigente),
            resultado.MensajeError);
    }

    [Fact]
    public async Task CuandoElRepositorioFalla_LaExcepcionNoSeOculta()
    {
        var escenario = new Escenario(CrearListoParaRevision());
        escenario.Repositorio.Excepcion = new InvalidOperationException("Falla de base de datos.");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => escenario.CasoDeUso.EjecutarAsync(1, CrearUsuario(RolUsuario.Administrador)));
    }

    [Fact]
    public void CadaResultadoRechazadoTieneMensaje()
    {
        foreach (EstadoEnviarARevisionInterna estado in Enum.GetValues<EstadoEnviarARevisionInterna>())
        {
            string? mensaje = EnviarARevisionInternaPresupuesto.ObtenerMensaje(estado);

            if (estado == EstadoEnviarARevisionInterna.Enviado)
            {
                Assert.Null(mensaje);
            }
            else
            {
                Assert.False(string.IsNullOrWhiteSpace(mensaje), estado.ToString());
            }
        }
    }

    private sealed class Escenario
    {
        public RepositorioPresupuestosFalso Repositorio { get; } = new();

        public EnviarARevisionInternaPresupuesto CasoDeUso { get; }

        public Escenario(Presupuesto? presupuesto)
        {
            CasoDeUso = new EnviarARevisionInternaPresupuesto(
                Repositorio, new RepositorioConceptosFalso(presupuesto));
        }
    }

    private sealed class RepositorioPresupuestosFalso : IRepositorioPresupuestos
    {
        public int Llamadas { get; private set; }

        public EstadoEnviarARevisionInterna Respuesta { get; set; } = EstadoEnviarARevisionInterna.Enviado;

        public Exception? Excepcion { get; set; }

        public Task<EstadoEnviarARevisionInterna> EnviarARevisionInternaSiCumpleAsync(
            int presupuestoId, Usuario usuario, CancellationToken cancellationToken = default)
        {
            Llamadas++;

            if (Excepcion != null)
            {
                throw Excepcion;
            }

            return Task.FromResult(Respuesta);
        }

        public Task AgregarConCodigoAsignadoAsync(Presupuesto presupuesto, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<bool> AsociarPdfComercialSiPuedeEditarAsync(
            Presupuesto presupuesto, Usuario usuario, string referencia, string nombreArchivo, DateTime fechaCargaUtc,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class RepositorioConceptosFalso(Presupuesto? presupuesto) : IRepositorioConceptosPresupuesto
    {
        public Task<Presupuesto?> ObtenerPresupuestoAsync(int presupuestoId, CancellationToken cancellationToken)
            => Task.FromResult(presupuesto);

        public Task<bool> PuedeEditarEnBaseAsync(int presupuestoId, Usuario usuario, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<BorradorPresupuestoDto?> ObtenerBorradorBaseAsync(int presupuestoId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<string?> ObtenerHuellaPersistidaAsync(int presupuestoId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ReferenciaCatalogoPresupuestoDto?> ObtenerReferenciaCatalogoAsync(
            int referenciaId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<string?> ObtenerNombreTipoConceptoAsync(int tipoId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ResultadoPersistenciaBorrador> GuardarBorradorSiPuedeEditarAsync(
            BorradorPresupuestoDto borrador, Usuario usuario, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ResultadoPersistenciaBorrador> ConfirmarDatosSiPuedeEditarAsync(
            BorradorPresupuestoDto borrador, DatosConfirmacionPresupuesto datosConfirmacion, Usuario usuario,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }
}
