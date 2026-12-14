using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;

namespace EOP.Gestion.Core.Interfaces.Presupuestos;

public interface IRepositorioEnvioPresupuesto
{
    // S4-T18: registra el envío comercial dentro de
    // una transacción, comprobando nuevamente los permisos,
    // el estado y las condiciones del presupuesto.
    Task<ResultadoRegistroEnvioPresupuesto> RegistrarEnvioAsync(
        int presupuestoId,
        Usuario usuario,
        MedioEnvioPresupuesto medioEnvio,
        DateOnly fechaEnvio,
        DateOnly fechaActual,
        CancellationToken cancellationToken = default);
}