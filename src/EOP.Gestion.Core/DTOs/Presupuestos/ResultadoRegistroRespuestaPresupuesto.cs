namespace EOP.Gestion.Core.DTOs.Presupuestos;

// S4-T20 (US-019 y RF-35):
// Representa los posibles resultados del registro
// de una respuesta comercial del cliente.
public enum EstadoRegistroRespuestaPresupuesto
{
    Registrada,
    PresupuestoNoEncontrado,
    AccesoNoPermitido,
    CondicionesNoCumplidas,
    RequiereCrearProyecto,
    NoCompletada
}

public sealed record ResultadoRegistroRespuestaPresupuesto(
    EstadoRegistroRespuestaPresupuesto Estado,
    string? MensajeError = null);