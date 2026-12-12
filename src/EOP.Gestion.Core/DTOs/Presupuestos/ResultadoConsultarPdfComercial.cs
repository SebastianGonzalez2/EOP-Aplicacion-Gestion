using EOP.Gestion.Core.DTOs.Almacenamiento;

namespace EOP.Gestion.Core.DTOs.Presupuestos;

public enum EstadoConsultarPdfComercial
{
    Disponible,
    PresupuestoNoEncontrado,
    AccesoNoPermitido,
    CondicionesNoCumplidas,
    ArchivoNoEncontrado
}

// S4-T17: representa el resultado de intentar recuperar
// la propuesta comercial desde el almacenamiento privado.
public class ResultadoConsultarPdfComercial
{
    public EstadoConsultarPdfComercial Estado { get; init; }

    public ArchivoDescargado? Archivo { get; init; }

    public string? NombreArchivo { get; init; }

    public string? MensajeError { get; init; }
}