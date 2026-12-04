namespace EOP.Gestion.Core.Entidades.Proyectos
{
    // Relaciona un usuario con un proyecto en el que participa (RF-56).
    // No tiene Id propio: lo que la identifica es el par proyecto + usuario, y así la base
    // no deja cargar dos veces a la misma persona en el mismo proyecto.
    public class ParticipanteProyecto
    {
        public int ProyectoId { get; set; }

        public int UsuarioId { get; set; }
    }
}
