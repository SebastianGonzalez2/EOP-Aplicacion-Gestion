using EOP.Gestion.Core.CasosDeUso.Usuarios;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;

namespace EOP.Gestion.Core.CasosDeUso.Proyectos
{
    public class ModificarProyecto
    {
        private readonly IRepositorioProyectos _repositorioProyectos;
        private readonly VerificarUsuarioHabilitado _verificarUsuarioHabilitado;
        private readonly IConsultaReferenciasPresupuesto _consultaReferencias;

        public ModificarProyecto(
            IRepositorioProyectos repositorioProyectos,
            VerificarUsuarioHabilitado verificarUsuarioHabilitado,
            IConsultaReferenciasPresupuesto consultaReferencias)
        {
            _repositorioProyectos = repositorioProyectos;
            _verificarUsuarioHabilitado = verificarUsuarioHabilitado;
            _consultaReferencias = consultaReferencias;
        }

        // Buscamos el proyecto y verificamos si el usuario puede modificarlo.
        public async Task<(ResultadoModificarProyecto Resultado, Proyecto? Proyecto)>
            ObtenerParaModificarAsync(
                int proyectoId,
                string? entraObjectId,
                CancellationToken cancellationToken = default)
        {
            Usuario? usuario = await _verificarUsuarioHabilitado
                .ObtenerUsuarioHabilitadoAsync(
                    entraObjectId, cancellationToken);

            if (usuario == null)
            {
                return (ResultadoModificarProyecto.SinAutorizacion, null);
            }

            Proyecto? proyecto = await _repositorioProyectos
                .ObtenerPorIdAsync(proyectoId, cancellationToken);

            if (proyecto == null)
            {
                return (ResultadoModificarProyecto.ProyectoNoEncontrado, null);
            }

            if (!PermisosProyecto.PuedeModificarDatosGenerales(proyecto, usuario))
            {
                return (ResultadoModificarProyecto.SinAutorizacion, null);
            }

            return (ResultadoModificarProyecto.Autorizado, proyecto);
        }

        // La ficha usa este método para saber si debe mostrar el botón de edición.
        public async Task<bool> PuedeModificarAsync(
            int proyectoId,
            string? entraObjectId,
            CancellationToken cancellationToken = default)
        {
            var consulta = await ObtenerParaModificarAsync(
                proyectoId, entraObjectId, cancellationToken);

            return consulta.Resultado == ResultadoModificarProyecto.Autorizado;
        }

        public async Task<(ResultadoModificarProyecto Resultado, List<ErrorProyectoDto> Errores)>
            EjecutarAsync(
                int proyectoId,
                string? nombre,
                int? tipoProyectoId,
                DateOnly? fechaInicio,
                DateOnly? fechaEstimadaFinalizacion,
                string? entraObjectId,
                CancellationToken cancellationToken = default)
        {
            // Volvemos a comprobar los permisos cuando llega la solicitud
            // de guardado. Ocultar el botón no alcanza como seguridad.
            var consulta = await ObtenerParaModificarAsync(
                proyectoId, entraObjectId, cancellationToken);

            List<ErrorProyectoDto> errores = new List<ErrorProyectoDto>();

            if (consulta.Proyecto == null)
            {
                return (consulta.Resultado, errores);
            }

            Proyecto proyecto = consulta.Proyecto;

            string nombreNormalizado = string.Empty;

            if (nombre != null)
            {
                nombreNormalizado = nombre.Trim();
            }

            if (string.IsNullOrWhiteSpace(nombreNormalizado))
            {
                errores.Add(new ErrorProyectoDto(
                    nameof(Proyecto.Nombre),
                    "El nombre del proyecto es obligatorio."));
            }
            else if (nombreNormalizado.Length > PrepararProyectoNuevo.LargoMaximoNombre)
            {
                errores.Add(new ErrorProyectoDto(
                    nameof(Proyecto.Nombre),
                    "El nombre no puede superar los 200 caracteres."));
            }

            if (!tipoProyectoId.HasValue)
            {
                errores.Add(new ErrorProyectoDto(
                    nameof(Proyecto.TipoProyectoId),
                    "Seleccioná un tipo de proyecto."));
            }
            else
            {
                bool tipoExiste = await _consultaReferencias
                    .TipoProyectoExisteAsync(
                        tipoProyectoId.Value, cancellationToken);

                if (!tipoExiste)
                {
                    errores.Add(new ErrorProyectoDto(
                        nameof(Proyecto.TipoProyectoId),
                        "El tipo de proyecto seleccionado no existe."));
                }
            }

            bool faltaFechaInicio =
                !fechaInicio.HasValue || fechaInicio.Value == default;

            bool faltaFechaFinalizacion =
                !fechaEstimadaFinalizacion.HasValue ||
                fechaEstimadaFinalizacion.Value == default;

            if (faltaFechaInicio)
            {
                errores.Add(new ErrorProyectoDto(
                    nameof(Proyecto.FechaInicio),
                    "Ingresá la fecha de inicio."));
            }

            if (faltaFechaFinalizacion)
            {
                errores.Add(new ErrorProyectoDto(
                    nameof(Proyecto.FechaEstimadaFinalizacion),
                    "Ingresá la fecha estimada de finalización."));
            }

            // Reutilizamos la misma validación que se utiliza
            // cuando se crea un proyecto.
            if (fechaInicio.HasValue && fechaEstimadaFinalizacion.HasValue &&
                !faltaFechaInicio && !faltaFechaFinalizacion)
            {
                if (ValidadorFechasProyecto.FinalizacionEsAnteriorAlInicio(
                    fechaInicio.Value,
                    fechaEstimadaFinalizacion.Value))
                {
                    errores.Add(new ErrorProyectoDto(
                        nameof(Proyecto.FechaEstimadaFinalizacion),
                        ValidadorFechasProyecto.MensajeFinalizacionAnteriorAlInicio));
                }
            }

            // Si hay algún error, no modificamos nada en la base de datos.
            if (errores.Count > 0)
            {
                return (ResultadoModificarProyecto.DatosInvalidos, errores);
            }

            bool seGuardo = await _repositorioProyectos
                .ActualizarDatosGeneralesAsync(
                    proyecto.Id,
                    proyecto.ResponsableId,
                    nombreNormalizado,
                    tipoProyectoId.GetValueOrDefault(),
                    fechaInicio.GetValueOrDefault(),
                    fechaEstimadaFinalizacion.GetValueOrDefault(),
                    cancellationToken);

            if (!seGuardo)
            {
                return (ResultadoModificarProyecto.ResponsableModificado, errores);
            }

            return (ResultadoModificarProyecto.Modificado, errores);
        }
    }
}