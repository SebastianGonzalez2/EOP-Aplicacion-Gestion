using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S3-T37: la usan todas las operaciones que cambian el borrador, justo antes de guardarlo en la sesión.
// Si con el cambio los importes dejan de poder calcularse, el borrador queda como estaba.
public class VerificarImportesBorrador
{
    private readonly IServicioCotizaciones _servicioCotizaciones;

    public VerificarImportesBorrador(IServicioCotizaciones servicioCotizaciones)
    {
        _servicioCotizaciones = servicioCotizaciones;
    }

    // Devuelve null si el cambio se puede aceptar, o el mensaje que hay que mostrarle al usuario.
    public async Task<string?> ObtenerErrorAsync(
        BorradorPresupuestoDto anterior, BorradorPresupuestoDto nuevo, CancellationToken cancellationToken)
    {
        List<FilaConceptoDto> filasNuevas = ObtenerFilas(nuevo);

        // Con los importes normales alcanza con esto: si el cálculo entra con la menor y con la mayor
        // cotización posibles, entra con cualquiera, y no hace falta consultar el servicio externo.
        if (ValidadorImportesPresupuesto.SePuedenCalcular(filasNuevas, ValidadorImportesPresupuesto.MenorCotizacionPosible)
            && ValidadorImportesPresupuesto.SePuedenCalcular(filasNuevas, ValidadorImportesPresupuesto.MayorCotizacionPosible))
        {
            return null;
        }

        // Los importes son enormes: recién ahí miramos la cotización real.
        decimal? cotizacion = await ObtenerCotizacionAsync(cancellationToken);

        List<string> problemas = ValidadorImportesPresupuesto.ObtenerProblemas(filasNuevas, cotizacion);

        // Si el presupuesto ya venía mal (se guardó antes de que existiera este control, o cambió la
        // cotización) dejamos corregirlo de a una fila. Lo que no se acepta es un problema nuevo.
        List<FilaConceptoDto> filasAnteriores = ObtenerFilas(anterior);
        List<string> problemasAnteriores = ValidadorImportesPresupuesto.ObtenerProblemas(filasAnteriores, cotizacion);

        foreach (string problema in problemas)
        {
            if (!problemasAnteriores.Contains(problema))
            {
                return ValidadorImportesPresupuesto.MensajeDemasiadoGrandes;
            }
        }

        // Tampoco cambiar una fila imposible por otro valor igual de imposible.
        foreach (FilaConceptoDto fila in filasNuevas)
        {
            if (fila.SubtotalFueraDeRango && !EstabaIgual(fila, filasAnteriores))
            {
                return ValidadorImportesPresupuesto.MensajeDemasiadoGrandes;
            }
        }

        return null;
    }

    private async Task<decimal?> ObtenerCotizacionAsync(CancellationToken cancellationToken)
    {
        try
        {
            CotizacionUsd? cotizacion = await _servicioCotizaciones.ObtenerCotizacionVigenteAsync(cancellationToken);

            if (cotizacion != null && cotizacion.Valor > 0)
            {
                return cotizacion.Valor;
            }

            return null;
        }
        catch (CotizacionNoDisponibleException)
        {
            // RNF-13: sin cotización se puede seguir editando. Se revisa lo que no la necesita.
            return null;
        }
    }

    private static bool EstabaIgual(FilaConceptoDto fila, List<FilaConceptoDto> filasAnteriores)
    {
        foreach (FilaConceptoDto anterior in filasAnteriores)
        {
            if (anterior.Id == fila.Id)
            {
                return anterior.Cantidad == fila.Cantidad && anterior.PrecioUnitario == fila.PrecioUnitario;
            }
        }

        return false;
    }

    private static List<FilaConceptoDto> ObtenerFilas(BorradorPresupuestoDto borrador)
    {
        var filas = new List<FilaConceptoDto>();

        foreach (ConceptoBorradorDto concepto in borrador.Conceptos)
        {
            filas.Add(concepto.AFilaDto());
        }

        return filas;
    }
}
