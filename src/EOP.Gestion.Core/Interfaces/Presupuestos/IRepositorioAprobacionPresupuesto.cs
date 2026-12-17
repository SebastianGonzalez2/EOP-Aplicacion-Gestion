namespace EOP.Gestion.Core.Interfaces.Presupuestos;

// S4-T27 (US-027, RF-35 y RF-52): lo que hace falta para aprobar un presupuesto
// al mismo tiempo que se crea su proyecto.
public interface IRepositorioAprobacionPresupuesto
{
    // Pide el turno sobre el presupuesto. Lo que se lea y se guarde hasta liberarlo forma parte
    // de una misma operación. Si el presupuesto no existe no hay nada para bloquear, así que el
    // que llama lo tiene que comprobar igual.
    Task<IBloqueoPresupuesto> BloquearPresupuestoAsync(
        int presupuestoId,
        CancellationToken cancellationToken = default);

    // S4-T24 (RF-35 y RF-36):
    // Comprueba y actualiza el vencimiento del presupuesto
    // dentro de la transacción de aprobación.
    Task<bool> MarcarVencidoSiCorrespondeAsync(
        int presupuestoId,
        CancellationToken cancellationToken = default);

    // Vincula el presupuesto con el proyecto recién creado y lo deja Aprobado. Se usa con el
    // turno pedido. Devuelve false, sin guardar nada, si el presupuesto ya no está pendiente de
    // respuesta o ya tiene un proyecto.
    Task<bool> AprobarConProyectoNuevoAsync(
        int presupuestoId,
        int proyectoId,
        CancellationToken cancellationToken = default);
}