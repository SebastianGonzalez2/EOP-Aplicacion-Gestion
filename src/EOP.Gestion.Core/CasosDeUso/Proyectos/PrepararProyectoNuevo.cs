using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.Interfaces.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;

namespace EOP.Gestion.Core.CasosDeUso.Proyectos
{
    // Las reglas que tiene que cumplir todo proyecto nuevo, venga de donde venga: el alta manual
    // (RF-48) o la aprobación de un presupuesto (RF-52). Valida los datos y completa lo que pone
    // el sistema, pero NO guarda.
    //
    // Guardar queda a cargo del que llama porque no siempre se guarda igual: en el alta manual
    // se guarda solo el proyecto, y al aprobar un presupuesto el proyecto y el cambio del
    // presupuesto se tienen que guardar juntos (o ninguno de los dos).
    //
    // A propósito no recibe el repositorio de proyectos: así es imposible que preparar un
    // proyecto lo guarde o gaste un número de la secuencia de códigos.
    public class PrepararProyectoNuevo
    {
        public const int LargoMaximoNombre = 200;

        // Aunque la interfaz es de presupuestos, las dos preguntas que responde (si el cliente
        // está activo y si el tipo de proyecto existe) son las mismas que necesita un proyecto.
        private readonly IConsultaReferenciasPresupuesto _consultaReferencias;

        private readonly IRepositorioUsuarios _repositorioUsuarios;

        // El reloj viene de afuera para poder fijar la fecha en las pruebas.
        private readonly TimeProvider _relojDelSistema;

        public PrepararProyectoNuevo(
            IConsultaReferenciasPresupuesto consultaReferencias,
            IRepositorioUsuarios repositorioUsuarios,
            TimeProvider relojDelSistema)
        {
            _consultaReferencias = consultaReferencias;
            _repositorioUsuarios = repositorioUsuarios;
            _relojDelSistema = relojDelSistema;
        }

        // Devuelve la lista de errores para el usuario. Vacía quiere decir que el proyecto
        // recibido quedó listo para guardar. Todavía no tiene Id ni código: esos aparecen
        // recién al guardarlo. Si hay errores, el proyecto queda como estaba.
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
        // En el que nace de un presupuesto aprobado también son obligatorias (RF-52).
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
