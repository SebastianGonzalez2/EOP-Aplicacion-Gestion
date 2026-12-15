using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S4-T20 (US-019, RF-35 y RF-73):
// Registra la respuesta comercial del cliente
// únicamente cuando un usuario autorizado
// confirma expresamente la acción.
public class RegistrarRespuestaPresupuesto
{
    private readonly IRepositorioRespuestaPresupuesto _repositorioRespuesta;

    public RegistrarRespuestaPresupuesto(
        IRepositorioRespuestaPresupuesto repositorioRespuesta)
    {
        _repositorioRespuesta = repositorioRespuesta;
    }

    public async Task<ResultadoRegistroRespuestaPresupuesto> EjecutarAsync(
        int presupuestoId,
        Usuario usuario,
        RespuestaClientePresupuesto? respuesta,
        MotivoRechazoPresupuesto? motivoRechazo,
        bool respuestaConfirmada,
        CancellationToken cancellationToken = default)
    {
        // Solo Supervisor y Administrador activos
        // pueden registrar respuestas comerciales.
        if (!PermisosConceptosPresupuesto.PuedeRegistrarRespuesta(usuario))
        {
            return new ResultadoRegistroRespuestaPresupuesto(
                EstadoRegistroRespuestaPresupuesto.AccesoNoPermitido,
                "No tenés permiso para registrar la respuesta del cliente.");
        }

        // Seleccionar una respuesta no significa
        // que el usuario haya confirmado la operación.
        if (!respuestaConfirmada)
        {
            return new ResultadoRegistroRespuestaPresupuesto(
                EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
                "Debés confirmar la respuesta seleccionada.");
        }

        // Validamos que la respuesta corresponda
        // a una de las tres acciones permitidas.
        if (!respuesta.HasValue
            || !ReglasRespuestaPresupuesto.RespuestaEsValida(respuesta.Value))
        {
            return new ResultadoRegistroRespuestaPresupuesto(
                EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
                "Seleccioná una respuesta válida.");
        }

        // El rechazo exige un motivo válido
        // del catálogo cerrado aprobado por EOP.
        if (respuesta.Value == RespuestaClientePresupuesto.Rechazar)
        {
            if (!motivoRechazo.HasValue
                || !Enum.IsDefined(motivoRechazo.Value))
            {
                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
                    "Seleccioná un motivo de rechazo válido.");
            }
        }
        else if (motivoRechazo.HasValue)
        {
            return new ResultadoRegistroRespuestaPresupuesto(
                EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
                "El motivo de rechazo solo corresponde a presupuestos rechazados.");
        }

        // El repositorio vuelve a comprobar los permisos
        // y el estado actual antes de guardar la respuesta
        // dentro de una única transacción.
        return await _repositorioRespuesta.RegistrarRespuestaAsync(
            presupuestoId,
            usuario,
            respuesta.Value,
            motivoRechazo,
            cancellationToken);
    }
}