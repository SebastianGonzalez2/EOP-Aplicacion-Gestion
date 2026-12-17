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
        ClienteInactivo,

        // S4-T27: las tres que siguen solo aparecen al confirmar la creación.
        AccesoNoPermitido,
        // El presupuesto cambió justo mientras se guardaba, así que se descartó todo.
        NoCompletada,
        // El proyecto se guardó y el presupuesto quedó Aprobado.
        ProyectoCreado,

        // S4-T24: no se puede aprobar porque
        // el presupuesto está vencido.
        PresupuestoVencido
    }

    public class ResultadoCreacionDerivada
    {
        public ResultadoCreacionDerivada(SituacionCreacionDerivada situacion)
        {
            Situacion = situacion;
        }

        public SituacionCreacionDerivada Situacion { get; }

        // Viene cargado en dos casos. Si la situación es Disponible, trae el nombre, el cliente y el
        // tipo del presupuesto y, si además se completaron los datos sin errores, queda listo para
        // guardar. Si es ProyectoCreado, es el proyecto ya guardado, con su Id y su código.
        public Proyecto? Proyecto { get; set; }

        // Los errores de lo que completó el usuario (responsable y fechas).
        public List<ErrorProyectoDto> Errores { get; set; } = new();
    }
}