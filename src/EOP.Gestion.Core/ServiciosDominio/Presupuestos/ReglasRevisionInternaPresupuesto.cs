using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

// S4-T16 (US-017, RF-32, RF-44): las condiciones del presupuesto para poder enviarlo a revisión
// interna. Son reglas puras: no consultan la base ni saben quién es el usuario (los permisos
// están en PermisosConceptosPresupuesto). Las usan el caso de uso, el repositorio (que las vuelve
// a comprobar dentro de la transacción) y la pantalla Documentos para habilitar el botón.
public static class ReglasRevisionInternaPresupuesto
{
    // Desde Para revisión interna no tiene sentido volver a enviarlo, y los demás estados
    // (enviado, aprobado, rechazado, vencido, cancelado) no pasan por acá.
    public static bool EstadoPermiteEnviarARevisionInterna(EstadoPresupuesto estado)
    {
        return estado == EstadoPresupuesto.Borrador
            || estado == EstadoPresupuesto.SolicitudDeModificacionDelCliente;
    }

    // Devuelve null si el presupuesto cumple todo. Si no, devuelve el primer motivo por el que no
    // se puede enviar. El orden importa: primero el estado, después los datos económicos y por
    // último el PDF, que depende de las dos cosas anteriores.
    public static EstadoEnviarARevisionInterna? ObtenerMotivoDeRechazo(Presupuesto presupuesto)
    {
        if (!EstadoPermiteEnviarARevisionInterna(presupuesto.Estado))
        {
            return EstadoEnviarARevisionInterna.EstadoNoPermitido;
        }

        if (!presupuesto.TieneDatosConfirmados)
        {
            return EstadoEnviarARevisionInterna.SinDatosConfirmados;
        }

        // Si se guardaron cambios después de confirmar, los totales confirmados ya no
        // representan lo que hay guardado: hay que volver a confirmar antes de revisar.
        if (presupuesto.ConfirmacionDesactualizada)
        {
            return EstadoEnviarARevisionInterna.ConfirmacionDesactualizada;
        }

        // Es la comprobación única de vigencia de S4-T15.
        if (!presupuesto.PdfComercialVigente)
        {
            return EstadoEnviarARevisionInterna.SinPdfVigente;
        }

        return null;
    }
}
