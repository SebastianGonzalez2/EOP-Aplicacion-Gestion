using EOP.Gestion.Core.Interfaces.Presupuestos;
using Microsoft.EntityFrameworkCore.Storage;

namespace EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;

// Por dentro, el "turno" es una transacción abierta de la base de datos, igual que en
// BloqueoAdministradores. Los bloqueos duran hasta que la transacción termina.
internal sealed class BloqueoPresupuesto : IBloqueoPresupuesto
{
    private readonly IDbContextTransaction _transaccion;

    public BloqueoPresupuesto(IDbContextTransaction transaccion)
    {
        _transaccion = transaccion;
    }

    public async Task ConfirmarAsync(CancellationToken cancellationToken = default)
    {
        await _transaccion.CommitAsync(cancellationToken);
    }

    // Si la transacción se libera sin haberse confirmado, se deshacen sus cambios.
    public async ValueTask DisposeAsync()
    {
        await _transaccion.DisposeAsync();
    }
}
