namespace EOP.Gestion.Core.DTOs.Presupuestos;

// S4-T18 (US-018): posibles resultados
// del registro del envío comercial.
public enum EstadoRegistroEnvioPresupuesto
{
    Registrado,
    PresupuestoNoEncontrado,
    AccesoNoPermitido,
    CondicionesNoCumplidas,
    NoCompletado
}

public sealed record ResultadoRegistroEnvioPresupuesto(EstadoRegistroEnvioPresupuesto Estado, string? MensajeError = null);