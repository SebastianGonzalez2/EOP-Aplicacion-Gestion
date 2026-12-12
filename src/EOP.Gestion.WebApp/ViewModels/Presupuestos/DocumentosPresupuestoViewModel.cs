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

// S3-T23: sección Documentos del presupuesto. Muestra los valores confirmados y permite generar la
// planilla Excel (S4-T11, US-014).
// S4-T14 (US-016): también permite cargar y mostrar la propuesta comercial almacenada.
// S4-T15: permite sustituirla y muestra si está vigente o desactualizada.
public class DocumentosPresupuestoViewModel
{
    public int PresupuestoId { get; init; }

    public required PresupuestoDetalleDto Informacion { get; init; }

    public required DatosConfirmadosViewModel DatosConfirmados { get; init; }

    public bool PuedeEditar { get; init; }

    // Es true si el usuario tiene cambios sin guardar, que no forman parte de lo confirmado.
    public bool TieneCambiosPendientes { get; init; }

    // S4-T14: mostramos el nombre comercial del PDF asociado,
    // sin exponer la referencia privada de Azure Blob Storage.
    public string? NombrePdfComercial { get; init; }

    public bool TienePdfComercial
    {
        get { return !string.IsNullOrWhiteSpace(NombrePdfComercial); }
    }

    // S4-T15 (RF-44): es true si, después de cargar el PDF, se guardaron modificaciones técnicas
    // o económicas. El PDF se sigue mostrando, pero hay que cargar uno actualizado.
    public bool PdfComercialDesactualizado { get; init; }

    // Solo un PDF que existe y no quedó desactualizado está vigente.
    public bool PdfComercialVigente
    {
        get { return TienePdfComercial && !PdfComercialDesactualizado; }
    }

    // S4-T16 (US-017, RF-73): es true si el usuario tiene permiso para enviar este presupuesto a
    // revisión interna (Operador Responsable, Supervisor o Administrador). El estado se mira aparte.
    public bool PuedeEnviarARevisionInterna { get; init; }

    // Es null cuando se cumplen todas las condiciones para enviarlo. Si no, explica el motivo.
    public string? MotivoRevisionInternaNoDisponible { get; init; }

    // S4-T17 (US-018): indica si el usuario tiene permiso
    // para acceder al registro del envío comercial.
    public bool PuedeRegistrarEnvio { get; init; }

    // Si el presupuesto no cumple las condiciones para registrar
    // el envío, mostramos el motivo correspondiente.
    public string? MotivoEnvioNoDisponible { get; init; }

    // S4-T11: a esta pantalla solo se llega con datos confirmados, así que para ofrecer el Excel
    // falta mirar que la confirmación no haya quedado vieja. El servidor lo vuelve a comprobar.
    public bool PuedeGenerarExcel
    {
        get { return !DatosConfirmados.Desactualizada; }
    }

    // S4-T13: solo ofrecemos la carga del PDF cuando el usuario
    // puede editar el presupuesto y la confirmación está actualizada.
    // S4-T15: la misma condición sirve para sustituir el PDF que ya existe.
    // El servidor también comprueba estas condiciones.
    public bool PuedeCargarPdf
    {
        get
        {
            return PuedeEditar
                && !DatosConfirmados.Desactualizada;
        }
    }
}