using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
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

    public const string MensajeTotalesNoGuardables =
        "Los totales son demasiado grandes para guardarlos con dos decimales, así que no se pueden confirmar. Podés guardar el borrador y revisar las cantidades, los importes y el margen.";

    public const string MensajeCotizacionNoGuardable =
        "La cotización publicada no se puede guardar exacta: se admiten hasta 18 dígitos enteros y 10 decimales. Podés guardar el borrador y confirmar cuando haya otra cotización.";

    // S3-T37: el mayor total que se puede guardar. La columna es decimal(38,2) y admite más, pero
    // SqlClient (lo que usa EF Core para hablar con SQL Server) lo envía como un decimal de C# con
    // dos decimales, y ahí el máximo es decimal.MaxValue / 100 (unos 7,9 × 10^26). Es un límite
    // técnico, no comercial.
    public const decimal MayorTotalGuardable = 792281625142643375935439503.35m;

    // Devuelve null si los datos se pueden confirmar, o el motivo por el que no.
    public static string? ObtenerError(IReadOnlyList<FilaConceptoDto> filas)
    {
        // Decisión del equipo para S3-T23: un presupuesto vacío no se confirma.
        if (filas.Count == 0)
        {
            return MensajeSinConceptos;
        }

        // S3-T37: no es un concepto incompleto, así que lo explicamos aparte.
        foreach (FilaConceptoDto fila in filas)
        {
            if (fila.SubtotalFueraDeRango)
            {
                return ValidadorImportesPresupuesto.MensajeDemasiadoGrandes;
            }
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

    // S3-T37 (tercera auditoría): comprueba la cotización por separado, antes de necesitar ambos
    // totales. Así una cotización como 10^-28 o 40,00000000000000000000000000001 bloquea la
    // confirmación con su motivo real aunque los totales no se hayan podido calcular.
    public static string? ObtenerErrorDeCotizacion(CotizacionUsd cotizacion)
    {
        if (cotizacion.PerdioPrecisionAlLeer
            || !ValidadorBorradorPresupuesto.AdmitePrecisionDeGuardado(cotizacion.Valor))
        {
            return MensajeCotizacionNoGuardable;
        }

        return null;
    }

    // S3-T37 (tercera auditoría): comprueba con los totales exactos y la cotización completa si se
    // pueden persistir sin pérdida silenciosa de precisión.
    public static string? ObtenerErrorDeGuardado(
        ImporteExacto totalUYU, ImporteExacto totalUSD, CotizacionUsd cotizacion)
    {
        string? errorCotizacion = ObtenerErrorDeCotizacion(cotizacion);
        if (errorCotizacion != null)
        {
            return errorCotizacion;
        }

        decimal? totalUYURedondeado = totalUYU.Redondear(2);
        decimal? totalUSDRedondeado = totalUSD.Redondear(2);

        if (!totalUYURedondeado.HasValue || !totalUSDRedondeado.HasValue)
        {
            return MensajeTotalesNoGuardables;
        }

        return ObtenerErrorDeGuardado(totalUYURedondeado.Value, totalUSDRedondeado.Value, cotizacion.Valor);
    }

    // S3-T37: lo que se confirma tiene que quedar guardado igual que como se mostró. Devuelve null si
    // los totales y la cotización se pueden guardar exactos, o el motivo por el que no.
    // La usan el resumen (para avisar antes) y la confirmación.
    public static string? ObtenerErrorDeGuardado(decimal totalUYU, decimal totalUSD, decimal cotizacion)
    {
        if (Math.Abs(totalUYU) > MayorTotalGuardable || Math.Abs(totalUSD) > MayorTotalGuardable)
        {
            return MensajeTotalesNoGuardables;
        }

        // La columna es decimal(28,10). Con más decimales SqlClient los cortaría sin avisar, y con más
        // cifras enteras fallaría. RF-29 pide conservar la misma cotización que se usó.
        if (!ValidadorBorradorPresupuesto.AdmitePrecisionDeGuardado(cotizacion))
        {
            return MensajeCotizacionNoGuardable;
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

            // S3-T37: un subtotal demasiado grande no es un concepto incompleto.
            if (fila.SubtotalFueraDeRango)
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
