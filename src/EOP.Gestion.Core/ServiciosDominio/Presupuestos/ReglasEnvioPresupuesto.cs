using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

public static class ReglasEnvioPresupuesto
{
    // S4-T17 (US-018, RF-33 y RF-34):
    // Devuelve el motivo por el que no se puede acceder
    // al registro del envío comercial.
    // Si se cumplen todas las condiciones, devuelve null.
    public static string? ObtenerMotivoDeRechazo(Presupuesto presupuesto)
    {
        if (presupuesto.Estado != EstadoPresupuesto.ParaRevisionInterna)
        {
            return "El presupuesto debe estar en revisión interna.";
        }

        if (!presupuesto.PdfComercialVigente)
        {
            return "El presupuesto debe tener un PDF comercial vigente.";
        }

        return null;
    }
}