namespace EOP.Gestion.Core.ServiciosDominio.Proyectos
{
    // Regla de las fechas de un proyecto: no se puede prever que termine antes de empezar.
    // Está acá y no en el Controller para poder usar la misma regla en todos los lugares
    // donde se carguen o modifiquen las fechas.
    public static class ValidadorFechasProyecto
    {
        public const string MensajeFinalizacionAnteriorAlInicio =
            "La fecha estimada de finalización no puede ser anterior a la fecha de inicio.";

        // Empezar y terminar el mismo día es válido.
        public static bool FinalizacionEsAnteriorAlInicio(DateOnly fechaInicio, DateOnly fechaEstimadaFinalizacion)
        {
            return fechaEstimadaFinalizacion < fechaInicio;
        }
    }
}
