using EOP.Gestion.Core.DTOs.Presupuestos;

namespace EOP.Gestion.WebApp.ViewModels.Presupuestos;

// S4-T17 (US-018): contiene los datos necesarios
// para preparar el envío externo de la propuesta comercial.
public class RegistrarEnvioPresupuestoViewModel
{
    public int PresupuestoId { get; init; }

    public required PresupuestoDetalleDto Informacion { get; init; }

    public string NombrePdfComercial { get; init; } = string.Empty;

    // Si el cliente no tiene un número válido,
    // no se genera el enlace de WhatsApp.
    public string? EnlaceWhatsApp { get; init; }
}