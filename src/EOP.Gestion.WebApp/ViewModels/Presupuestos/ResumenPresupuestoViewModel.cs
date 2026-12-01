using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.WebApp.ViewModels.Presupuestos;

// S3-T21 (US-013, RF-31): datos que necesita la pantalla de resumen del presupuesto.
// Los importes ya llegan calculados desde Core: acá no hay fórmulas económicas.
public class ResumenPresupuestoViewModel
{
    public int PresupuestoId { get; init; }

    // Cliente, tipo de proyecto, responsable, fechas y estado.
    public required PresupuestoDetalleDto Informacion { get; init; }

    // Indica si se puede volver a modificar el presupuesto, según su estado y el usuario.
    public bool PuedeEditar { get; init; }

    // Es true cuando el resumen está mostrando el borrador temporal todavía sin guardar.
    public bool TieneCambiosPendientes { get; init; }

    // Los conceptos con los valores históricos que conserva el presupuesto (DT-11).
    public IReadOnlyList<FilaConceptoDto> Filas { get; init; } = [];

    // Subtotales de cada tipo de concepto, separados por moneda. No incluyen el margen.
    public IReadOnlyList<TipoBaseMargenDto> SubtotalesPorTipo { get; init; } = [];

    // Quedan en null cuando no se pueden calcular, por ejemplo sin una cotización válida.
    public decimal? TotalUYU { get; init; }
    public decimal? TotalUSD { get; init; }

    public string? MensajeErrorCotizacion { get; init; }
    public CotizacionUsd? CotizacionUtilizada { get; init; }

    // RF-27: hay como máximo un concepto Margen. Devuelve null si el presupuesto no lo tiene.
    public FilaConceptoDto? Margen
    {
        get
        {
            foreach (FilaConceptoDto fila in Filas)
            {
                if (fila.TipoId == TipoConcepto.MargenId)
                {
                    return fila;
                }
            }

            return null;
        }
    }

    // Conceptos a los que todavía les falta algún dato para tener importe (por ejemplo, un
    // material sin precio seleccionado). La pantalla avisa que no están sumando en los totales.
    // El margen no se cuenta acá porque, si no se puede calcular, directamente no hay totales.
    public int CantidadConceptosSinImporte
    {
        get
        {
            int cantidad = 0;

            foreach (FilaConceptoDto fila in Filas)
            {
                if (fila.TipoId == TipoConcepto.MargenId)
                {
                    continue;
                }

                if (!fila.Subtotal.HasValue || !fila.Moneda.HasValue)
                {
                    cantidad++;
                }
            }

            return cantidad;
        }
    }
}
