using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.WebApp.ViewModels.Presupuestos;

// S4-T20 (US-019):
// Contiene los datos necesarios para mostrar
// la confirmación de la respuesta seleccionada.
public class RegistrarRespuestaPresupuestoViewModel
{
    public int PresupuestoId { get; init; }

    public required PresupuestoDetalleDto Informacion { get; init; }

    public RespuestaClientePresupuesto Respuesta { get; init; }

    // Es obligatorio únicamente cuando el usuario
    // selecciona la acción Rechazar.
    public MotivoRechazoPresupuesto? MotivoRechazo { get; set; }
}