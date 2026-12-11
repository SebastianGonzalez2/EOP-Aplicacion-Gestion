using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S4-T16 (US-017, RF-32): «Enviar a revisión interna».
//
// El recorrido es:
// 1. Buscar el presupuesto.
// 2. Comprobar que el usuario puede (RF-73): Operador solo si es el Responsable; Supervisor y
//    Administrador, cualquiera. Esto se verifica acá, en el servidor, no en la vista (RNF-4).
// 3. Comprobar el estado (Borrador o Solicitud de modificación del cliente), que los datos
//    económicos estén confirmados y al día, y que haya un PDF comercial vigente (S4-T15).
// 4. Pedirle al repositorio que cambie el estado: él vuelve a comprobar todo dentro de una
//    transacción, porque el presupuesto pudo cambiar mientras tanto.
//
// Enviar a revisión interna NO confirma la revisión ni registra ningún envío al cliente:
// eso es de US-018. Acá solamente cambia el estado a Para revisión interna.
public class EnviarARevisionInternaPresupuesto
{
    private readonly IRepositorioPresupuestos _repositorioPresupuestos;

    private readonly IRepositorioConceptosPresupuesto _repositorioConceptos;

    public EnviarARevisionInternaPresupuesto(
        IRepositorioPresupuestos repositorioPresupuestos,
        IRepositorioConceptosPresupuesto repositorioConceptos)
    {
        _repositorioPresupuestos = repositorioPresupuestos;
        _repositorioConceptos = repositorioConceptos;
    }

    public async Task<ResultadoEnviarARevisionInterna> EjecutarAsync(
        int presupuestoId,
        Usuario usuario,
        CancellationToken cancellationToken = default)
    {
        // 1. Buscamos el presupuesto.
        Presupuesto? presupuesto = await _repositorioConceptos.ObtenerPresupuestoAsync(
            presupuestoId, cancellationToken);

        if (presupuesto == null)
        {
            return CrearResultado(EstadoEnviarARevisionInterna.PresupuestoNoEncontrado);
        }

        // 2. Primero los permisos: a quien no puede actuar no le contamos nada más del presupuesto.
        if (!PermisosConceptosPresupuesto.PuedeEnviarARevisionInterna(presupuesto, usuario))
        {
            return CrearResultado(EstadoEnviarARevisionInterna.AccesoNoPermitido);
        }

        // 3. Estado, datos confirmados y PDF vigente.
        EstadoEnviarARevisionInterna? motivoDeRechazo =
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto);

        if (motivoDeRechazo != null)
        {
            return CrearResultado(motivoDeRechazo.Value);
        }

        // 4. El repositorio cambia el estado con las comprobaciones repetidas dentro de la transacción.
        // Si lanza una excepción, la transacción se deshace y el estado anterior queda intacto.
        EstadoEnviarARevisionInterna resultado =
            await _repositorioPresupuestos.EnviarARevisionInternaSiCumpleAsync(
                presupuestoId, usuario, cancellationToken);

        return CrearResultado(resultado);
    }

    // Mensaje que se le muestra al usuario para cada resultado. Lo usa también la pantalla
    // Documentos para explicar por qué el botón no está disponible.
    public static string? ObtenerMensaje(EstadoEnviarARevisionInterna estado)
    {
        switch (estado)
        {
            case EstadoEnviarARevisionInterna.Enviado:
                return null;

            case EstadoEnviarARevisionInterna.PresupuestoNoEncontrado:
                return "El presupuesto no existe.";

            case EstadoEnviarARevisionInterna.AccesoNoPermitido:
                return "No tenés permiso para enviar este presupuesto a revisión interna.";

            case EstadoEnviarARevisionInterna.EstadoNoPermitido:
                return "Solo se puede enviar a revisión interna un presupuesto en Borrador o en Solicitud de modificación del cliente.";

            case EstadoEnviarARevisionInterna.SinDatosConfirmados:
                return "Primero tenés que confirmar los datos del presupuesto.";

            case EstadoEnviarARevisionInterna.ConfirmacionDesactualizada:
                return "Confirmá nuevamente los datos del presupuesto antes de enviarlo a revisión interna.";

            case EstadoEnviarARevisionInterna.SinPdfVigente:
                return "Para enviar el presupuesto a revisión interna tiene que haber una propuesta comercial PDF vigente. Cargá un PDF actualizado.";

            default:
                return "No se pudo enviar el presupuesto a revisión interna porque cambió mientras se procesaba la solicitud. Volvé a consultar sus datos.";
        }
    }

    private static ResultadoEnviarARevisionInterna CrearResultado(
        EstadoEnviarARevisionInterna estado)
    {
        return new ResultadoEnviarARevisionInterna(estado, ObtenerMensaje(estado));
    }
}
