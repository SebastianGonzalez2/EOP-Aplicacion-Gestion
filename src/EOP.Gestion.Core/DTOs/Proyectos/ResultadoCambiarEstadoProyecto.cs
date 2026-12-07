namespace EOP.Gestion.Core.DTOs.Proyectos
{
    // Cómo terminó el intento de cambiar el estado de un proyecto (US-030).
    public enum ResultadoCambiarEstadoProyecto
    {
        EstadoCambiado,
        YaTeniaEseEstado,
        EstadoInvalido,
        ProyectoNoEncontrado,
        SinAutorizacion,

        // Alguien le cambió el Responsable justo mientras guardábamos.
        ResponsableModificado
    }
}
