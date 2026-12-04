using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Core.Interfaces.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;

namespace EOP.Gestion.Core.CasosDeUso.Proyectos
{
    // La acción completa de "crear un proyecto manualmente" (US-026, RF-48): valida los datos
    // y, si está todo bien, completa lo que pone el sistema y lo guarda.
    public class CrearProyecto
    {
        public const int LargoMaximoNombre = 200;

        private readonly IRepositorioProyectos _repositorioProyectos;

        // Aunque la interfaz es de presupuestos, las dos preguntas que responde (si el cliente
        // está activo y si el tipo de proyecto existe) son las mismas que necesita un proyecto.
        private readonly IConsultaReferenciasPresupuesto _consultaReferencias;

        private readonly IRepositorioUsuarios _repositorioUsuarios;

        // El reloj viene de afuera para poder fijar la fecha en las pruebas.
        private readonly TimeProvider _relojDelSistema;

        public CrearProyecto(
            IRepositorioProyectos repositorioProyectos,
            IConsultaReferenciasPresupuesto consultaReferencias,
            IRepositorioUsuarios repositorioUsuarios,
            TimeProvider relojDelSistema)
        {
            _repositorioProyectos = repositorioProyectos;
            _consultaReferencias = consultaReferencias;
            _repositorioUsuarios = repositorioUsuarios;
            _relojDelSistema = relojDelSistema;
        }

        // Devuelve la lista de errores para el usuario. Vacía quiere decir que el proyecto
        // se guardó, y en ese caso el proyecto recibido ya queda con su Id y su código.
        public async Task<List<ErrorProyectoDto>> EjecutarAsync(Proyecto proyecto, CancellationToken cancellationToken = default)
        {
            List<ErrorProyectoDto> errores = new List<ErrorProyectoDto>();

            // Quitamos los espacios sobrantes de los extremos.
            string nombre = string.Empty;

            if (proyecto.Nombre != null)
            {
                nombre = proyecto.Nombre.Trim();
            }

            ValidarNombre(nombre, errores);
            ValidarFechas(proyecto, errores);

            await ValidarClienteAsync(proyecto.ClienteId, errores, cancellationToken);
            await ValidarTipoProyectoAsync(proyecto.TipoProyectoId, errores, cancellationToken);
            await ValidarResponsableAsync(proyecto.ResponsableId, errores, cancellationToken);

            if (errores.Count > 0)
            {
                return errores;
            }

            // Completamos los datos que establece el sistema.
            proyecto.Nombre = nombre;
            // RF-48: todo proyecto arranca Pendiente de inicio, venga lo que venga cargado.
            proyecto.Estado = EstadoProyecto.PendienteDeInicio;
            // La fecha se guarda en UTC; recién al mostrarla o armar el código se pasa a hora de Uruguay.
            proyecto.FechaCreacion = _relojDelSistema.GetUtcNow().UtcDateTime;
            // RF-48 y RF-56: el Responsable queda como participante sin que nadie tenga que agregarlo.
            proyecto.IncorporarParticipante(proyecto.ResponsableId);

            // El repositorio genera el código y guarda el proyecto junto con su participante.
            await _repositorioProyectos.AgregarConCodigoAsignadoAsync(proyecto, cancellationToken);

            return errores;
        }

        private static void ValidarNombre(string nombre, List<ErrorProyectoDto> errores)
        {
            if (string.IsNullOrWhiteSpace(nombre))
            {
                errores.Add(new ErrorProyectoDto(nameof(Proyecto.Nombre), "El nombre del proyecto es obligatorio."));
            }
            else if (nombre.Length > LargoMaximoNombre)
            {
                errores.Add(new ErrorProyectoDto(nameof(Proyecto.Nombre), "El nombre no puede superar los 200 caracteres."));
            }
        }

        // En un proyecto manual las dos fechas son obligatorias (RF-48). Una fecha sin completar
        // queda con el valor por defecto de DateOnly.
        private static void ValidarFechas(Proyecto proyecto, List<ErrorProyectoDto> errores)
        {
            bool faltaFechaInicio = proyecto.FechaInicio == default;
            bool faltaFechaFinalizacion = proyecto.FechaEstimadaFinalizacion == default;

            if (faltaFechaInicio)
            {
                errores.Add(new ErrorProyectoDto(nameof(Proyecto.FechaInicio), "Ingresá la fecha de inicio."));
            }

            if (faltaFechaFinalizacion)
            {
                errores.Add(new ErrorProyectoDto(nameof(Proyecto.FechaEstimadaFinalizacion), "Ingresá la fecha estimada de finalización."));
            }

            if (faltaFechaInicio || faltaFechaFinalizacion)
            {
                return;
            }

            bool terminaAntesDeEmpezar = ValidadorFechasProyecto.FinalizacionEsAnteriorAlInicio(
                proyecto.FechaInicio,
                proyecto.FechaEstimadaFinalizacion);

            if (terminaAntesDeEmpezar)
            {
                errores.Add(new ErrorProyectoDto(
                    nameof(Proyecto.FechaEstimadaFinalizacion),
                    ValidadorFechasProyecto.MensajeFinalizacionAnteriorAlInicio));
            }
        }

        // El navegador solo deja elegir lo que está en las listas, pero cualquiera puede mandar
        // otro Id a mano. Por eso comprobamos en el servidor que lo elegido sea válido.
        private async Task ValidarClienteAsync(int clienteId, List<ErrorProyectoDto> errores, CancellationToken cancellationToken)
        {
            bool clienteActivo = await _consultaReferencias.ClienteEstaActivoAsync(clienteId, cancellationToken);

            if (!clienteActivo)
            {
                errores.Add(new ErrorProyectoDto(nameof(Proyecto.ClienteId), "El cliente seleccionado no existe o está inactivo."));
            }
        }

        private async Task ValidarTipoProyectoAsync(int tipoProyectoId, List<ErrorProyectoDto> errores, CancellationToken cancellationToken)
        {
            bool tipoProyectoExiste = await _consultaReferencias.TipoProyectoExisteAsync(tipoProyectoId, cancellationToken);

            if (!tipoProyectoExiste)
            {
                errores.Add(new ErrorProyectoDto(nameof(Proyecto.TipoProyectoId), "El tipo de proyecto seleccionado no existe."));
            }
        }

        // El Responsable puede tener cualquier rol, pero tiene que estar activo (RF-48).
        private async Task ValidarResponsableAsync(int responsableId, List<ErrorProyectoDto> errores, CancellationToken cancellationToken)
        {
            Usuario? responsable = await _repositorioUsuarios.ObtenerPorIdAsync(responsableId, cancellationToken);

            if (responsable == null || !responsable.Activo)
            {
                errores.Add(new ErrorProyectoDto(nameof(Proyecto.ResponsableId), "El responsable seleccionado no existe o está inactivo."));
            }
        }
    }
}
