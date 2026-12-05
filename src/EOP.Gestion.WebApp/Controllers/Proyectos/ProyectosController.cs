using EOP.Gestion.Core.CasosDeUso.Proyectos;
using EOP.Gestion.Core.DTOs.Clientes;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Clientes;
using EOP.Gestion.Infrastructure.Consultas.Presupuestos;
using EOP.Gestion.Infrastructure.Consultas.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Usuarios;
using EOP.Gestion.WebApp.ViewModels.Proyectos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.Controllers
{
    // Para entrar a la sección Proyectos hay que tener sesión. Los roles se piden en cada acción,
    // porque el alta es solo para Supervisor y Administrador, pero el Operador también usa esta
    // sección para consultar (US-025).
    [Authorize]
    public class ProyectosController : Controller
    {
        private readonly ConsultarProyectos _consultarProyectos;
        private readonly ConsultarClientes _consultarClientes;
        private readonly ConsultarTiposProyectoParaSeleccion _consultarTiposProyecto;
        private readonly ConsultarUsuarios _consultarUsuarios;
        private readonly CrearProyecto _crearProyecto;
        private readonly ConsultarProyectoDetalle _consultarProyectoDetalle;
        private readonly ILogger<ProyectosController> _logger;

        public ProyectosController(
            ConsultarProyectos consultarProyectos,
            ConsultarClientes consultarClientes,
            ConsultarTiposProyectoParaSeleccion consultarTiposProyecto,
            ConsultarUsuarios consultarUsuarios,
            CrearProyecto crearProyecto,
            ConsultarProyectoDetalle consultarProyectoDetalle,
            ILogger<ProyectosController> logger)
        {
            _consultarProyectos = consultarProyectos;
            _consultarClientes = consultarClientes;
            _consultarTiposProyecto = consultarTiposProyecto;
            _consultarUsuarios = consultarUsuarios;
            _crearProyecto = crearProyecto;
            _consultarProyectoDetalle = consultarProyectoDetalle;
            _logger = logger;
        }

        // GET: /Proyectos
        // Listado general de proyectos (US-025). RF-73: lo pueden consultar los tres roles.
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public async Task<IActionResult> Index()
        {
            List<ProyectoListadoDto> proyectos = await _consultarProyectos.EjecutarAsync(HttpContext.RequestAborted);

            return View(proyectos);
        }

        // GET: /Proyectos/Crear
        // Muestra el formulario de alta manual vacío.
        // RF-48 y RF-73: el Operador no puede crear proyectos manualmente.
        [HttpGet]
        [Authorize(Roles = "Supervisor,Administrador")]
        public async Task<IActionResult> Crear()
        {
            CrearProyectoViewModel modelo = new CrearProyectoViewModel();

            await CargarOpciones(modelo, HttpContext.RequestAborted);

            return View(modelo);
        }

        // POST: /Proyectos/Crear
        // Crea el proyecto (US-026) y, si sale bien, lleva a su ficha.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Supervisor,Administrador")]
        public async Task<IActionResult> Crear(CrearProyectoViewModel modelo)
        {
            // Las opciones no viajan en el POST, así que las cargamos de nuevo.
            await CargarOpciones(modelo, HttpContext.RequestAborted);

            // Primero las validaciones del ViewModel: si faltan datos, no hay nada para crear.
            if (!ModelState.IsValid)
            {
                return View(modelo);
            }

            // El código, el estado, la fecha de creación y los participantes los pone el sistema.
            Proyecto proyecto = new Proyecto
            {
                Nombre = modelo.Nombre,
                ClienteId = modelo.ClienteId!.Value,
                TipoProyectoId = modelo.TipoProyectoId!.Value,
                ResponsableId = modelo.ResponsableId!.Value,
                FechaInicio = modelo.FechaInicio!.Value,
                FechaEstimadaFinalizacion = modelo.FechaEstimadaFinalizacion!.Value
            };

            List<ErrorProyectoDto> errores;

            try
            {
                errores = await _crearProyecto.EjecutarAsync(proyecto, HttpContext.RequestAborted);
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                // RNF-12: registramos solo el tipo de error, porque el mensaje de la base
                // puede traer datos cargados por el usuario.
                _logger.LogError(
                    "No se pudo crear un proyecto. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                // Volvemos al formulario con lo cargado, para que se pueda reintentar.
                TempData["MensajeError"] =
                    "No se pudo crear el proyecto por un error inesperado. Tus datos se conservaron para que puedas reintentar.";

                return View(modelo);
            }

            if (errores.Count > 0)
            {
                // Cada error ya dice a qué campo corresponde, así aparece al lado de ese campo.
                foreach (ErrorProyectoDto error in errores)
                {
                    ModelState.AddModelError(error.Campo, error.Mensaje);
                }

                return View(modelo);
            }

            TempData["MensajeExito"] = "El proyecto se creó correctamente. Código: " + proyecto.Codigo;

            // Redirigimos en lugar de devolver la vista: si el usuario recarga la ficha,
            // no se vuelve a enviar el formulario ni se crea otro proyecto.
            return RedirectToAction(nameof(Detalle), new { id = proyecto.Id });
        }

        // GET: /Proyectos/Detalle/5
        // Ficha básica de un proyecto. RF-54 y RF-73: la pueden consultar los tres roles.
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public async Task<IActionResult> Detalle(int id)
        {
            ProyectoDetalleDto? proyecto = await _consultarProyectoDetalle.EjecutarAsync(id, HttpContext.RequestAborted);

            if (proyecto == null)
            {
                return NotFound();
            }

            return View(proyecto);
        }

        // GET: /Proyectos/BuscarClientes?busqueda=texto
        // RF-49: devuelve el pedazo de pantalla con los clientes activos que coinciden con el texto.
        // Lo pide buscador-clientes.js desde el formulario de alta. Buscar nunca crea un cliente.
        [HttpGet]
        [Authorize(Roles = "Supervisor,Administrador")]
        public async Task<IActionResult> BuscarClientes(string? busqueda, CancellationToken cancellationToken)
        {
            // Es la misma búsqueda por nombre o RUT del listado de clientes, pero solo entre los activos.
            List<ClienteListadoDto> clientes = await _consultarClientes.EjecutarAsync(busqueda, true, cancellationToken);

            return PartialView("_ResultadosBusquedaClientes", clientes);
        }

        // POST: /Proyectos/ActualizarClientes
        // RF-49: si el usuario creó un cliente en otra pestaña, con esto aparece en el
        // desplegable sin perder lo que ya había escrito en el formulario.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Supervisor,Administrador")]
        public async Task<IActionResult> ActualizarClientes(CrearProyectoViewModel modelo)
        {
            // El usuario todavía está completando el formulario, así que no mostramos errores.
            ModelState.Clear();

            await CargarOpciones(modelo, HttpContext.RequestAborted);

            return View(nameof(Crear), modelo);
        }

        // Arma las opciones de los tres desplegables del formulario.
        private async Task CargarOpciones(CrearProyectoViewModel modelo, CancellationToken cancellationToken)
        {
            // Solo clientes activos: uno inactivo no se puede usar en un proyecto nuevo (US-026).
            var clientes = await _consultarClientes.EjecutarAsync(null, true, cancellationToken);

            foreach (var cliente in clientes)
            {
                modelo.Clientes.Add(new SelectListItem(cliente.Nombre, cliente.Id.ToString()));
            }

            // Los tipos de proyecto son un conjunto fijo; acá solo se eligen.
            var tiposProyecto = await _consultarTiposProyecto.EjecutarAsync(cancellationToken);

            foreach (var tipo in tiposProyecto)
            {
                modelo.TiposProyecto.Add(new SelectListItem(tipo.Nombre, tipo.Id.ToString()));
            }

            // El Responsable puede tener cualquier rol, pero tiene que estar activo (RF-48).
            var usuarios = await _consultarUsuarios.EjecutarAsync(cancellationToken);

            foreach (var usuario in usuarios)
            {
                if (usuario.Activo)
                {
                    modelo.Responsables.Add(new SelectListItem(usuario.NombreCompleto, usuario.Id.ToString()));
                }
            }
        }
    }
}
