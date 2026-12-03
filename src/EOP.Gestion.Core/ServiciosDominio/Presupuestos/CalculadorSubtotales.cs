using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

public static class CalculadorSubtotales
{
    public static decimal? Calcular(ConceptoPresupuesto concepto)
    {
        return Calcular(concepto.TipoConceptoId,concepto.Cantidad,concepto.PrecioUnitario);
    }

    // S3-T37: la cantidad y el precio entran en la base por separado, pero su producto puede no
    // entrar en un decimal de C#. En ese caso devuelve null, para no romper toda la pantalla.
    public static decimal? Calcular(int tipoId,decimal? cantidad,decimal? precioUnitario)
    {
        return CalcularExacto(tipoId, cantidad, precioUnitario)?.ADecimal();
    }

    // S3-T37: el subtotal con todos sus decimales, para las cuentas que siguen.
    public static ImporteExacto? CalcularExacto(int tipoId,decimal? cantidad,decimal? precioUnitario)
    {
        // Para los materiales, multiplicamos la cantidad por el precio
        // unitario que ya quedó guardado en el presupuesto.
        if (tipoId == TipoConcepto.MaterialId)
        {
            if (!cantidad.HasValue || !precioUnitario.HasValue)
            {
                return null;
            }

            ImporteExacto cantidadExacta = cantidad.Value;

            return cantidadExacta * precioUnitario.Value;
        }

        // Para mano de obra, alquiler, traslado y costos indirectos,
        // el importe ingresado ya representa el subtotal.
        if (TipoConcepto.AdmiteImporteDirecto(tipoId))
        {
            if (!precioUnitario.HasValue)
            {
                return null;
            }

            return precioUnitario.Value;
        }

        // El margen se calcula en otra tarea, con sus propias reglas.
        // Tampoco inventamos un subtotal para tipos no reconocidos.
        return null;
    }
}
