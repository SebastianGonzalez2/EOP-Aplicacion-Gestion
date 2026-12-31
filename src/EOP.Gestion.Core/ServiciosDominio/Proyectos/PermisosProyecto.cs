using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;

namespace EOP.Gestion.Core.ServiciosDominio.Proyectos
{
    // Reglas de quién puede hacer qué sobre un proyecto en particular (RF-73).
    public static class PermisosProyecto
    {
        // RF-51: Supervisor y Administrador cambian el estado de cualquier proyecto. El Operador,
        // solo el de los proyectos donde es el Responsable.
        public static bool PuedeCambiarEstado(Proyecto proyecto, Usuario usuario)
        {
            if (!usuario.Activo)
            {
                return false;
            }

            if (usuario.Rol == RolUsuario.Supervisor || usuario.Rol == RolUsuario.Administrador)
            {
                return true;
            }

            if (usuario.Rol == RolUsuario.Operador)
            {
                // Acá no miramos los participantes a propósito: participar en un proyecto
                // no alcanza para cambiarle el estado.
                return usuario.Id == proyecto.ResponsableId;
            }

            return false;
        }

        // US-033 (RF-59): Supervisor y Administrador cargan documentos en cualquier proyecto. El
        // Operador, solo en los proyectos donde es Responsable o participante.
        // El proyecto tiene que venir con sus participantes cargados.
        public static bool PuedeCargarDocumentos(Proyecto proyecto, Usuario usuario)
        {
            if (!usuario.Activo)
            {
                return false;
            }

            if (usuario.Rol == RolUsuario.Supervisor || usuario.Rol == RolUsuario.Administrador)
            {
                return true;
            }

            if (usuario.Rol == RolUsuario.Operador)
            {
                if (usuario.Id == proyecto.ResponsableId)
                {
                    return true;
                }

                foreach (ParticipanteProyecto participante in proyecto.Participantes)
                {
                    if (participante.UsuarioId == usuario.Id)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // RF-50: Supervisor y Administrador pueden modificar cualquier proyecto.
        // El Operador solamente puede modificar los proyectos de los que es responsable.
        public static bool PuedeModificarDatosGenerales(Proyecto proyecto, Usuario usuario)
        {
            if (!usuario.Activo)
            {
                return false;
            }

            if (usuario.Rol == RolUsuario.Supervisor ||
                usuario.Rol == RolUsuario.Administrador)
            {
                return true;
            }

            if (usuario.Rol == RolUsuario.Operador)
            {
                return usuario.Id == proyecto.ResponsableId;
            }

            return false;
        }

    }
}
