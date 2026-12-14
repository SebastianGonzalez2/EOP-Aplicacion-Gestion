using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T18 (US-018, RF-33, RF-34 y RF-36):
// Verificamos el registro del envío comercial,
// el cálculo del vencimiento y la conservación
// de los datos económicos previamente confirmados.
public class RegistroEnvioComercialTests
{
    private static readonly DateOnly FechaActual =
        new(2026, 12, 13);

    private static readonly DateTime FechaConfirmacion =
        new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

    private static Presupuesto CrearPresupuesto()
    {
        var presupuesto = new Presupuesto
        {
            Id = 1,
            NombreProyecto = "Instalación eléctrica",
            ResponsableId = 10,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.ParaRevisionInterna
        };

        presupuesto.ConfirmarDatosEconomicos(
            4000m,
            100m,
            40m,
            new DateOnly(2026, 12, 11),
            FechaConfirmacion);

        presupuesto.AsociarPdfComercial(
            "propuestas-comerciales/uno.pdf",
            "Propuesta comercial.pdf",
            FechaConfirmacion.AddMinutes(30));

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

    // ----- Registro del envío -----

    [Theory]
    [InlineData(MedioEnvioPresupuesto.CorreoElectronico)]
    [InlineData(MedioEnvioPresupuesto.WhatsApp)]
    public void RegistrarEnvio_GuardaLosDatosYCambiaElEstado(
        MedioEnvioPresupuesto medio)
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.RegistrarEnvio(
            medio,
            FechaActual,
            FechaActual);

        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            presupuesto.Estado);

        Assert.Equal<MedioEnvioPresupuesto?>(
            medio,
            presupuesto.MedioEnvio);

        Assert.Equal<DateOnly?>(
            FechaActual,
            presupuesto.FechaEnvio);

        Assert.Equal<DateOnly?>(
            new DateOnly(2027, 1, 12),
            presupuesto.FechaVencimiento);
    }

    [Fact]
    public void RegistrarEnvio_ConservaLosDatosEconomicos()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.WhatsApp,
            FechaActual,
            FechaActual);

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
    }

    [Fact]
    public void RegistrarEnvio_ConservaElPdfComercial()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.CorreoElectronico,
            FechaActual,
            FechaActual);

        Assert.Equal(
            "propuestas-comerciales/uno.pdf",
            presupuesto.ReferenciaPdfComercial);

        Assert.Equal(
            "Propuesta comercial.pdf",
            presupuesto.NombrePdfComercial);

        Assert.Equal<DateTime?>(
            FechaConfirmacion.AddMinutes(30),
            presupuesto.FechaCargaPdfComercial);

        Assert.True(presupuesto.PdfComercialVigente);
    }

    // ----- Estados y vigencia del PDF -----

    [Theory]
    [InlineData(EstadoPresupuesto.Borrador)]
    [InlineData(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public void RegistrarEnvio_EstadoNoPermitido_NoModificaDatos(
        EstadoPresupuesto estado)
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.Estado = estado;

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarEnvio(
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual,
                FechaActual));

        Assert.Equal(estado, presupuesto.Estado);

        Assert.Null(presupuesto.MedioEnvio);
        Assert.Null(presupuesto.FechaEnvio);
        Assert.Null(presupuesto.FechaVencimiento);
    }

    [Fact]
    public void RegistrarEnvio_SinPdf_SeRechaza()
    {
        var presupuesto = new Presupuesto
        {
            Estado = EstadoPresupuesto.ParaRevisionInterna,
            PlazoVigenciaDias = 30
        };

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarEnvio(
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual,
                FechaActual));

        ComprobarQueNoSeRegistroElEnvio(presupuesto);
    }

    [Fact]
    public void RegistrarEnvio_PdfDesactualizado_SeRechaza()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.MarcarPdfComercialDesactualizado();

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarEnvio(
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual,
                FechaActual));

        ComprobarQueNoSeRegistroElEnvio(presupuesto);
    }

    // ----- Validaciones de fechas y medio -----

    [Fact]
    public void RegistrarEnvio_MedioInvalido_SeRechaza()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        Assert.Throws<ArgumentException>(() =>
            presupuesto.RegistrarEnvio(
                (MedioEnvioPresupuesto)99,
                FechaActual,
                FechaActual));

        ComprobarQueNoSeRegistroElEnvio(presupuesto);
    }

    [Fact]
    public void RegistrarEnvio_FechaFutura_SeRechaza()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        Assert.Throws<ArgumentException>(() =>
            presupuesto.RegistrarEnvio(
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual.AddDays(1),
                FechaActual));

        ComprobarQueNoSeRegistroElEnvio(presupuesto);
    }

    [Fact]
    public void RegistrarEnvio_FechaAnteriorAlPdf_SeRechaza()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        Assert.Throws<ArgumentException>(() =>
            presupuesto.RegistrarEnvio(
                MedioEnvioPresupuesto.WhatsApp,
                new DateOnly(2026, 12, 11),
                FechaActual));

        ComprobarQueNoSeRegistroElEnvio(presupuesto);
    }

    [Fact]
    public void RegistrarEnvio_ElMismoDiaDeCargaDelPdf_SePermite()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        var fechaEnvio = new DateOnly(2026, 12, 12);

        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.WhatsApp,
            fechaEnvio,
            FechaActual);

        Assert.Equal<DateOnly?>(
            fechaEnvio,
            presupuesto.FechaEnvio);

        Assert.Equal<DateOnly?>(
            new DateOnly(2027, 1, 11),
            presupuesto.FechaVencimiento);
    }

    [Fact]
    public void RegistrarEnvio_UtilizaElDiaDeUruguay()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        // En UTC ya es 13 de diciembre,
        // pero en Uruguay todavía es 12 de diciembre.
        presupuesto.AsociarPdfComercial(
            "propuestas-comerciales/dos.pdf",
            "Propuesta actualizada.pdf",
            new DateTime(
                2026, 12, 13, 1, 0, 0,
                DateTimeKind.Utc));

        var fechaEnvio = new DateOnly(2026, 12, 12);

        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.WhatsApp,
            fechaEnvio,
            FechaActual);

        Assert.Equal<DateOnly?>(
            fechaEnvio,
            presupuesto.FechaEnvio);
    }

    [Fact]
    public void RegistrarEnvio_PlazoExcesivo_NoModificaDatos()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.PlazoVigenciaDias = int.MaxValue;

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarEnvio(
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual,
                FechaActual));

        ComprobarQueNoSeRegistroElEnvio(presupuesto);
    }

    [Fact]
    public void RegistrarEnvio_NoPermiteRegistrarDosVeces()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.WhatsApp,
            FechaActual,
            FechaActual);

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarEnvio(
                MedioEnvioPresupuesto.CorreoElectronico,
                FechaActual,
                FechaActual));

        Assert.Equal<MedioEnvioPresupuesto?>(
            MedioEnvioPresupuesto.WhatsApp,
            presupuesto.MedioEnvio);
    }

    // ----- Cálculo del vencimiento -----

    [Theory]
    [InlineData(1, 2026, 12, 14)]
    [InlineData(30, 2027, 1, 12)]
    [InlineData(60, 2027, 2, 11)]
    public void Vencimiento_SumaDiasCorridos(
        int plazo,
        int anio,
        int mes,
        int dia)
    {
        bool calculado =
            CalculadorVencimientoPresupuesto.IntentarCalcular(
                FechaActual,
                plazo,
                out DateOnly vencimiento);

        Assert.True(calculado);

        Assert.Equal(
            new DateOnly(anio, mes, dia),
            vencimiento);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void Vencimiento_PlazoInvalido_NoCalcula(int plazo)
    {
        bool calculado =
            CalculadorVencimientoPresupuesto.IntentarCalcular(
                FechaActual,
                plazo,
                out _);

        Assert.False(calculado);
    }

    [Fact]
    public void Vencimiento_PermiteLaFechaMaximaRepresentable()
    {
        DateOnly fechaEnvio = DateOnly.MaxValue.AddDays(-1);

        bool calculado =
            CalculadorVencimientoPresupuesto.IntentarCalcular(
                fechaEnvio,
                1,
                out DateOnly vencimiento);

        Assert.True(calculado);
        Assert.Equal(DateOnly.MaxValue, vencimiento);
    }

    // ----- Caso de uso -----

    [Theory]
    [InlineData(RolUsuario.Administrador)]
    [InlineData(RolUsuario.Supervisor)]
    public async Task UsuarioAutorizado_PuedeRegistrarEnvio(
        RolUsuario rol)
    {
        var repositorio = new RepositorioEnvioFalso();

        var casoDeUso = new RegistrarEnvioPresupuesto(
            repositorio,
            new RelojFijo());

        ResultadoRegistroEnvioPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(rol),
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual,
                true);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.Registrado,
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
        var repositorio = new RepositorioEnvioFalso();

        var casoDeUso = new RegistrarEnvioPresupuesto(
            repositorio,
            new RelojFijo());

        ResultadoRegistroEnvioPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(rol, activo),
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual,
                true);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.AccesoNoPermitido,
            resultado.Estado);

        Assert.Equal(0, repositorio.Llamadas);
    }

    [Fact]
    public async Task SinConfirmacionExplicita_NoRegistraEnvio()
    {
        var repositorio = new RepositorioEnvioFalso();

        var casoDeUso = new RegistrarEnvioPresupuesto(
            repositorio,
            new RelojFijo());

        ResultadoRegistroEnvioPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(RolUsuario.Supervisor),
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual,
                false);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.NotNull(resultado.MensajeError);
        Assert.Equal(0, repositorio.Llamadas);
    }

    [Theory]
    [InlineData(null)]
    [InlineData((MedioEnvioPresupuesto)99)]
    public async Task MedioInvalido_NoLlegaAlRepositorio(
        MedioEnvioPresupuesto? medio)
    {
        var repositorio = new RepositorioEnvioFalso();

        var casoDeUso = new RegistrarEnvioPresupuesto(
            repositorio,
            new RelojFijo());

        ResultadoRegistroEnvioPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(RolUsuario.Supervisor),
                medio,
                FechaActual,
                true);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.Equal(0, repositorio.Llamadas);
    }

    [Fact]
    public async Task SinFecha_NoLlegaAlRepositorio()
    {
        var repositorio = new RepositorioEnvioFalso();

        var casoDeUso = new RegistrarEnvioPresupuesto(
            repositorio,
            new RelojFijo());

        ResultadoRegistroEnvioPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(RolUsuario.Supervisor),
                MedioEnvioPresupuesto.WhatsApp,
                null,
                true);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.Equal(0, repositorio.Llamadas);
    }

    [Fact]
    public async Task FechaFutura_NoLlegaAlRepositorio()
    {
        var repositorio = new RepositorioEnvioFalso();

        var casoDeUso = new RegistrarEnvioPresupuesto(
            repositorio,
            new RelojFijo());

        ResultadoRegistroEnvioPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(RolUsuario.Supervisor),
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual.AddDays(1),
                true);

        Assert.Equal(
            EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.Equal(0, repositorio.Llamadas);
    }

    [Fact]
    public async Task CasoDeUso_RespetaElResultadoDelRepositorio()
    {
        var repositorio = new RepositorioEnvioFalso
        {
            Respuesta = new ResultadoRegistroEnvioPresupuesto(
                EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
                "El PDF comercial dejó de estar vigente.")
        };

        var casoDeUso = new RegistrarEnvioPresupuesto(
            repositorio,
            new RelojFijo());

        ResultadoRegistroEnvioPresupuesto resultado =
            await casoDeUso.EjecutarAsync(
                1,
                CrearUsuario(RolUsuario.Supervisor),
                MedioEnvioPresupuesto.WhatsApp,
                FechaActual,
                true);

        Assert.Equal(repositorio.Respuesta, resultado);
        Assert.Equal(1, repositorio.Llamadas);
    }

    [Fact]
    public async Task CasoDeUso_EnviaLaFechaActualDeUruguay()
    {
        var repositorio = new RepositorioEnvioFalso();

        var casoDeUso = new RegistrarEnvioPresupuesto(
            repositorio,
            new RelojFijo());

        await casoDeUso.EjecutarAsync(
            1,
            CrearUsuario(RolUsuario.Supervisor),
            MedioEnvioPresupuesto.WhatsApp,
            FechaActual,
            true);

        Assert.Equal<DateOnly?>(
            FechaActual,
            repositorio.FechaActualRecibida);
    }

    private static void ComprobarQueNoSeRegistroElEnvio(
        Presupuesto presupuesto)
    {
        Assert.Equal(
            EstadoPresupuesto.ParaRevisionInterna,
            presupuesto.Estado);

        Assert.Null(presupuesto.MedioEnvio);
        Assert.Null(presupuesto.FechaEnvio);
        Assert.Null(presupuesto.FechaVencimiento);
    }

    // ----- Reloj fijo -----

    private sealed class RelojFijo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            // En UTC ya es 14 de diciembre,
            // pero en Uruguay todavía es 13 de diciembre.
            return new DateTimeOffset(
                2026, 12, 14, 1, 0, 0,
                TimeSpan.Zero);
        }
    }

    // ----- Repositorio falso -----

    private sealed class RepositorioEnvioFalso
        : IRepositorioEnvioPresupuesto
    {
        public int Llamadas { get; private set; }

        public DateOnly? FechaActualRecibida { get; private set; }

        public ResultadoRegistroEnvioPresupuesto Respuesta
        {
            get;
            set;
        } = new(
            EstadoRegistroEnvioPresupuesto.Registrado);

        public Task<ResultadoRegistroEnvioPresupuesto> RegistrarEnvioAsync(
            int presupuestoId,
            Usuario usuario,
            MedioEnvioPresupuesto medioEnvio,
            DateOnly fechaEnvio,
            DateOnly fechaActual,
            CancellationToken cancellationToken = default)
        {
            Llamadas++;

            FechaActualRecibida = fechaActual;

            return Task.FromResult(Respuesta);
        }
    }
}