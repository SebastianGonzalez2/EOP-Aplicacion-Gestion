namespace EOP.Gestion.Core.Entidades.Proyectos
{
    // Un proyecto de EOP (RF-48). Esta clase representa los datos generales del alta y sus
    // participantes; el presupuesto asociado y el resto de las secciones de la ficha llegan en
    // otras tareas.
    public class Proyecto
    {
        public int Id { get; set; }

        // Código interno con la forma PRO-AAAAMMDD-NOMBRE DEL PROYECTO-####.
        // Lo genera el sistema al guardar (nunca el usuario) y no cambia durante todo el
        // ciclo de vida del proyecto, aunque después se modifique el nombre.
        public string Codigo { get; set; } = string.Empty;

        // El #### del código: correlativo global de proyectos, de 1 a 9999. Es independiente
        // del de presupuestos. Lo guardamos aparte para que la base garantice que no se repite.
        public int NumeroCorrelativo { get; set; }

        public string Nombre { get; set; } = string.Empty;

        // Todo proyecto está asociado a un cliente.
        public int ClienteId { get; set; }

        // El tipo se elige entre los tipos de proyecto fijos, los mismos que usan los presupuestos.
        public int TipoProyectoId { get; set; }

        // El usuario a cargo del proyecto. A diferencia del presupuesto, acá sí se elige.
        public int ResponsableId { get; set; }

        // Son solo días, sin hora, por eso usamos DateOnly y no hay que convertir zonas horarias.
        public DateOnly FechaInicio { get; set; }

        public DateOnly FechaEstimadaFinalizacion { get; set; }

        // Todo proyecto recién creado está Pendiente de inicio (RF-48 y RF-52).
        public EstadoProyecto Estado { get; set; } = EstadoProyecto.PendienteDeInicio;

        // Momento en que se creó, en UTC. El AAAAMMDD del código sale de esta fecha.
        public DateTime FechaCreacion { get; set; }

        // Las personas que participan en el proyecto (RF-56).
        public List<ParticipanteProyecto> Participantes { get; set; } = new();

        // Suma a un usuario como participante. Si ya estaba, no hace nada, así nadie queda
        // repetido (RF-56).
        public void IncorporarParticipante(int usuarioId)
        {
            foreach (ParticipanteProyecto participante in Participantes)
            {
                if (participante.UsuarioId == usuarioId)
                {
                    return;
                }
            }

            Participantes.Add(new ParticipanteProyecto { UsuarioId = usuarioId });
        }
    }
}
