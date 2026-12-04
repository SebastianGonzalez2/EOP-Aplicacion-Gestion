namespace EOP.Gestion.Core.Entidades.Proyectos
{
    // Los cinco estados de un proyecto (RF-51). Son fijos: no se pueden crear estados nuevos desde el sistema.
    //
    // Los números son lo que queda guardado en la base, así que nunca se cambian ni se reutilizan.
    // Arrancan en 1 a propósito: un enum sin asignar vale 0, y como 0 no es ningún estado,
    // la base rechaza un proyecto al que se olvidaron de ponerle estado.
    public enum EstadoProyecto
    {
        PendienteDeInicio = 1,
        EnEjecucion = 2,
        EnPausa = 3,
        Finalizado = 4,
        Cancelado = 5
    }
}
