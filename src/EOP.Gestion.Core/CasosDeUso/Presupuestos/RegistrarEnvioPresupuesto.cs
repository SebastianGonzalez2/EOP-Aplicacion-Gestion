using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S4-T18 (US-018, RF-33, RF-34 y RF-36):
// Registra el envío externo de la propuesta comercial
// únicamente cuando el usuario confirma que lo realizó.
public class RegistrarEnvioPresupuesto
{
    private readonly IRepositorioEnvioPresupuesto _repositorioEnvio;

    // Reloj inyectable para obtener la fecha actual
    // y poder controlar las fechas en las pruebas.
    private readonly TimeProvider _reloj;

    public RegistrarEnvioPresupuesto(
        IRepositorioEnvioPresupuesto repositorioEnvio,
        TimeProvider reloj)
    {
        _repositorioEnvio = repositorioEnvio;
        _reloj = reloj;
    }

    public async Task<ResultadoRegistroEnvioPresupuesto> EjecutarAsync(
        int presupuestoId,
        Usuario usuario,
        MedioEnvioPresupuesto? medioEnvio,
        DateOnly? fechaEnvio,
        bool envioConfirmado,
        CancellationToken cancellationToken = default)
    {
        // 1. Solo un Supervisor o Administrador activo
        // puede registrar el envío comercial.
        if (!PermisosConceptosPresupuesto.PuedeRegistrarEnvio(usuario))
        {
            return new ResultadoRegistroEnvioPresupuesto(
                EstadoRegistroEnvioPresupuesto.AccesoNoPermitido,
                "No tenés permiso para registrar el envío.");
        }

        // 2. Seleccionar un medio o abrir WhatsApp
        // no significa que el envío se haya realizado.
        if (!envioConfirmado)
        {
            return new ResultadoRegistroEnvioPresupuesto(
                EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
                "Confirmá que enviaste la propuesta comercial al cliente.");
        }

        // 3. El usuario debe seleccionar un medio de envío.
        if (!medioEnvio.HasValue
            || (medioEnvio.Value != MedioEnvioPresupuesto.CorreoElectronico
                && medioEnvio.Value != MedioEnvioPresupuesto.WhatsApp))
        {
            return new ResultadoRegistroEnvioPresupuesto(
                EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
                "Seleccioná un medio de envío válido.");
        }

        // 4. La fecha del envío es obligatoria.
        if (!fechaEnvio.HasValue)
        {
            return new ResultadoRegistroEnvioPresupuesto(
                EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
                "Ingresá la fecha del envío.");
        }

        // 5. Obtenemos la fecha actual en Uruguay.
        // No dependemos de la zona horaria del servidor.
        DateTime fechaActualUtc = _reloj.GetUtcNow().UtcDateTime;

        DateOnly fechaActual = DateOnly.FromDateTime(
            ZonaHorariaUruguay.ConvertirUtcALocal(fechaActualUtc));

        // 6. No se permite registrar un envío futuro.
        if (fechaEnvio.Value > fechaActual)
        {
            return new ResultadoRegistroEnvioPresupuesto(
                EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
                "La fecha de envío no puede ser posterior a la fecha actual.");
        }

        // 7. El repositorio vuelve a verificar las condiciones
        // del presupuesto y registra todos los datos dentro
        // de una única transacción.
        return await _repositorioEnvio.RegistrarEnvioAsync(
            presupuestoId,
            usuario,
            medioEnvio.Value,
            fechaEnvio.Value,
            fechaActual,
            cancellationToken);
    }
}