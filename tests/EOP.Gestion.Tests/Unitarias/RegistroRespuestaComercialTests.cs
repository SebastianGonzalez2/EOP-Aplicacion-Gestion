using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T20 (US-019, RF-35 y RF-73):
// Verificamos las reglas de negocio, los permisos
// y la confirmación de las respuestas comerciales.
public class RegistroRespuestaComercialTests
{
    private static Presupuesto CrearPresupuesto()
    {
        var presupuesto = new Presupuesto
        {
            Id = 1,
            ResponsableId = 10,
            NombreProyecto = "Instalación eléctrica",
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.ParaRevisionInterna
        };

        presupuesto.ConfirmarDatosEconomicos(
            4000m,
            100m,
            40m,
            new DateOnly(2026, 12, 11),
            new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc));

        presupuesto.AsociarPdfComercial(
            "propuestas-comerciales/prueba.pdf",
            "Propuesta comercial.pdf",
            new DateTime(2026, 12, 12, 13, 0, 0, DateTimeKind.Utc));

        // Registramos primero el envío para obtener
        // un presupuesto pendiente de respuesta.
        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.WhatsApp,
            new DateOnly(2026, 12, 13),
            new DateOnly(2026, 12, 13));

        return presupuesto;
    }

    // ProyectoId todavía no tiene un método que lo asigne (lo agrega S4-T27): lo fijamos por reflexión.
    private static Presupuesto CrearPresupuestoConProyecto(int proyectoId)
    {
        Presupuesto presupuesto = CrearPresupuesto();

        typeof(Presupuesto)
            .GetProperty(nameof(Presupuesto.ProyectoId))!
            .SetValue(presupuesto, proyectoId);

        return presupuesto;
    }

    private static Usuario CrearUsuario(
        RolUsuario rol,
        bool activo = true)
    {
        return new Usuario
        {
            Id = 10,
            Rol = rol,
            Activo = activo
        };
    }

    // ----- Permisos -----

    [Theory]
    [InlineData(RolUsuario.Administrador, true, true)]
    [InlineData(RolUsuario.Supervisor, true, true)]
    [InlineData(RolUsuario.Operador, true, false)]
    [InlineData(RolUsuario.Administrador, false, false)]
    [InlineData(RolUsuario.Supervisor, false, false)]
    [InlineData(RolUsuario.Operador, false, false)]
    public void PermisosRespuesta_RespetaRolYEstadoDelUsuario(
        RolUsuario rol,
        bool activo,
        bool permitido)
    {
        Usuario usuario = CrearUsuario(rol, activo);

        Assert.Equal(
            permitido,
            PermisosConceptosPresupuesto.PuedeRegistrarRespuesta(usuario));
    }

    // ----- Estados permitidos -----

    [Theory]
    [InlineData(EstadoPresupuesto.Borrador, false)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna, false)]
    [InlineData(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, true)]
    [InlineData(EstadoPresupuesto.Aprobado, false)]
    [InlineData(EstadoPresupuesto.Rechazado, false)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente, false)]
    [InlineData(EstadoPresupuesto.Vencido, false)]
    [InlineData(EstadoPresupuesto.Cancelado, false)]
    public void EstadoPermiteRegistrarRespuesta_RespetaFlujo(
        EstadoPresupuesto estado,
        bool permitido)
    {
        Assert.Equal(
            permitido,
            ReglasRespuestaPresupuesto.EstadoPermiteRegistrarRespuesta(estado));
    }

    // ----- Rechazo -----

    [Theory]
    [InlineData(MotivoRechazoPresupuesto.PrecioElevado)]
    [InlineData(MotivoRechazoPresupuesto.FaltaDePresupuestoORecursos)]
    [InlineData(MotivoRechazoPresupuesto.ProyectoPostergadoONoPrioritario)]
    [InlineData(MotivoRechazoPresupuesto.SeleccionDeOtroProveedor)]
    [InlineData(MotivoRechazoPresupuesto.PropuestaNoSeAjustaALaNecesidad)]
    [InlineData(MotivoRechazoPresupuesto.FaltaDeAprobacionInterna)]
    [InlineData(MotivoRechazoPresupuesto.ClienteCuentaConOtraSolucion)]
    [InlineData(MotivoRechazoPresupuesto.Otro)]
    public void Rechazar_GuardaElEstadoYElMotivo(
        MotivoRechazoPresupuesto motivo)
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.RegistrarRespuesta(
            RespuestaClientePresupuesto.Rechazar,
            motivo);

        Assert.Equal(
            EstadoPresupuesto.Rechazado,
            presupuesto.Estado);

        Assert.Equal<MotivoRechazoPresupuesto?>(
            motivo,
            presupuesto.MotivoRechazo);

        Assert.Null(presupuesto.ProyectoId);

        Assert.True(presupuesto.PdfComercialVigente);
    }

    [Theory]
    [InlineData(null)]
    [InlineData((MotivoRechazoPresupuesto)0)]
    [InlineData((MotivoRechazoPresupuesto)99)]
    public void Rechazar_SinMotivoValido_NoModificaDatos(
        MotivoRechazoPresupuesto? motivo)
    {
        Presupuesto presupuesto = CrearPresupuesto();

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarRespuesta(
                RespuestaClientePresupuesto.Rechazar,
                motivo));

        ComprobarQueSiguePendiente(presupuesto);
    }

    // ----- Solicitud de modificación -----

    [Fact]
    public void SolicitudDeModificacion_CambiaEstadoYPermiteEditar()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.RegistrarRespuesta(
            RespuestaClientePresupuesto.SolicitudDeModificacion,
            null);

        Assert.Equal(
            EstadoPresupuesto.SolicitudDeModificacionDelCliente,
            presupuesto.Estado);

        Usuario responsable =
            CrearUsuario(RolUsuario.Operador);

        Assert.True(
            PermisosConceptosPresupuesto.PuedeEditar(
                presupuesto,
                responsable));

        Assert.Null(presupuesto.MotivoRechazo);
    }

    [Fact]
    public void SolicitudDeModificacion_ConservaDatosEconomicosYDesactualizaPdf()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.RegistrarRespuesta(
            RespuestaClientePresupuesto.SolicitudDeModificacion,
            null);

        // El PDF se conserva, pero deja de estar vigente.
        Assert.True(presupuesto.TienePdfComercial);

        Assert.True(presupuesto.PdfComercialDesactualizado);

        Assert.False(presupuesto.PdfComercialVigente);

        Assert.Equal(
            "propuestas-comerciales/prueba.pdf",
            presupuesto.ReferenciaPdfComercial);

        // La solicitud no modifica por sí sola
        // los valores económicos confirmados.
        Assert.Equal<decimal?>(
            4000m,
            presupuesto.TotalUYUConfirmado);

        Assert.Equal<decimal?>(
            100m,
            presupuesto.TotalUSDConfirmado);

        Assert.Equal<decimal?>(
            40m,
            presupuesto.CotizacionConfirmada);

        Assert.False(
            presupuesto.ConfirmacionDesactualizada);

        // Conservamos también los datos del último envío.
        Assert.Equal<MedioEnvioPresupuesto?>(
            MedioEnvioPresupuesto.WhatsApp,
            presupuesto.MedioEnvio);

        Assert.Equal<DateOnly?>(
            new DateOnly(2026, 12, 13),
            presupuesto.FechaEnvio);

        Assert.Equal<DateOnly?>(
            new DateOnly(2027, 1, 12),
            presupuesto.FechaVencimiento);
    }

    // ----- Aprobación -----

    [Fact]
    public void Aprobar_SinProyecto_NoApruebaPrematuramente()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarRespuesta(
                RespuestaClientePresupuesto.Aprobar,
                null));

        ComprobarQueSiguePendiente(presupuesto);

        Assert.Null(presupuesto.ProyectoId);
    }

    // S4-T23 (US-019 y RF-35): con proyecto asociado alcanza con pasar a Aprobado.
    [Fact]
    public void Aprobar_ConProyecto_PasaAAprobadoSinTocarElProyecto()
    {
        Presupuesto presupuesto = CrearPresupuestoConProyecto(7);

        presupuesto.RegistrarRespuesta(
            RespuestaClientePresupuesto.Aprobar,
            null);

        Assert.Equal(EstadoPresupuesto.Aprobado, presupuesto.Estado);
        Assert.Equal<int?>(7, presupuesto.ProyectoId);
        Assert.Null(presupuesto.MotivoRechazo);
        Assert.True(presupuesto.PdfComercialVigente);
    }

    [Fact]
    public void Aprobar_ConMotivoDeRechazo_NoModificaDatos()
    {
        Presupuesto presupuesto = CrearPresupuestoConProyecto(7);

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarRespuesta(
                RespuestaClientePresupuesto.Aprobar,
                MotivoRechazoPresupuesto.Otro));

        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            presupuesto.Estado);
    }

    // ----- Validaciones adicionales -----

    [Fact]
    public void RespuestaInvalida_NoModificaDatos()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarRespuesta(
                (RespuestaClientePresupuesto)99,
                null));

        ComprobarQueSiguePendiente(presupuesto);
    }

    [Theory]
    [InlineData(RespuestaClientePresupuesto.Aprobar)]
    [InlineData(RespuestaClientePresupuesto.SolicitudDeModificacion)]
    public void RespuestaDistintaDeRechazo_NoAdmiteMotivo(
        RespuestaClientePresupuesto respuesta)
    {
        Presupuesto presupuesto = CrearPresupuesto();

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarRespuesta(
                respuesta,
                MotivoRechazoPresupuesto.PrecioElevado));

        ComprobarQueSiguePendiente(presupuesto);
    }

    [Theory]
    [InlineData(RespuestaClientePresupuesto.Aprobar)]
    [InlineData(RespuestaClientePresupuesto.Rechazar)]
    [InlineData(RespuestaClientePresupuesto.SolicitudDeModificacion)]
    public void PresupuestoVencido_NoPermiteRegistrarRespuesta(
        RespuestaClientePresupuesto respuesta)
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.Estado = EstadoPresupuesto.Vencido;

        MotivoRechazoPresupuesto? motivo =
            respuesta == RespuestaClientePresupuesto.Rechazar
                ? MotivoRechazoPresupuesto.Otro
                : null;

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarRespuesta(respuesta, motivo));

        Assert.Equal(
            EstadoPresupuesto.Vencido,
            presupuesto.Estado);

        Assert.Null(presupuesto.MotivoRechazo);
    }

    [Fact]
    public void RegistrarRespuesta_NoPermiteResponderDosVeces()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.RegistrarRespuesta(
            RespuestaClientePresupuesto.Rechazar,
            MotivoRechazoPresupuesto.Otro);

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarRespuesta(
                RespuestaClientePresupuesto.SolicitudDeModificacion,
                null));

        Assert.Equal(
            EstadoPresupuesto.Rechazado,
            presupuesto.Estado);

        Assert.Equal<MotivoRechazoPresupuesto?>(
            MotivoRechazoPresupuesto.Otro,
            presupuesto.MotivoRechazo);
    }

    // ----- Caso de uso -----

    [Theory]
    [InlineData(RolUsuario.Administrador)]
    [InlineData(RolUsuario.Supervisor)]
    public async Task UsuarioAutorizado_PuedeRegistrarRespuesta(
        RolUsuario rol)
    {
        var repositorio = new RepositorioRespuestaFalso();

        var casoDeUso =
            new RegistrarRespuestaPresupuesto(repositorio);

        ResultadoRegistroRespuestaPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(rol),
                RespuestaClientePresupuesto.Rechazar,
                MotivoRechazoPresupuesto.Otro,
                true);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.Registrada,
            resultado.Estado);

        Assert.Equal(1, repositorio.Llamadas);
    }

    [Theory]
    [InlineData(RolUsuario.Operador, true)]
    [InlineData(RolUsuario.Supervisor, false)]
    [InlineData(RolUsuario.Administrador, false)]
    public async Task UsuarioSinPermiso_NoLlegaAlRepositorio(
        RolUsuario rol,
        bool activo)
    {
        var repositorio = new RepositorioRespuestaFalso();

        var casoDeUso =
            new RegistrarRespuestaPresupuesto(repositorio);

        ResultadoRegistroRespuestaPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(rol, activo),
                RespuestaClientePresupuesto.Rechazar,
                MotivoRechazoPresupuesto.Otro,
                true);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.AccesoNoPermitido,
            resultado.Estado);

        Assert.Equal(0, repositorio.Llamadas);
    }

    [Theory]
    [InlineData(RespuestaClientePresupuesto.Aprobar)]
    [InlineData(RespuestaClientePresupuesto.Rechazar)]
    [InlineData(RespuestaClientePresupuesto.SolicitudDeModificacion)]
    public async Task SinConfirmacion_NoLlegaAlRepositorio(
        RespuestaClientePresupuesto respuesta)
    {
        var repositorio = new RepositorioRespuestaFalso();

        var casoDeUso =
            new RegistrarRespuestaPresupuesto(repositorio);

        MotivoRechazoPresupuesto? motivo =
            respuesta == RespuestaClientePresupuesto.Rechazar
                ? MotivoRechazoPresupuesto.Otro
                : null;

        ResultadoRegistroRespuestaPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(RolUsuario.Supervisor),
                respuesta,
                motivo,
                false);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.Equal(0, repositorio.Llamadas);
    }

    [Theory]
    [InlineData(null)]
    [InlineData((MotivoRechazoPresupuesto)99)]
    public async Task RechazoSinMotivoValido_NoLlegaAlRepositorio(
        MotivoRechazoPresupuesto? motivo)
    {
        var repositorio = new RepositorioRespuestaFalso();

        var casoDeUso =
            new RegistrarRespuestaPresupuesto(repositorio);

        ResultadoRegistroRespuestaPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(RolUsuario.Supervisor),
                RespuestaClientePresupuesto.Rechazar,
                motivo,
                true);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.Equal(0, repositorio.Llamadas);
    }

    [Theory]
    [InlineData(null)]
    [InlineData((RespuestaClientePresupuesto)99)]
    public async Task RespuestaInvalida_NoLlegaAlRepositorio(
        RespuestaClientePresupuesto? respuesta)
    {
        var repositorio = new RepositorioRespuestaFalso();

        var casoDeUso =
            new RegistrarRespuestaPresupuesto(repositorio);

        ResultadoRegistroRespuestaPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(RolUsuario.Supervisor),
                respuesta,
                null,
                true);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.Equal(0, repositorio.Llamadas);
    }

    [Fact]
    public async Task AprobarSinProyecto_DevuelveResultadoParaCrearProyecto()
    {
        var repositorio = new RepositorioRespuestaFalso
        {
            EstadoResultado =
                EstadoRegistroRespuestaPresupuesto.RequiereCrearProyecto
        };

        var casoDeUso =
            new RegistrarRespuestaPresupuesto(repositorio);

        ResultadoRegistroRespuestaPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(RolUsuario.Supervisor),
                RespuestaClientePresupuesto.Aprobar,
                null,
                true);

        Assert.Equal(
            EstadoRegistroRespuestaPresupuesto.RequiereCrearProyecto,
            resultado.Estado);

        Assert.Equal(1, repositorio.Llamadas);
    }

    // ----- Métodos auxiliares -----

    private static void ComprobarQueSiguePendiente(
        Presupuesto presupuesto)
    {
        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            presupuesto.Estado);

        Assert.Null(presupuesto.MotivoRechazo);

        Assert.True(presupuesto.PdfComercialVigente);
    }

    // Utilizamos un repositorio falso para comprobar
    // el caso de uso sin conectarnos a SQL Server.
    private class RepositorioRespuestaFalso
        : IRepositorioRespuestaPresupuesto
    {
        public int Llamadas { get; private set; }

        public EstadoRegistroRespuestaPresupuesto EstadoResultado
        {
            get;
            set;
        } = EstadoRegistroRespuestaPresupuesto.Registrada;

        public Task<ResultadoRegistroRespuestaPresupuesto>
            RegistrarRespuestaAsync(
                int presupuestoId,
                Usuario usuario,
                RespuestaClientePresupuesto respuesta,
                MotivoRechazoPresupuesto? motivoRechazo,
                CancellationToken cancellationToken = default)
        {
            Llamadas++;

            return Task.FromResult(
                new ResultadoRegistroRespuestaPresupuesto(
                    EstadoResultado));
        }
    }
}