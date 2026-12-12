namespace EOP.Gestion.Core.DTOs.Presupuestos;

// S4-T16 (US-017): los posibles resultados de enviar un presupuesto a revisión interna.
public enum EstadoEnviarARevisionInterna
{
    Enviado,
    PresupuestoNoEncontrado,
    AccesoNoPermitido,
    EstadoNoPermitido,
    SinDatosConfirmados,
    ConfirmacionDesactualizada,
    SinPdfVigente,

    // Pasaron las comprobaciones, pero entre que las hicimos y el momento de guardar el
    // presupuesto cambió (por ejemplo, otra persona lo modificó). No se guardó nada.
    NoCompletado
}

public sealed record ResultadoEnviarARevisionInterna(
    EstadoEnviarARevisionInterna Estado,
    string? MensajeError = null);
