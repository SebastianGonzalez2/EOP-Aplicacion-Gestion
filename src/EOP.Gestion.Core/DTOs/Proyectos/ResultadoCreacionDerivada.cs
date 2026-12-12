using EOP.Gestion.Core.Entidades.Proyectos;

namespace EOP.Gestion.Core.DTOs.Proyectos
{
    // Qué pasa al querer crear el proyecto de un presupuesto (US-027, RF-52).
    public enum SituacionCreacionDerivada
    {
        Disponible,
        PresupuestoNoEncontrado,
        PresupuestoNoPendienteDeRespuesta,
        PresupuestoConProyecto,
        ClienteInactivo
    }

    public class ResultadoCreacionDerivada
    {
        public ResultadoCreacionDerivada(SituacionCreacionDerivada situacion)
        {
            Situacion = situacion;
        }

        public SituacionCreacionDerivada Situacion { get; }

        // Solo viene cargado cuando la situación es Disponible. Trae el nombre, el cliente y el tipo
        // del presupuesto y, si además se completaron los datos sin errores, queda listo para guardar.
        public Proyecto? Proyecto { get; set; }

        // Los errores de lo que completó el usuario (responsable y fechas).
        public List<ErrorProyectoDto> Errores { get; set; } = new();
    }
}
