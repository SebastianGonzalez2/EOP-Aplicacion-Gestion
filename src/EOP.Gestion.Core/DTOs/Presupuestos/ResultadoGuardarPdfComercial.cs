namespace EOP.Gestion.Core.DTOs.Presupuestos;

// Representa los posibles resultados de intentar guardar
// una propuesta comercial en el presupuesto.
public enum EstadoGuardarPdfComercial
{
    Guardado,
    PresupuestoNoEncontrado,
    AccesoNoPermitido,
    SinDatosConfirmados,
    ConfirmacionDesactualizada,
    YaTienePdf,
    ArchivoInvalido,
    AlmacenamientoNoDisponible,
    AsociacionNoCompletada
}

// Contiene el resultado de la operación y, si ocurrió
// algún problema, el mensaje de error correspondiente.
//
// Si no se pudo confirmar la asociación en SQL Server,
// conservamos la referencia para realizar un diagnóstico interno.
public sealed record ResultadoGuardarPdfComercial(
    EstadoGuardarPdfComercial Estado,
    string? MensajeError = null,
    string? ReferenciaAsociacionNoConfirmada = null,
    string? TipoErrorAsociacion = null);