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
}
