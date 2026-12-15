namespace EOP.Gestion.Core.Entidades.Presupuestos;

// S4-T20 (US-019 y RF-35):
// Catálogo cerrado de motivos de rechazo
// aprobado por EOP.
public enum MotivoRechazoPresupuesto
{
    PrecioElevado = 1,
    FaltaDePresupuestoORecursos = 2,
    ProyectoPostergadoONoPrioritario = 3,
    SeleccionDeOtroProveedor = 4,
    PropuestaNoSeAjustaALaNecesidad = 5,
    FaltaDeAprobacionInterna = 6,
    ClienteCuentaConOtraSolucion = 7,
    Otro = 8
}