using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

// S3-T23 (US-013, RF-31): reglas para poder confirmar los datos de un presupuesto.
//
// Son más exigentes que las del borrador: un borrador puede estar a medio completar, pero para
// confirmar los totales todos los conceptos tienen que estar sumando. La falta de cotización no
// se revisa acá, porque depende de un servicio externo (la comprueba el caso de uso).
public static class ValidadorConfirmacionPresupuesto
{
    public const string MensajeSinConceptos =
        "El presupuesto no tiene conceptos. Agregá al menos uno antes de confirmar.";

    // Devuelve null si los datos se pueden confirmar, o el motivo por el que no.
    public static string? ObtenerError(IReadOnlyList<FilaConceptoDto> filas)
    {
        // Decisión del equipo para S3-T23: un presupuesto vacío no se confirma.
        if (filas.Count == 0)
        {
            return MensajeSinConceptos;
        }

        int cantidadSinImporte = ContarConceptosSinImporte(filas);

        if (cantidadSinImporte == 1)
        {
            return "Hay 1 concepto sin importe completo. Completalo antes de confirmar.";
        }

        if (cantidadSinImporte > 1)
        {
            return $"Hay {cantidadSinImporte} conceptos sin importe completo. Completalos antes de confirmar.";
        }

        // RF-27: el margen necesita un porcentaje válido y una base con tipos que estén en el
        // presupuesto. Si no, su importe no representaría nada.
        var tiposPresentes = new HashSet<int>();
        foreach (FilaConceptoDto fila in filas)
        {
            if (fila.TipoId != TipoConcepto.MargenId)
            {
                tiposPresentes.Add(fila.TipoId);
            }
        }

        foreach (FilaConceptoDto fila in filas)
        {
            if (fila.TipoId != TipoConcepto.MargenId)
            {
                continue;
            }

            string? errorMargen = ValidadorBaseMargen.ObtenerError(
                fila.PorcentajeMargen, fila.TiposBaseMargen);

            if (errorMargen != null)
            {
                return errorMargen;
            }

            foreach (int tipoBaseId in fila.TiposBaseMargen)
            {
                if (!tiposPresentes.Contains(tipoBaseId))
                {
                    return "Seleccioná tipos de concepto que estén presentes en el presupuesto.";
                }
            }
        }

        return null;
    }

    // Cuenta los conceptos a los que les falta algún dato para sumar en los totales (por ejemplo,
    // un material sin precio o sin cantidad). El margen no se cuenta: su importe se calcula a
    // partir de los otros conceptos. La pantalla de resumen usa este mismo criterio para avisar.
    public static int ContarConceptosSinImporte(IReadOnlyList<FilaConceptoDto> filas)
    {
        int cantidad = 0;

        foreach (FilaConceptoDto fila in filas)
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
