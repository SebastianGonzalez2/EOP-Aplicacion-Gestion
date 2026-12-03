using EOP.Gestion.Core.Comun;

namespace EOP.Gestion.Core.DTOs.Presupuestos;

// S3-T37: los datos que se pueden editar de una fila que ya está en el presupuesto (todas menos el
// margen, que tiene su propio caso de uso). Cada tipo usa solamente los suyos:
// - Material: Cantidad.
// - Mano de obra, alquiler, traslado y costos indirectos: Descripcion, Importe y Moneda.
//
// A propósito no están el nombre, la unidad, el precio ni la moneda del material: son valores
// históricos y solo se copian de una referencia del catálogo (RF-20, DT-11).
public record DatosEdicionConceptoDto(
    decimal? Cantidad,
    string? Descripcion,
    decimal? Importe,
    Moneda? Moneda);
