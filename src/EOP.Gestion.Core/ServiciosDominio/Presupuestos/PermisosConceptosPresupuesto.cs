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

    // S4-T16 (US-017, RF-73): quién puede enviar un presupuesto a revisión interna. Es el mismo
    // criterio de rol y responsabilidad que para editar, pero sin mirar el estado: el estado lo
    // juzga ReglasRevisionInternaPresupuesto, así se puede informar el motivo exacto del rechazo.
    // Operador solo si es el Responsable; Supervisor y Administrador sobre cualquier presupuesto.
    public static bool PuedeEnviarARevisionInterna(Presupuesto presupuesto, Usuario usuario)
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

    // S4-T17 (US-018, RF-33, RF-34, RF-73):
    // Solo un Supervisor o Administrador activo puede acceder
    // al registro del envío comercial al cliente.
    // El estado del presupuesto y la vigencia del PDF
    // se comprueban por separado.
    public static bool PuedeRegistrarEnvio(Usuario usuario)
    {
        if (!usuario.Activo)
        {
            return false;
        }

        return usuario.Rol == RolUsuario.Supervisor
            || usuario.Rol == RolUsuario.Administrador;
    }

    // S4-T20 (US-019, RF-35 y RF-73):
    // Solo un Supervisor o Administrador activo puede
    // registrar la respuesta comercial del cliente.
    // El Operador no puede hacerlo, aunque sea responsable
    // del presupuesto.
    // El estado del presupuesto se comprueba por separado.
    public static bool PuedeRegistrarRespuesta(Usuario usuario)
    {
        if (!usuario.Activo)
        {
            return false;
        }

        return usuario.Rol == RolUsuario.Supervisor
            || usuario.Rol == RolUsuario.Administrador;
    }
}