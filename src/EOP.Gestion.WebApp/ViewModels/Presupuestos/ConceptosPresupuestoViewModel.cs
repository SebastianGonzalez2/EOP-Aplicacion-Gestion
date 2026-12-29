using System.Globalization;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.Comun;

namespace EOP.Gestion.WebApp.ViewModels.Presupuestos;

public class ConceptosPresupuestoViewModel
{
    public int PresupuestoId { get; init; }
    public string Codigo { get; init; } = string.Empty;

    // UI-presupuestos: información general del presupuesto (cliente, tipo de proyecto,
    // responsable, fechas y estado) que se muestra arriba de la tabla de conceptos.
    public required PresupuestoDetalleDto Informacion { get; init; }

    public bool PuedeAgregar { get; init; }

    // S3-T21 (US-013): decide si mostramos el acceso al resumen. El servidor lo vuelve a
    // comprobar cuando se abre esa pantalla.
    public bool PuedeVerResumen { get; init; }

    public string? MensajeErrorCotizacion { get; init; }
    public CotizacionUsd? CotizacionUtilizada { get; init; }
    // Totales generales del presupuesto en ambas monedas.
    // Pueden ser null cuando no disponemos de una cotización válida.
    public decimal? TotalUYU { get; init; }
    public decimal? TotalUSD { get; init; }

    // S3-T37 (tercera auditoría): totales exactos para presentar siempre el resultado redondeado a
    // dos decimales sin perder precisión cuando supera el límite de decimal con escala 2.
    public ImporteExacto? TotalUYUExacto { get; init; }
    public ImporteExacto? TotalUSDExacto { get; init; }
    public bool TieneCambiosPendientes { get; init; }
    public string? BorradorId { get; init; }
    public int VersionBorrador { get; init; }
    public string? HuellaEstadoBase { get; init; }
    public IReadOnlyList<FilaConceptoDto> Filas { get; init; } = [];
    public IReadOnlyList<TipoBaseMargenDto> TiposBaseMargen { get; init; } = [];
    public IReadOnlyList<TipoConceptoOpcionDto> Tipos { get; init; } = [];
    public ConceptoManualViewModel Entrada { get; init; } = new();

    // S3-T37: datos del modal «Editar concepto». Solo importan cuando el servidor rechazó la edición
    // y hay que volver a mostrar lo que el usuario había escrito.
    public EdicionConceptoViewModel Edicion { get; init; } = new();

    // S3-T37: true cuando la pantalla vuelve con errores del modal «Editar concepto». Así sabemos
    // cuál de los dos modales hay que reabrir.
    public bool VolvioPorErrorDeEdicion { get; init; }

    // S6-T01 (US-004): observaciones escritas que se muestran en el panel «Relevamiento».
    public string TextoRelevamiento { get; init; } = string.Empty;

    // S6-T01: lo que el usuario había escrito cuando el servidor rechazó el diálogo del relevamiento.
    // Es null mientras no haya pasado eso.
    public string? TextoRelevamientoRechazado { get; init; }

    public bool VolvioPorErrorDeRelevamiento
    {
        get { return TextoRelevamientoRechazado != null; }
    }
}

// S3-T37: lo que manda el modal «Editar concepto». Los números llegan como texto y los interpreta el
// servidor, igual que en «Agregar concepto». El tipo no viaja: sale siempre de la fila.
public class EdicionConceptoViewModel
{
    public int ConceptoId { get; set; }
    public string? Cantidad { get; set; }
    public string? Descripcion { get; set; }
    public string? Importe { get; set; }
    public Moneda? Moneda { get; set; }
    public string? PorcentajeMargen { get; set; }
    public List<int> TiposBaseSeleccionados { get; set; } = [];
}

// S3-T37: datos de la tabla para elegir la base del margen, que comparten «Agregar concepto» y
// «Editar concepto».
public class TablaBaseMargenViewModel
{
    public required IReadOnlyList<TipoBaseMargenDto> Tipos { get; init; }
    public required IReadOnlyCollection<int> Seleccionados { get; init; }

    // Nombre del campo que se envía y comienzo del id de cada casilla. Cambian en cada modal para
    // que no haya dos elementos con el mismo id en la página.
    public required string NombreCampo { get; init; }
    public required string PrefijoId { get; init; }
}

public class ConceptoManualViewModel
{
    public int TipoId { get; set; }
    public string? Descripcion { get; set; }
    public string? Importe { get; set; }
    public Moneda? Moneda { get; set; }
    public int? ReferenciaId { get; set; }

    // UI-presupuestos: material elegido en el selector del modal. Solo sirve para volver a
    // mostrar sus referencias si el servidor rechaza el envío; el caso de uso no lo usa, porque
    // el material se deduce siempre de la referencia (ReferenciaId).
    public int? MaterialId { get; set; }

    public string? Cantidad { get; set; }

    // Porcentaje que el usuario quiere aplicar como margen.
    public string? PorcentajeMargen { get; set; }

    // Id de los tipos elegidos para formar la base del margen.
    public List<int> TiposBaseSeleccionados { get; set; } = [];

    public static bool InterpretarDecimal(string? texto, out decimal? valor)
    {
        valor = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        // Aceptamos coma o punto decimal, sin separadores de miles para evitar importes ambiguos.
        string numero = texto.Trim().Replace(',', '.');
        string[] partes = numero.Split('.');
        if (partes.Length == 2 && partes[1].TrimEnd('0').Length > ValidadorPrecioUnitario.CantidadMaximaDeDecimales)
        {
            return false;
        }

        if (!decimal.TryParse(numero, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out decimal convertido))
        {
            return false;
        }

        valor = convertido;
        return true;
    }
}
