using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.WebApp.ViewModels.Presupuestos;

// S3-T23 (RF-29, RF-31): los valores confirmados de un presupuesto, tal como quedaron guardados.
// Los muestran el resumen y la sección Documentos. Acá no se calcula nada.
public class DatosConfirmadosViewModel
{
    public decimal TotalUYU { get; init; }
    public decimal TotalUSD { get; init; }
    public decimal Cotizacion { get; init; }
    public DateOnly FechaCotizacion { get; init; }
    public DateTime FechaConfirmacionUtc { get; init; }

    // Es true si se guardaron cambios en los conceptos después de la confirmación.
    public bool Desactualizada { get; init; }

    // Devuelve null cuando el presupuesto todavía no se confirmó.
    public static DatosConfirmadosViewModel? Crear(Presupuesto presupuesto)
    {
        if (!presupuesto.TieneDatosConfirmados)
        {
            return null;
        }

        // La base garantiza que los cinco valores están juntos (CK_Presupuestos_ConfirmacionCompleta).
        return new DatosConfirmadosViewModel
        {
            TotalUYU = presupuesto.TotalUYUConfirmado!.Value,
            TotalUSD = presupuesto.TotalUSDConfirmado!.Value,
            Cotizacion = presupuesto.CotizacionConfirmada!.Value,
            FechaCotizacion = presupuesto.FechaCotizacionConfirmada!.Value,
            FechaConfirmacionUtc = presupuesto.FechaConfirmacion!.Value,
            Desactualizada = presupuesto.ConfirmacionDesactualizada
        };
    }
}

// S3-T23: sección Documentos del presupuesto. Por ahora muestra los valores confirmados; la
// planilla Excel y la propuesta en PDF llegan en sus propias tareas (US-014 y US-016).
public class DocumentosPresupuestoViewModel
{
    public int PresupuestoId { get; init; }

    public required PresupuestoDetalleDto Informacion { get; init; }

    public required DatosConfirmadosViewModel DatosConfirmados { get; init; }

    public bool PuedeEditar { get; init; }

    // Es true si el usuario tiene cambios sin guardar, que no forman parte de lo confirmado.
    public bool TieneCambiosPendientes { get; init; }
}
