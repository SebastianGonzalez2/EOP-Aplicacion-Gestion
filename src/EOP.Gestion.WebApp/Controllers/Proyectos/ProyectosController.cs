using EOP.Gestion.Core.DTOs.Clientes;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Clientes;
using EOP.Gestion.Infrastructure.Consultas.Presupuestos;
using EOP.Gestion.Infrastructure.Consultas.Usuarios;
using EOP.Gestion.WebApp.ViewModels.Proyectos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.Controllers
{
    // Para entrar a la sección Proyectos hay que tener sesión. Los roles se piden en cada acción,
    // porque más adelante el Operador también va a usar esta sección para consultar (US-025).
    [Authorize]
    public class ProyectosController : Controller
    {
        private readonly ConsultarClientes _consultarClientes;
        private readonly ConsultarTiposProyectoParaSeleccion _consultarTiposProyecto;
        private readonly ConsultarUsuarios _consultarUsuarios;

        public ProyectosController(
            ConsultarClientes consultarClientes,
            ConsultarTiposProyectoParaSeleccion consultarTiposProyecto,
            ConsultarUsuarios consultarUsuarios)
        {
            _consultarClientes = consultarClientes;
            _consultarTiposProyecto = consultarTiposProyecto;
            _consultarUsuarios = consultarUsuarios;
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
        // Valida en el servidor los datos del formulario. Por ahora NO guarda el proyecto:
        // el guardado todavía no está implementado y por eso lo avisamos en la pantalla.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Supervisor,Administrador")]
        public async Task<IActionResult> Crear(CrearProyectoViewModel modelo)
        {
            // Las opciones no viajan en el POST, así que las cargamos de nuevo.
            await CargarOpciones(modelo, HttpContext.RequestAborted);

            ValidarOpcionesElegidas(modelo);
            ValidarFechas(modelo);

            if (!ModelState.IsValid)
            {
                return View(modelo);
            }

            TempData["MensajeAdvertencia"] =
                "Los datos están completos, pero el guardado de proyectos todavía no está disponible. El proyecto no se creó.";

            return View(modelo);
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

        // El navegador solo deja elegir lo que está en las listas, pero cualquiera puede mandar
        // otro Id a mano. Por eso comprobamos en el servidor que lo elegido sea una opción válida
        // (por ejemplo, que no sea un cliente inactivo o un usuario dado de baja).
        private void ValidarOpcionesElegidas(CrearProyectoViewModel modelo)
        {
            if (modelo.ClienteId.HasValue && !EstaEntreLasOpciones(modelo.Clientes, modelo.ClienteId.Value))
            {
                ModelState.AddModelError(nameof(modelo.ClienteId), "El cliente seleccionado no existe o está inactivo.");
            }

            if (modelo.TipoProyectoId.HasValue && !EstaEntreLasOpciones(modelo.TiposProyecto, modelo.TipoProyectoId.Value))
            {
                ModelState.AddModelError(nameof(modelo.TipoProyectoId), "El tipo de proyecto seleccionado no existe.");
            }

            if (modelo.ResponsableId.HasValue && !EstaEntreLasOpciones(modelo.Responsables, modelo.ResponsableId.Value))
            {
                ModelState.AddModelError(nameof(modelo.ResponsableId), "El responsable seleccionado no existe o está inactivo.");
            }
        }

        // Solo podemos comparar las fechas si se completaron las dos. Si falta alguna,
        // el ViewModel ya muestra el mensaje de campo obligatorio.
        private void ValidarFechas(CrearProyectoViewModel modelo)
        {
            if (modelo.FechaInicio.HasValue && modelo.FechaEstimadaFinalizacion.HasValue)
            {
                bool terminaAntesDeEmpezar = ValidadorFechasProyecto.FinalizacionEsAnteriorAlInicio(
                    modelo.FechaInicio.Value,
                    modelo.FechaEstimadaFinalizacion.Value);

                if (terminaAntesDeEmpezar)
                {
                    ModelState.AddModelError(
                        nameof(modelo.FechaEstimadaFinalizacion),
                        ValidadorFechasProyecto.MensajeFinalizacionAnteriorAlInicio);
                }
            }
        }

        private static bool EstaEntreLasOpciones(List<SelectListItem> opciones, int idElegido)
        {
            string valorBuscado = idElegido.ToString();

            foreach (SelectListItem opcion in opciones)
            {
                if (opcion.Value == valorBuscado)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
