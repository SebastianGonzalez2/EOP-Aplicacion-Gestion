using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;

namespace EOP.Gestion.Core.DTOs.Presupuestos;

// Fila en trabajo dentro de los cambios pendientes de un presupuesto antes de guardar (RF-05).
// Las filas que ya están en la base conservan su Id positivo; las nuevas llevan un Id negativo
// temporal (-1, -2, ...) para poder trabajar con ellas durante la elaboración (por ejemplo,
// cambiarles el material o proveedor) antes de persistirlas definitivamente.
public class ConceptoBorradorDto
{
    public int Id { get; set; }

    public int TipoConceptoId { get; set; }

    public string TipoNombre { get; set; } = string.Empty;

    public string? ConceptoDetectado { get; set; }

    public string? Concepto { get; set; }

    public int? MaterialId { get; set; }

    public int? MaterialProveedorId { get; set; }

    public string? ProveedorNombre { get; set; }

    public decimal? Cantidad { get; set; }

    public UnidadMedida? Unidad { get; set; }

    public decimal? PrecioUnitario { get; set; }

    public Moneda? Moneda { get; set; }

    public decimal? PorcentajeMargen { get; set; }

    // Tipos de concepto elegidos como base del margen (solo aplica cuando TipoConceptoId es Margen).
    public List<int> TiposBaseMargen { get; set; } = [];

    // Indica si la fila fue agregada en esta sesión de edición y todavía no existe en SQL Server.
    public bool EsNuevo { get; set; }

    // Indica si una fila que ya existía en SQL Server fue modificada respecto de lo guardado.
    // Así, al guardar el borrador, solo actualizamos las filas modificadas y nunca tocamos los
    // valores históricos de las demás filas (DT-11).
    public bool FueModificado { get; set; }

    public FilaConceptoDto AFilaDto()
    {
        return new FilaConceptoDto(
            Id,
            TipoConceptoId,
            TipoNombre,
            ConceptoDetectado,
            Concepto,
            MaterialId,
            MaterialProveedorId,
            ProveedorNombre,
            Cantidad,
            Unidad,
            PrecioUnitario,
            Moneda)
        {
            PorcentajeMargen = PorcentajeMargen,
            TiposBaseMargen = new List<int>(TiposBaseMargen)
        };
    }

    // Copia los cuatro valores históricos del catálogo (DT-11) junto con la referencia elegida.
    // No toca ConceptoDetectado ni Cantidad, porque pertenecen a la fila y no al catálogo.
    public void CopiarReferencia(ReferenciaCatalogoPresupuestoDto referencia)
    {
        MaterialId = referencia.MaterialId;
        MaterialProveedorId = referencia.MaterialProveedorId;
        ProveedorNombre = referencia.ProveedorNombre;
        Concepto = referencia.NombreMaterial;
        Unidad = referencia.Unidad;
        PrecioUnitario = referencia.PrecioUnitario;
        Moneda = referencia.Moneda;
    }

    public ConceptoBorradorDto Clonar()
    {
        return new ConceptoBorradorDto
        {
            Id = Id,
            TipoConceptoId = TipoConceptoId,
            TipoNombre = TipoNombre,
            ConceptoDetectado = ConceptoDetectado,
            Concepto = Concepto,
            MaterialId = MaterialId,
            MaterialProveedorId = MaterialProveedorId,
            ProveedorNombre = ProveedorNombre,
            Cantidad = Cantidad,
            Unidad = Unidad,
            PrecioUnitario = PrecioUnitario,
            Moneda = Moneda,
            PorcentajeMargen = PorcentajeMargen,
            TiposBaseMargen = new List<int>(TiposBaseMargen),
            EsNuevo = EsNuevo,
            FueModificado = FueModificado
        };
    }
}

// Estado completo de trabajo de un presupuesto mientras el usuario elabora cambios pendientes
// antes de presionar «Guardar borrador» (US-003, RF-05).
public class BorradorPresupuestoDto
{
    public int PresupuestoId { get; set; }

    // Identificador único de esta instancia de borrador temporal.
    // Evita que una pestaña vieja coincida accidentalmente con la versión 1 de un borrador nuevo
    // creado después de guardar el anterior.
    public string BorradorId { get; set; } = string.Empty;

    // Huella calculada sobre los datos persistidos en SQL Server al iniciar la edición.
    // Permite detectar si otra operación modificó el presupuesto antes de guardar este borrador.
    public string HuellaEstadoBase { get; set; } = string.Empty;

    // Versión incremental del borrador temporal en sesión (1, 2, 3...).
    // Permite detectar cuando una pestaña intenta enviar cambios sobre una versión desactualizada.
    public int Version { get; set; } = 1;

    // Secuencia negativa para identificar conceptos nuevos mientras siguen pendientes de guardado.
    public int SiguienteIdTemporal { get; set; } = -1;

    public List<ConceptoBorradorDto> Conceptos { get; set; } = [];

    // S3-T37: Id de las filas guardadas en SQL Server que el usuario eliminó y todavía no guardó.
    // Ya no están en Conceptos, así que hace falta anotarlas aparte para borrarlas al guardar.
    public List<int> IdsEliminados { get; set; } = [];

    // S6-T01 (RF-06): el texto del relevamiento con el que está trabajando el usuario. Al empezar es
    // una copia de lo guardado; vacío significa que no hay observaciones.
    public string TextoRelevamiento { get; set; } = string.Empty;

    // Queda en true cuando el usuario cambió el texto y todavía no presionó «Guardar borrador».
    public bool RelevamientoModificado { get; set; }

    // Cuándo se cambió ese texto (UTC). Se guarda junto con él.
    public DateTime? FechaModificacionRelevamientoUtc { get; set; }

    // True si hay un cambio pendiente de persistencia definitiva: una fila nueva, modificada o
    // eliminada, o el texto del relevamiento.
    // También deja preparada la detección de cambios sin guardar para la advertencia de S3-T15.
    public bool TieneCambiosPendientes
    {
        get
        {
            if (IdsEliminados.Count > 0 || RelevamientoModificado)
            {
                return true;
            }

            foreach (ConceptoBorradorDto concepto in Conceptos)
            {
                if (concepto.EsNuevo || concepto.FueModificado)
                {
                    return true;
                }
            }

            return false;
        }
    }

    // Devuelve la fila con ese Id, o null si no está en el borrador.
    public ConceptoBorradorDto? BuscarConcepto(int conceptoId)
    {
        foreach (ConceptoBorradorDto concepto in Conceptos)
        {
            if (concepto.Id == conceptoId)
            {
                return concepto;
            }
        }

        return null;
    }

    public bool TieneConceptosDeTipo(int tipoConceptoId)
    {
        foreach (ConceptoBorradorDto concepto in Conceptos)
        {
            if (concepto.TipoConceptoId == tipoConceptoId)
            {
                return true;
            }
        }

        return false;
    }

    public int ObtenerSiguienteIdTemporal()
    {
        int idAsignado = SiguienteIdTemporal;
        SiguienteIdTemporal = SiguienteIdTemporal - 1;
        return idAsignado;
    }

    public void IncrementarVersion()
    {
        Version = Version + 1;
    }

    public BorradorPresupuestoDto Clonar()
    {
        var copia = new BorradorPresupuestoDto
        {
            PresupuestoId = PresupuestoId,
            BorradorId = BorradorId,
            HuellaEstadoBase = HuellaEstadoBase,
            Version = Version,
            SiguienteIdTemporal = SiguienteIdTemporal,
            IdsEliminados = new List<int>(IdsEliminados),
            TextoRelevamiento = TextoRelevamiento,
            RelevamientoModificado = RelevamientoModificado,
            FechaModificacionRelevamientoUtc = FechaModificacionRelevamientoUtc
        };

        foreach (ConceptoBorradorDto concepto in Conceptos)
        {
            copia.Conceptos.Add(concepto.Clonar());
        }

        return copia;
    }
}
