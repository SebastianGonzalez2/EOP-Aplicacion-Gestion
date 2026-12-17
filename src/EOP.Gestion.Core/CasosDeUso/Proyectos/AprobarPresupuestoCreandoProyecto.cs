using EOP.Gestion.Core.CasosDeUso.Usuarios;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Proyectos
{
    // S4-T27 (US-027, RF-35 y RF-52): aprueba un presupuesto que no tenía proyecto y crea el
    // proyecto, las dos cosas juntas. Si algo sale mal no queda ninguna de las dos.
    //
    // Las reglas no están acá: PrepararProyectoDerivado comprueba el presupuesto, el cliente y los
    // datos del proyecto, y el repositorio de proyectos genera el código, igual que en el alta
    // manual. Esta clase solo pone los pasos en orden dentro de una misma transacción.
    public class AprobarPresupuestoCreandoProyecto
    {
        private readonly IRepositorioAprobacionPresupuesto _repositorioAprobacion;
        private readonly VerificarUsuarioHabilitado _verificarUsuarioHabilitado;
        private readonly PrepararProyectoDerivado _prepararProyectoDerivado;
        private readonly IRepositorioProyectos _repositorioProyectos;

        public AprobarPresupuestoCreandoProyecto(
            IRepositorioAprobacionPresupuesto repositorioAprobacion,
            VerificarUsuarioHabilitado verificarUsuarioHabilitado,
            PrepararProyectoDerivado prepararProyectoDerivado,
            IRepositorioProyectos repositorioProyectos)
        {
            _repositorioAprobacion = repositorioAprobacion;
            _verificarUsuarioHabilitado = verificarUsuarioHabilitado;
            _prepararProyectoDerivado = prepararProyectoDerivado;
            _repositorioProyectos = repositorioProyectos;
        }

        // Si la situación es ProyectoCreado, el proyecto ya está guardado con su Id y su código, y el
        // presupuesto quedó Aprobado. En cualquier otro caso no se creó ningún proyecto
        // ni se registró la aprobación.
        // S4-T24: si se detecta el vencimiento, se guarda únicamente el estado Vencido.
        public async Task<ResultadoCreacionDerivada> EjecutarAsync(
            int presupuestoId,
            string? entraObjectId,
            int responsableId,
            DateOnly fechaInicio,
            DateOnly fechaEstimadaFinalizacion,
            CancellationToken cancellationToken = default)
        {
            // Pedimos el turno ANTES de comprobar nada. Si alguien envía el formulario dos veces, el
            // segundo envío espera acá hasta que termine el primero, y recién entonces lee el
            // presupuesto: lo encuentra aprobado y no crea otro proyecto.
            // Los return sin confirmar descartan todo lo hecho.
            await using IBloqueoPresupuesto bloqueo =
                await _repositorioAprobacion.BloquearPresupuestoAsync(
                    presupuestoId,
                    cancellationToken);

            // RNF-4: el usuario y su rol salen de la base, por si cambiaron con la pantalla abierta.
            Usuario? usuario =
                await _verificarUsuarioHabilitado.ObtenerUsuarioHabilitadoAsync(
                    entraObjectId,
                    cancellationToken);

            if (usuario == null
                || !PermisosConceptosPresupuesto.PuedeRegistrarRespuesta(usuario))
            {
                return new ResultadoCreacionDerivada(
                    SituacionCreacionDerivada.AccesoNoPermitido);
            }

            // S4-T24 (RF-35 y RF-36):
            // El presupuesto pudo vencer mientras el usuario
            // completaba el formulario de creación del proyecto.
            bool presupuestoVencido =
                await _repositorioAprobacion.MarcarVencidoSiCorrespondeAsync(
                    presupuestoId,
                    cancellationToken);

            if (presupuestoVencido)
            {
                // Confirmamos únicamente el cambio a Vencido.
                // Todavía no se creó ningún proyecto ni se aprobó
                // el presupuesto.
                await bloqueo.ConfirmarAsync(cancellationToken);

                return new ResultadoCreacionDerivada(
                    SituacionCreacionDerivada.PresupuestoVencido);
            }

            // Vuelve a comprobar el estado del presupuesto, el cliente, el responsable y las fechas.
            // Como estamos dentro del turno, lo que se lee acá ya no cambia hasta que terminemos.
            ResultadoCreacionDerivada preparacion =
                await _prepararProyectoDerivado.EjecutarAsync(
                    presupuestoId,
                    responsableId,
                    fechaInicio,
                    fechaEstimadaFinalizacion,
                    cancellationToken);

            if (preparacion.Proyecto == null
                || preparacion.Errores.Count > 0)
            {
                return preparacion;
            }

            Proyecto proyecto = preparacion.Proyecto;

            // Guarda el proyecto con su código y su participante, pero todavía dentro del turno.
            await _repositorioProyectos.AgregarConCodigoAsignadoAsync(
                proyecto,
                cancellationToken);

            bool seAprobo =
                await _repositorioAprobacion.AprobarConProyectoNuevoAsync(
                    presupuestoId,
                    proyecto.Id,
                    cancellationToken);

            if (!seAprobo)
            {
                // Al salir sin confirmar también se descarta el proyecto que acabamos de guardar.
                return new ResultadoCreacionDerivada(
                    SituacionCreacionDerivada.NoCompletada);
            }

            // Recién acá quedan guardados el proyecto y la aprobación, los dos a la vez.
            await bloqueo.ConfirmarAsync(cancellationToken);

            ResultadoCreacionDerivada resultado =
                new ResultadoCreacionDerivada(
                    SituacionCreacionDerivada.ProyectoCreado);

            resultado.Proyecto = proyecto;

            return resultado;
        }
    }
}