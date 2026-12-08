using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.DTOs.Presupuestos;

// S4-T10 (US-014, RF-37, RF-38): todo lo que se lee de la base para armar el Excel.
//
// Se lee de una sola vez y dentro de la misma transacción, así la planilla nunca mezcla datos
// de dos momentos distintos del presupuesto (por ejemplo, conceptos nuevos con los totales de
// una confirmación anterior).
public class DatosExcelPresupuestoDto
{
    // La fila del presupuesto tal como está guardada: trae el responsable (para el permiso) y la
    // «foto» de la confirmación económica (totales, cotización y fechas).
    public Presupuesto Presupuesto { get; init; } = new Presupuesto();

    public string NombreCliente { get; init; } = string.Empty;

    public string NombreTipoProyecto { get; init; } = string.Empty;

    public string NombreResponsable { get; init; } = string.Empty;

    // Los conceptos guardados en SQL Server, con sus valores históricos. Nunca el borrador temporal.
    public List<FilaConceptoDto> Conceptos { get; init; } = new List<FilaConceptoDto>();

    // Los seis tipos fijos (Material, Mano de obra, ...), con el nombre que tienen en la base.
    public List<TipoConceptoOpcionDto> TiposConcepto { get; init; } = new List<TipoConceptoOpcionDto>();
}

// Una fila de la hoja «Detalle económico» (y de «Materiales y proveedores» si es un material).
// Los campos que no corresponden al tipo de concepto quedan en null y se ven como celdas vacías.
public class FilaExcelConcepto
{
    public int Numero { get; init; }

    public int TipoId { get; init; }

    public string Tipo { get; init; } = string.Empty;

    public string? ConceptoDetectado { get; init; }

    public string? Concepto { get; init; }

    public string? Proveedor { get; init; }

    public decimal? Cantidad { get; init; }

    public UnidadMedida? Unidad { get; init; }

    // Precio unitario histórico (materiales) o importe ingresado (conceptos de importe manual).
    public decimal? PrecioUnitario { get; init; }

    public Moneda? Moneda { get; init; }

    public decimal? PorcentajeMargen { get; init; }

    // Solo uno de los dos tiene valor: el de la moneda original del concepto.
    public decimal? SubtotalUSD { get; init; }

    public decimal? SubtotalUYU { get; init; }
}

// Lo que suma cada tipo de concepto. Lo usan el Resumen y la hoja de margen.
public class SubtotalTipoExcel
{
    public int TipoId { get; init; }

    public string Nombre { get; init; } = string.Empty;

    // Importes en su moneda original, sin convertir.
    public decimal SubtotalUSD { get; init; }

    public decimal SubtotalUYU { get; init; }

    // Todo el tipo expresado en pesos con la cotización confirmada.
    public decimal EquivalenteUYU { get; init; }

    // Solo tiene sentido para los tipos que pueden formar la base del margen (no para el Margen).
    public bool IncluidoEnBaseMargen { get; init; }

    public decimal AporteBaseMargenUYU { get; init; }
}

// Un renglón del resumen por proveedor de la hoja «Materiales y proveedores».
public class ResumenProveedorExcel
{
    public string Proveedor { get; init; } = string.Empty;

    public int CantidadMaterialesDistintos { get; init; }

    public decimal TotalUSD { get; init; }

    public decimal TotalUYU { get; init; }
}

// S4-T10: el contenido completo de la planilla, ya calculado. El generador de Infrastructure solo
// lo acomoda en las cuatro hojas: no hace ninguna cuenta económica por su cuenta.
public class ContenidoExcelPresupuesto
{
    // ----- Datos generales -----
    public string Codigo { get; init; } = string.Empty;

    public string NombreProyecto { get; init; } = string.Empty;

    public string NombreCliente { get; init; } = string.Empty;

    public string NombreTipoProyecto { get; init; } = string.Empty;

    public string NombreResponsable { get; init; } = string.Empty;

    public EstadoPresupuesto Estado { get; init; }

    public int PlazoVigenciaDias { get; init; }

    // Las tres fechas ya vienen en hora de Uruguay.
    public DateTime FechaCreacion { get; init; }

    public DateTime FechaConfirmacion { get; init; }

    public DateTime FechaGeneracion { get; init; }

    // ----- Valores de la confirmación económica -----
    public decimal TotalUSDConfirmado { get; init; }

    public decimal TotalUYUConfirmado { get; init; }

    public decimal CotizacionConfirmada { get; init; }

    public DateOnly FechaPublicacionCotizacion { get; init; }

    // ----- Importes calculados con los conceptos guardados y la cotización confirmada -----
    public decimal SubtotalOriginalUSD { get; init; }

    public decimal SubtotalOriginalUYU { get; init; }

    public decimal CostoAntesDelMargenUYU { get; init; }

    public bool TieneMargen { get; init; }

    // Los tres son null cuando el presupuesto no tiene margen.
    public decimal? PorcentajeMargen { get; init; }

    public decimal? BaseMargenUYU { get; init; }

    public decimal? ImporteMargenUYU { get; init; }

    public List<FilaExcelConcepto> Conceptos { get; init; } = new List<FilaExcelConcepto>();

    // Los seis tipos, en el orden fijo de la base (Material primero, Margen al final).
    public List<SubtotalTipoExcel> SubtotalesPorTipo { get; init; } = new List<SubtotalTipoExcel>();

    public List<ResumenProveedorExcel> Proveedores { get; init; } = new List<ResumenProveedorExcel>();

    // true si algún importe intermedio tiene más cifras de las que Excel puede guardar (15). En ese
    // caso la planilla lo aclara en vez de esconderlo.
    public bool HayImportesConMasCifrasQueExcel { get; set; }
}

// Resultados posibles al pedir el Excel de un presupuesto.
public enum ResultadoGenerarExcel
{
    Generado,
    PresupuestoNoEncontrado,
    AccesoNoPermitido,
    SinDatosConfirmados,
    ConfirmacionDesactualizada,
    DatosNoExportables
}

// Lo que el caso de uso GenerarExcelPresupuesto le devuelve a quien lo llame (más adelante, el
// Controller de S4-T11). El archivo vive solo en memoria: nunca se guarda en ningún lado.
public class ResultadoAccionGenerarExcel
{
    public ResultadoGenerarExcel Estado { get; init; }

    public string? MensajeError { get; init; }

    public byte[]? Archivo { get; init; }

    public string? NombreArchivo { get; init; }

    public static ResultadoAccionGenerarExcel Exito(byte[] archivo, string nombreArchivo)
    {
        return new ResultadoAccionGenerarExcel
        {
            Estado = ResultadoGenerarExcel.Generado,
            Archivo = archivo,
            NombreArchivo = nombreArchivo
        };
    }

    public static ResultadoAccionGenerarExcel Error(ResultadoGenerarExcel estado, string mensaje)
    {
        return new ResultadoAccionGenerarExcel
        {
            Estado = estado,
            MensajeError = mensaje
        };
    }
}
