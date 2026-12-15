using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Interfaces.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Proyectos
{
    // La preparación del proyecto que nace de un presupuesto aprobado (US-027, RF-52): comprueba
    // que se pueda crear, toma del presupuesto lo que no se vuelve a preguntar y valida lo demás.
    //
    // NO guarda nada ni toca el presupuesto. La aprobación y el proyecto se tienen que guardar
    // juntos, así que eso lo hace AprobarPresupuestoCreandoProyecto (S4-T27), usando el proyecto
    // que deja listo este caso de uso.
    public class PrepararProyectoDerivado
    {
        // Este repositorio ya sabe traer un presupuesto, así que no repetimos esa consulta.
        private readonly IRepositorioConceptosPresupuesto _repositorioPresupuesto;

        private readonly IConsultaReferenciasPresupuesto _consultaReferencias;

        private readonly PrepararProyectoNuevo _prepararProyectoNuevo;

        public PrepararProyectoDerivado(
            IRepositorioConceptosPresupuesto repositorioPresupuesto,
            IConsultaReferenciasPresupuesto consultaReferencias,
            PrepararProyectoNuevo prepararProyectoNuevo)
        {
            _repositorioPresupuesto = repositorioPresupuesto;
            _consultaReferencias = consultaReferencias;
            _prepararProyectoNuevo = prepararProyectoNuevo;
        }

        // Se usa al abrir el formulario: dice si se puede empezar y con qué datos.
        public async Task<ResultadoCreacionDerivada> IniciarAsync(int presupuestoId, CancellationToken cancellationToken = default)
        {
            Presupuesto? presupuesto = await _repositorioPresupuesto.ObtenerPresupuestoAsync(presupuestoId, cancellationToken);

            if (presupuesto == null)
            {
                return new ResultadoCreacionDerivada(SituacionCreacionDerivada.PresupuestoNoEncontrado);
            }

            // Un presupuesto pertenece como máximo a un proyecto: si ya tiene uno, no se crea otro.
            // Va antes que el estado para que un segundo envío del formulario, que encuentra el
            // presupuesto ya aprobado, reciba el motivo más claro.
            if (presupuesto.ProyectoId.HasValue)
            {
                return new ResultadoCreacionDerivada(SituacionCreacionDerivada.PresupuestoConProyecto);
            }

            // RF-35: solo se puede aprobar lo que está esperando la respuesta del cliente.
            if (presupuesto.Estado != EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)
            {
                return new ResultadoCreacionDerivada(SituacionCreacionDerivada.PresupuestoNoPendienteDeRespuesta);
            }

            // RF-52: el cliente pudo haberse inactivado después de crear el presupuesto.
            bool clienteActivo = await _consultaReferencias.ClienteEstaActivoAsync(presupuesto.ClienteId, cancellationToken);

            if (!clienteActivo)
            {
                return new ResultadoCreacionDerivada(SituacionCreacionDerivada.ClienteInactivo);
            }

            ResultadoCreacionDerivada resultado = new ResultadoCreacionDerivada(SituacionCreacionDerivada.Disponible);

            resultado.Proyecto = new Proyecto
            {
                Nombre = presupuesto.NombreProyecto,
                ClienteId = presupuesto.ClienteId,
                TipoProyectoId = presupuesto.TipoProyectoId
            };

            return resultado;
        }

        // Se usa al enviar el formulario, ya dentro de la transacción que aprueba y crea el proyecto.
        // Volvemos a comprobar todo porque desde que se abrió pudo cambiar el presupuesto o
        // inactivarse el cliente.
        public async Task<ResultadoCreacionDerivada> EjecutarAsync(
            int presupuestoId,
            int responsableId,
            DateOnly fechaInicio,
            DateOnly fechaEstimadaFinalizacion,
            CancellationToken cancellationToken = default)
        {
            ResultadoCreacionDerivada resultado = await IniciarAsync(presupuestoId, cancellationToken);

            if (resultado.Proyecto == null)
            {
                return resultado;
            }

            resultado.Proyecto.ResponsableId = responsableId;
            resultado.Proyecto.FechaInicio = fechaInicio;
            resultado.Proyecto.FechaEstimadaFinalizacion = fechaEstimadaFinalizacion;

            // Las reglas de un proyecto nuevo son las mismas que en el alta manual (S4-T26).
            resultado.Errores = await _prepararProyectoNuevo.EjecutarAsync(resultado.Proyecto, cancellationToken);

            return resultado;
        }
    }
}
