namespace EOP.Gestion.Core.Entidades.Presupuestos;

// S6-T01 (US-004, RF-06): las observaciones del relevamiento de un presupuesto.
// Es un único texto por presupuesto (no una lista de notas): lo que se escribe a mano y, más
// adelante, lo que salga de las transcripciones de audio, va todo acá.
public class Relevamiento
{
    public int Id { get; set; }

    // Cada presupuesto tiene como máximo un relevamiento (lo garantiza un índice único).
    public int PresupuestoId { get; set; }

    // Sin largo máximo (decisión del equipo). Queda en null si el usuario borra todo el texto.
    public string? TextoActual { get; set; }

    // En UTC, como todas las fechas del sistema.
    public DateTime? FechaUltimaModificacion { get; set; }
}
