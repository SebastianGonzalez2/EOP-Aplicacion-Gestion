using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

// S4-T18 (US-018, RF-34 y RF-36):
// Calcula el vencimiento del presupuesto sumando
// el plazo de vigencia a la fecha del envío externo.
public static class CalculadorVencimientoPresupuesto
{
    public static bool IntentarCalcular(
        DateOnly fechaEnvio,
        int plazoVigenciaDias,
        out DateOnly fechaVencimiento)
    {
        fechaVencimiento = default;

        // El plazo de vigencia debe ser de al menos un día.
        if (plazoVigenciaDias <= 0)
        {
            return false;
        }

        // DT-11: evitamos que la suma produzca
        // una fecha superior a la máxima representable.
        int diasDisponibles =
            DateOnly.MaxValue.DayNumber - fechaEnvio.DayNumber;

        if (plazoVigenciaDias > diasDisponibles)
        {
            return false;
        }

        // Se cuentan días corridos, incluyendo
        // fines de semana y feriados.
        fechaVencimiento =
            fechaEnvio.AddDays(plazoVigenciaDias);

        return true;
    }

    // S4-T24 (US-019, RF-35 y RF-36):
    // Determina si un presupuesto enviado debe pasar
    // a Vencido según la fecha actual de Uruguay.
    // Esta regla también se podrá reutilizar en US-020.
    public static bool EstaVencido(
        Presupuesto presupuesto,
        DateOnly fechaActual)
    {
        // Solo pueden vencer los presupuestos enviados
        // que todavía están pendientes de respuesta.
        if (presupuesto.Estado !=
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)
        {
            return false;
        }

        // Si no existe una fecha de vencimiento registrada,
        // no podemos determinar que el plazo haya terminado.
        if (!presupuesto.FechaVencimiento.HasValue)
        {
            return false;
        }

        // El presupuesto vence el mismo día en que
        // se cumple la fecha de vencimiento.
        return fechaActual >= presupuesto.FechaVencimiento.Value;
    }
}