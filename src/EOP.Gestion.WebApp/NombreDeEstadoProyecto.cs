using EOP.Gestion.Core.Entidades.Proyectos;

namespace EOP.Gestion.WebApp
{
    // Traduce el estado de un proyecto al texto que ve el usuario (RF-51).
    // Está acá para que la etiqueta del estado y el filtro del listado digan exactamente lo mismo.
    public static class NombreDeEstadoProyecto
    {
        public static string Obtener(EstadoProyecto estado)
        {
            switch (estado)
            {
                case EstadoProyecto.PendienteDeInicio:
                    return "Pendiente de inicio";

                case EstadoProyecto.EnEjecucion:
                    return "En ejecución";

                case EstadoProyecto.EnPausa:
                    return "En pausa";

                case EstadoProyecto.Finalizado:
                    return "Finalizado";

                case EstadoProyecto.Cancelado:
                    return "Cancelado";

                default:
                    return "Estado desconocido";
            }
        }
    }
}
