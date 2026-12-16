using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T24 (US-019, RF-35 y RF-36):
// Verificamos la regla de vencimiento y el cambio
// de estado sin depender de una base de datos.
public class CalculadorVencimientoPresupuestoTests
{
    private static readonly DateOnly FechaEnvio =
        new(2026, 12, 13);

    private static readonly DateOnly FechaVencimiento =
        new(2027, 1, 12);

    private static Presupuesto CrearPresupuestoEnviado()
    {
        var presupuesto = new Presupuesto
        {
            Id = 1,
            NombreProyecto = "Proyecto de prueba",
            ResponsableId = 10,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.ParaRevisionInterna
        };

        var fechaConfirmacion = new DateTime(
            2026, 12, 12, 12, 0, 0,
            DateTimeKind.Utc);

        presupuesto.ConfirmarDatosEconomicos(
            4000m,
            100m,
            40m,
            new DateOnly(2026, 12, 11),
            fechaConfirmacion);

        presupuesto.AsociarPdfComercial(
            "propuestas-comerciales/prueba.pdf",
            "Propuesta comercial.pdf",
            fechaConfirmacion.AddMinutes(30));

        presupuesto.RegistrarEnvio(
            MedioEnvioPresupuesto.WhatsApp,
            FechaEnvio,
            FechaEnvio);

        return presupuesto;
    }

    // Comprobamos el día anterior, el mismo día
    // y el día posterior al vencimiento.
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void EstaVencido_ComparaCorrectamenteLasFechas(
        int diferenciaDias,
        bool resultadoEsperado)
    {
        Presupuesto presupuesto =
            CrearPresupuestoEnviado();

        DateOnly fechaActual =
            FechaVencimiento.AddDays(diferenciaDias);

        bool resultado =
            CalculadorVencimientoPresupuesto.EstaVencido(
                presupuesto,
                fechaActual);

        Assert.Equal(resultadoEsperado, resultado);

        // La comprobación no modifica la entidad.
        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            presupuesto.Estado);
    }

    // Solamente pueden vencer los presupuestos
    // enviados y pendientes de respuesta.
    [Theory]
    [InlineData(EstadoPresupuesto.Borrador)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public void OtrosEstados_NoCambianAVencido(
        EstadoPresupuesto estado)
    {
        Presupuesto presupuesto =
            CrearPresupuestoEnviado();

        presupuesto.Estado = estado;

        bool resultado =
            presupuesto.MarcarVencidoSiCorresponde(
                FechaVencimiento.AddDays(1));

        Assert.False(resultado);

        Assert.Equal(estado, presupuesto.Estado);
    }

    [Fact]
    public void SinFechaDeVencimiento_NoCambiaEstado()
    {
        var presupuesto = new Presupuesto
        {
            Estado =
                EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente
        };

        bool resultado =
            presupuesto.MarcarVencidoSiCorresponde(
                FechaVencimiento);

        Assert.False(resultado);

        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            presupuesto.Estado);
    }

    [Fact]
    public void AntesDelVencimiento_NoCambiaEstado()
    {
        Presupuesto presupuesto =
            CrearPresupuestoEnviado();

        bool resultado =
            presupuesto.MarcarVencidoSiCorresponde(
                FechaVencimiento.AddDays(-1));

        Assert.False(resultado);

        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            presupuesto.Estado);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MarcarVencido_CambiaEstadoYConservaDatos(
        int diferenciaDias)
    {
        Presupuesto presupuesto =
            CrearPresupuestoEnviado();

        bool resultado =
            presupuesto.MarcarVencidoSiCorresponde(
                FechaVencimiento.AddDays(diferenciaDias));

        Assert.True(resultado);

        Assert.Equal(
            EstadoPresupuesto.Vencido,
            presupuesto.Estado);

        Assert.Equal<DateOnly?>(
            FechaEnvio,
            presupuesto.FechaEnvio);

        Assert.Equal<DateOnly?>(
            FechaVencimiento,
            presupuesto.FechaVencimiento);

        Assert.Equal<decimal?>(
            4000m,
            presupuesto.TotalUYUConfirmado);

        Assert.Equal<decimal?>(
            100m,
            presupuesto.TotalUSDConfirmado);

        Assert.Equal<decimal?>(
            40m,
            presupuesto.CotizacionConfirmada);

        Assert.True(presupuesto.PdfComercialVigente);

        Assert.False(
            presupuesto.ConfirmacionDesactualizada);

        Assert.Null(presupuesto.MotivoRechazo);

        Assert.Null(presupuesto.ProyectoId);
    }

    [Fact]
    public void MarcarVencidoDosVeces_SoloCambiaLaPrimera()
    {
        Presupuesto presupuesto =
            CrearPresupuestoEnviado();

        bool primeraComprobacion =
            presupuesto.MarcarVencidoSiCorresponde(
                FechaVencimiento);

        bool segundaComprobacion =
            presupuesto.MarcarVencidoSiCorresponde(
                FechaVencimiento.AddDays(1));

        Assert.True(primeraComprobacion);

        Assert.False(segundaComprobacion);

        Assert.Equal(
            EstadoPresupuesto.Vencido,
            presupuesto.Estado);
    }
}