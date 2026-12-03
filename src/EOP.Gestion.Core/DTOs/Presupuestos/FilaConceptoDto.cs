using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.DTOs.Presupuestos;

public record FilaConceptoDto(
    int Id,
    int TipoId,
    string Tipo,
    string? ConceptoDetectado,
    string? Concepto,
    int? MaterialId,
    int? MaterialProveedorId,
    string? Proveedor,
    decimal? Cantidad,
    UnidadMedida? Unidad,
    decimal? PrecioUnitario,
    Moneda? Moneda)
{
    public decimal? PorcentajeMargen { get; init; }

    public IReadOnlyCollection<int> TiposBaseMargen { get; init; }
        = Array.Empty<int>();

    // S3-T37: se guarda exacto, porque después se suma en los totales.
    public ImporteExacto? SubtotalMargen { get; init; }

    // El subtotal se calcula con los valores históricos de la fila.
    // No necesitamos consultar nuevamente el catálogo.
    public decimal? Subtotal
    {
        get
        {
            // El margen tiene su propia regla de cálculo.
            // Su importe depende de los otros conceptos seleccionados.
            if (TipoId == TipoConcepto.MargenId)
            {
                return SubtotalMargen?.ADecimal();
            }

            return CalculadorSubtotales.Calcular(
                TipoId, Cantidad, PrecioUnitario);
        }
    }

    // S3-T37: el mismo subtotal, pero sin redondear. Es el que se usa para sumar (RF-29).
    public ImporteExacto? SubtotalExacto
    {
        get
        {
            if (TipoId == TipoConcepto.MargenId)
            {
                return SubtotalMargen;
            }

            return CalculadorSubtotales.CalcularExacto(
                TipoId, Cantidad, PrecioUnitario);
        }
    }

    // S3-T37: true si el material tiene cantidad y precio, pero al multiplicarlos da un número que
    // no entra en un decimal. No es lo mismo que un concepto incompleto: este no se puede ignorar
    // en los totales.
    public bool SubtotalFueraDeRango
    {
        get
        {
            return TipoId == TipoConcepto.MaterialId
                && Cantidad.HasValue
                && PrecioUnitario.HasValue
                && !Subtotal.HasValue;
        }
    }
}