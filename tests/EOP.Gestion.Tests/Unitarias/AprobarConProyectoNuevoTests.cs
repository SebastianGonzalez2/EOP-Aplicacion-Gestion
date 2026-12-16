using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T27 (US-027, RF-35 y RF-52): la regla de la entidad al aprobar con el proyecto recién creado.
public class AprobarConProyectoNuevoTests
{
    [Fact]
    public void PresupuestoPendiente_QuedaAprobadoYVinculado()
    {
        Presupuesto presupuesto = CrearPresupuesto(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente);

        presupuesto.AprobarConProyectoNuevo(7);

        Assert.Equal(EstadoPresupuesto.Aprobado, presupuesto.Estado);
        Assert.Equal(7, presupuesto.ProyectoId);
        Assert.Null(presupuesto.MotivoRechazo);
    }

    [Theory]
    [InlineData(EstadoPresupuesto.Borrador)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public void OtroEstado_NoCambiaElEstadoNiDejaElVinculo(EstadoPresupuesto estado)
    {
        Presupuesto presupuesto = CrearPresupuesto(estado);

        Assert.Throws<InvalidOperationException>(() => presupuesto.AprobarConProyectoNuevo(7));

        Assert.Equal(estado, presupuesto.Estado);
        Assert.Null(presupuesto.ProyectoId);
    }

    [Fact]
    public void PresupuestoYaVinculado_ConservaSuProyecto()
    {
        Presupuesto presupuesto = CrearPresupuesto(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente);
        presupuesto.AprobarConProyectoNuevo(7);

        Assert.Throws<InvalidOperationException>(() => presupuesto.AprobarConProyectoNuevo(8));

        Assert.Equal(7, presupuesto.ProyectoId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ProyectoSinGuardar_SeRechaza(int proyectoId)
    {
        Presupuesto presupuesto = CrearPresupuesto(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente);

        Assert.Throws<ArgumentOutOfRangeException>(() => presupuesto.AprobarConProyectoNuevo(proyectoId));

        Assert.Equal(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, presupuesto.Estado);
        Assert.Null(presupuesto.ProyectoId);
    }

    private static Presupuesto CrearPresupuesto(EstadoPresupuesto estado) => new() { Id = 1, Estado = estado };
}
