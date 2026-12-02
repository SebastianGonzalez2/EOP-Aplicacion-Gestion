using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

public static class PermisosConceptosPresupuesto
{
    public static bool PuedeEditar(Presupuesto presupuesto, Usuario usuario)
    {
        if (!usuario.Activo || presupuesto.Estado is not (
            EstadoPresupuesto.Borrador or EstadoPresupuesto.ParaRevisionInterna
            or EstadoPresupuesto.SolicitudDeModificacionDelCliente))
        {
            return false;
        }

        if (usuario.Rol == RolUsuario.Operador)
        {
            return usuario.Id == presupuesto.ResponsableId;
        }

        return usuario.Rol is RolUsuario.Supervisor or RolUsuario.Administrador;
    }

    // S3-T21 (US-013, RF-73): el resumen lo pueden consultar el Operador responsable del
    // presupuesto, el Supervisor y el Administrador. Acá no miramos el estado porque consultar
    // no modifica nada; para volver a editar sigue mandando PuedeEditar.
    public static bool PuedeConsultarResumen(Presupuesto presupuesto, Usuario usuario)
    {
        if (!usuario.Activo)
        {
            return false;
        }

        if (usuario.Rol == RolUsuario.Operador)
        {
            return usuario.Id == presupuesto.ResponsableId;
        }

        return usuario.Rol == RolUsuario.Supervisor
            || usuario.Rol == RolUsuario.Administrador;
    }
}
