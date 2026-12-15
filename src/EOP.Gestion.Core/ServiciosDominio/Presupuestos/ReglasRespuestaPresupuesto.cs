using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

// S4-T20 (US-019 y RF-35):
// Define en qué estado se puede registrar
// una respuesta comercial del cliente.
public static class ReglasRespuestaPresupuesto
{
    public static bool EstadoPermiteRegistrarRespuesta(
        EstadoPresupuesto estado)
    {
        return estado ==
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente;
    }

    // Comprobamos que la respuesta recibida sea
    // una de las tres acciones permitidas por RF-35.
    public static bool RespuestaEsValida(
        RespuestaClientePresupuesto respuesta)
    {
        return respuesta == RespuestaClientePresupuesto.Aprobar
            || respuesta == RespuestaClientePresupuesto.Rechazar
            || respuesta == RespuestaClientePresupuesto.SolicitudDeModificacion;
    }
}