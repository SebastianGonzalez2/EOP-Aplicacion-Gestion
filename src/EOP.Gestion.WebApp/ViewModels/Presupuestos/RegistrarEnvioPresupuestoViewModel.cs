using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.WebApp.ViewModels.Presupuestos;

// S4-T17 (US-018): contiene los datos necesarios
// para preparar el envío externo de la propuesta comercial.
// S4-T18: incorpora los datos para registrar el envío.
public class RegistrarEnvioPresupuestoViewModel
{
    public int PresupuestoId { get; init; }

    public required PresupuestoDetalleDto Informacion { get; init; }

    public string NombrePdfComercial { get; init; } = string.Empty;

    // Si el cliente no tiene un número válido,
    // no se genera el enlace de WhatsApp.
    public string? EnlaceWhatsApp { get; init; }

    // Medio por el cual se realizó el envío.
    public MedioEnvioPresupuesto? MedioEnvio { get; set; }

    // Fecha del envío externo informada por el usuario.
    public DateOnly? FechaEnvio { get; set; }

    // Fecha actual en Uruguay.
    public DateOnly FechaActual { get; init; }

    // El usuario debe confirmar expresamente
    // que realizó el envío fuera de la aplicación.
    public bool EnvioConfirmado { get; set; }
}