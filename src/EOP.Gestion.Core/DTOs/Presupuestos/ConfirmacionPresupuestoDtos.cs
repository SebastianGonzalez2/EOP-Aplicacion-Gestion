namespace EOP.Gestion.Core.DTOs.Presupuestos;

// S3-T23 (RF-31): los valores que se van a conservar al confirmar. Los calcula siempre el
// servidor; nunca se toman de lo que envía el navegador.
public record DatosConfirmacionPresupuesto(
    decimal TotalUYU,
    decimal TotalUSD,
    decimal Cotizacion,
    DateOnly FechaCotizacion,
    DateTime FechaConfirmacionUtc);

// La cotización que el usuario estaba viendo en el resumen cuando apretó el botón. Solo sirve
// para comparar: si la vigente ya es otra, no confirmamos y le mostramos los valores nuevos.
public record CotizacionVistaDto(decimal Valor, DateOnly FechaPublicacion);

// Resultados posibles de «Confirmar datos y continuar».
public enum ResultadoConfirmarDatos
{
    Confirmado,
    EdicionNoPermitida,
    BorradorNoVigente,
    DatosInvalidos,
    CotizacionNoDisponible,
    CotizacionModificada,
    ConflictoConcurrencia
}

// Lo que el caso de uso ConfirmarDatosPresupuesto le devuelve al Controller.
public class ResultadoAccionConfirmarDatos
{
    public ResultadoConfirmarDatos Estado { get; init; }

    public string? MensajeError { get; init; }

    public static ResultadoAccionConfirmarDatos Exito()
    {
        return new ResultadoAccionConfirmarDatos
        {
            Estado = ResultadoConfirmarDatos.Confirmado
        };
    }

    public static ResultadoAccionConfirmarDatos Error(ResultadoConfirmarDatos estado, string mensaje)
    {
        return new ResultadoAccionConfirmarDatos
        {
            Estado = estado,
            MensajeError = mensaje
        };
    }
}
