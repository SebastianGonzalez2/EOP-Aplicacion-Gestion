namespace EOP.Gestion.Core.Interfaces.Presupuestos;

// S4-T27: el "turno" para aprobar un presupuesto, que se pide con
// IRepositorioAprobacionPresupuesto.BloquearPresupuestoAsync. Es la misma idea que
// IBloqueoAdministradores: mientras alguien lo tiene, las demás operaciones que bloquean ese
// presupuesto esperan a que termine.
//
// Todo lo que se guarda durante el turno queda junto o no queda nada. IAsyncDisposable permite
// usarlo con "await using": si el bloque termina sin llamar a ConfirmarAsync (por un return o
// por una excepción), los cambios se descartan solos.
public interface IBloqueoPresupuesto : IAsyncDisposable
{
    // Guarda definitivamente los cambios hechos durante el turno y lo libera.
    Task ConfirmarAsync(CancellationToken cancellationToken = default);
}
