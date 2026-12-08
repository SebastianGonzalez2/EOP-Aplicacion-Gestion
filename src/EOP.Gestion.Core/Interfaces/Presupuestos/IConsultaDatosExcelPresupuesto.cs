using EOP.Gestion.Core.DTOs.Presupuestos;

namespace EOP.Gestion.Core.Interfaces.Presupuestos;

// S4-T10 (US-014, RF-37): lee de la base todo lo que necesita el Excel de un presupuesto.
//
// Es solo lectura: no modifica el presupuesto, sus conceptos ni el catálogo. Lee todo dentro de
// una misma transacción para que la planilla salga de un único momento del presupuesto.
// Devuelve null si el presupuesto no existe.
public interface IConsultaDatosExcelPresupuesto
{
    Task<DatosExcelPresupuestoDto?> ObtenerAsync(int presupuestoId, CancellationToken cancellationToken);
}
