using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;

namespace EOP.Gestion.Core.Interfaces.Presupuestos;

public interface IRepositorioRespuestaPresupuesto
{
    // S4-T20 (US-019 y RF-35):
    // Registra la respuesta dentro de una transacción,
    // verificando nuevamente los permisos y el estado.
    Task<ResultadoRegistroRespuestaPresupuesto> RegistrarRespuestaAsync(
        int presupuestoId,
        Usuario usuario,
        RespuestaClientePresupuesto respuesta,
        MotivoRechazoPresupuesto? motivoRechazo,
        CancellationToken cancellationToken = default);
}