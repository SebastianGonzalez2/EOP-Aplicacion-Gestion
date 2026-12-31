using EOP.Gestion.Core.CasosDeUso.Documentos;
using EOP.Gestion.Core.CasosDeUso.Proyectos;
using EOP.Gestion.Core.DTOs.Clientes;
using EOP.Gestion.Core.DTOs.Documentos;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Clientes;
using EOP.Gestion.Infrastructure.Consultas.Documentos;
using EOP.Gestion.Infrastructure.Consultas.Facturacion;
using EOP.Gestion.Infrastructure.Consultas.Presupuestos;
using EOP.Gestion.Infrastructure.Consultas.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Usuarios;
using EOP.Gestion.WebApp.Filtros;
using EOP.Gestion.WebApp.ViewModels.Proyectos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Identity.Web;
using Microsoft.Net.Http.Headers;

namespace EOP.Gestion.WebApp.Controllers
{
    // Para entrar a la sección Proyectos hay que tener sesión. Los roles se piden en cada acción,
    // porque el alta es solo para Supervisor y Administrador, pero el Operador también usa esta
    // sección para consultar (US-025).
    [Authorize]
    public class ProyectosController : Controller
    {
        private const string MensajeErrorAlGuardar = "No se pudo guardar el documento. Intentá de nuevo más tarde.";

        private const string MensajeErrorAlDescargar = "No se pudo descargar el documento. Intentá de nuevo más tarde.";

        private const string MensajeErrorAlVer = "No se pudo abrir la vista previa del documento. Intentá de nuevo más tarde.";

        private const string MensajeFormatoSinVistaPrevia =
            "Este formato no tiene vista previa. Solo se pueden ver PDF, JPG, JPEG y PNG; los demás se descargan.";

        private readonly ConsultarProyectos _consultarProyectos;
        private readonly ConsultarClientes _consultarClientes;
        private readonly ConsultarTiposProyectoParaSeleccion _consultarTiposProyecto;
        private readonly ConsultarUsuarios _consultarUsuarios;
        private readonly CrearProyecto _crearProyecto;
        private readonly ConsultarProyectoDetalle _consultarProyectoDetalle;
        private readonly CambiarEstadoProyecto _cambiarEstadoProyecto;
        private readonly PrepararProyectoDerivado _prepararProyectoDerivado;
        private readonly AprobarPresupuestoCreandoProyecto _aprobarPresupuestoCreandoProyecto;
        private readonly ConsultarPresupuestoDetalle _consultarPresupuestoDetalle;
        private readonly ConsultarTiposDocumentoParaSeleccion _consultarTiposDocumento;
        private readonly AutorizarCargaDocumento _autorizarCargaDocumento;
        private readonly GuardarDocumentoProyecto _guardarDocumentoProyecto;
        private readonly ConsultarDocumentosProyecto _consultarDocumentosProyecto;
        private readonly ConsultarFacturasProyecto _consultarFacturasProyecto;
        private readonly DescargarDocumentoProyecto _descargarDocumentoProyecto;
        private readonly ILogger<ProyectosController> _logger;

        private readonly ModificarProyecto _modificarProyecto;

        public ProyectosController(
            ConsultarProyectos consultarProyectos,
            ConsultarClientes consultarClientes,
            ConsultarTiposProyectoParaSeleccion consultarTiposProyecto,
            ConsultarUsuarios consultarUsuarios,
            CrearProyecto crearProyecto,
            ConsultarProyectoDetalle consultarProyectoDetalle,
            CambiarEstadoProyecto cambiarEstadoProyecto,
            PrepararProyectoDerivado prepararProyectoDerivado,
            AprobarPresupuestoCreandoProyecto aprobarPresupuestoCreandoProyecto,
            ConsultarPresupuestoDetalle consultarPresupuestoDetalle,
            ConsultarTiposDocumentoParaSeleccion consultarTiposDocumento,
            AutorizarCargaDocumento autorizarCargaDocumento,
            GuardarDocumentoProyecto guardarDocumentoProyecto,
            ConsultarDocumentosProyecto consultarDocumentosProyecto,
            ConsultarFacturasProyecto consultarFacturasProyecto,
            DescargarDocumentoProyecto descargarDocumentoProyecto,
            ModificarProyecto modificarProyecto,
            ILogger<ProyectosController> logger)
        {
            _consultarProyectos = consultarProyectos;
            _consultarClientes = consultarClientes;
            _consultarTiposProyecto = consultarTiposProyecto;
            _consultarUsuarios = consultarUsuarios;
            _crearProyecto = crearProyecto;
            _consultarProyectoDetalle = consultarProyectoDetalle;
            _cambiarEstadoProyecto = cambiarEstadoProyecto;
            _prepararProyectoDerivado = prepararProyectoDerivado;
            _aprobarPresupuestoCreandoProyecto = aprobarPresupuestoCreandoProyecto;
            _consultarPresupuestoDetalle = consultarPresupuestoDetalle;
            _consultarTiposDocumento = consultarTiposDocumento;
            _autorizarCargaDocumento = autorizarCargaDocumento;
            _guardarDocumentoProyecto = guardarDocumentoProyecto;
            _consultarDocumentosProyecto = consultarDocumentosProyecto;
            _consultarFacturasProyecto = consultarFacturasProyecto;
            _descargarDocumentoProyecto = descargarDocumentoProyecto;
            _modificarProyecto = modificarProyecto;
            _logger = logger;
        }

        // GET: /Proyectos
        // Listado general de proyectos (US-025). RF-73: lo pueden consultar los tres roles.
        // La búsqueda y los filtros (RF-47) llegan en la URL; consultar no modifica ningún dato.
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public async Task<IActionResult> Index([FromQuery] FiltrosProyectosViewModel filtros)
        {
            ListadoProyectosViewModel modelo = new ListadoProyectosViewModel
            {
                Filtros = filtros
            };

            await CargarOpcionesDeFiltros(modelo, HttpContext.RequestAborted);

            // RNF-10: alguien puede escribir la URL a mano, así que comprobamos en el servidor
            // que cada filtro elegido sea una de las opciones de su lista.
            ComprobarFiltroElegido(nameof(filtros.ClienteId), filtros.ClienteId, modelo.Clientes);
            ComprobarFiltroElegido(nameof(filtros.TipoProyectoId), filtros.TipoProyectoId, modelo.TiposProyecto);
            ComprobarFiltroElegido(nameof(filtros.ResponsableId), filtros.ResponsableId, modelo.Responsables);

            // Con un criterio inválido no consultamos: si lo ignoráramos, se verían proyectos
            // que no responden a lo que se pidió. La vista explica qué pasó.
            if (ModelState.IsValid)
            {
                modelo.Proyectos = await _consultarProyectos.EjecutarAsync(
                    filtros.Nombre,
                    filtros.ClienteId,
                    filtros.Estado,
                    filtros.TipoProyectoId,
                    filtros.ResponsableId,
                    HttpContext.RequestAborted);
            }

            return View(modelo);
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

        // GET: /Proyectos/CrearDesdePresupuesto/5
        // Formulario del proyecto que nace al aprobar el presupuesto 5 (US-027). Solo muestra datos:
        // entrar o salir de acá no cambia nada en la base.
        // RF-52 y RF-73: el Operador no puede completar esta creación.
        [HttpGet]
        [Authorize(Roles = "Supervisor,Administrador")]
        public async Task<IActionResult> CrearDesdePresupuesto(int id)
        {
            ResultadoCreacionDerivada resultado = await _prepararProyectoDerivado.IniciarAsync(id, HttpContext.RequestAborted);

            if (resultado.Situacion != SituacionCreacionDerivada.Disponible)
            {
                return ResponderCreacionNoDisponible(id, resultado.Situacion);
            }

            CrearProyectoDerivadoViewModel modelo = new CrearProyectoDerivadoViewModel();

            await CargarDatosDerivados(modelo, id, HttpContext.RequestAborted);

            return View(modelo);
        }

        // POST: /Proyectos/CrearDesdePresupuesto/5
        // Crea el proyecto y aprueba el presupuesto, las dos cosas juntas (S4-T27). Si sale bien,
        // lleva a la ficha del proyecto nuevo.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Supervisor,Administrador")]
        public async Task<IActionResult> CrearDesdePresupuesto([FromRoute] int id, CrearProyectoDerivadoViewModel modelo)
        {
            // Primero vemos si todavía se puede: si no, no importa qué haya completado.
            ResultadoCreacionDerivada resultado = await _prepararProyectoDerivado.IniciarAsync(id, HttpContext.RequestAborted);

            if (resultado.Situacion != SituacionCreacionDerivada.Disponible)
            {
                return ResponderCreacionNoDisponible(id, resultado.Situacion);
            }

            // Los datos que se muestran no viajan en el POST. Los cargamos antes de guardar para
            // poder volver al formulario aunque el guardado falle.
            await CargarDatosDerivados(modelo, id, HttpContext.RequestAborted);

            if (!ModelState.IsValid)
            {
                return View(modelo);
            }

            try
            {
                // Del formulario solo salen el responsable y las fechas. El nombre, el cliente y
                // el tipo los vuelve a leer el servidor del presupuesto.
                resultado = await _aprobarPresupuestoCreandoProyecto.EjecutarAsync(
                    id,
                    User.GetObjectId(),
                    modelo.ResponsableId!.Value,
                    modelo.FechaInicio!.Value,
                    modelo.FechaEstimadaFinalizacion!.Value,
                    HttpContext.RequestAborted);
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                // RNF-12: igual que en el alta manual, registramos solo el tipo de error.
                _logger.LogError(
                    "No se pudo crear el proyecto del presupuesto {PresupuestoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    id,
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                // RF-52: se informa y se puede reintentar. Si la primera vez llegó a guardarse,
                // el reintento encuentra el presupuesto con su proyecto y no crea otro.
                TempData["MensajeError"] =
                    "No se pudo completar la operación por un error inesperado. Tus datos se conservaron para que puedas reintentar.";

                return View(modelo);
            }

            if (resultado.Situacion == SituacionCreacionDerivada.ProyectoCreado)
            {
                TempData["MensajeExito"] =
                    "El proyecto se creó y el presupuesto quedó Aprobado. Código del proyecto: " + resultado.Proyecto!.Codigo;

                // Redirigimos para que recargar la ficha no vuelva a enviar el formulario.
                return RedirectToAction(nameof(Detalle), new { id = resultado.Proyecto.Id });
            }

            // Desde la primera comprobación pudo cambiar el presupuesto, el cliente o el usuario.
            if (resultado.Situacion != SituacionCreacionDerivada.Disponible)
            {
                return ResponderCreacionNoDisponible(id, resultado.Situacion);
            }

            foreach (ErrorProyectoDto error in resultado.Errores)
            {
                // El nombre, el cliente y el tipo no tienen un campo en esta pantalla, así que
                // esos errores van arriba de todo para que no queden escondidos.
                string campo = string.Empty;

                if (error.Campo == nameof(Proyecto.ResponsableId)
                    || error.Campo == nameof(Proyecto.FechaInicio)
                    || error.Campo == nameof(Proyecto.FechaEstimadaFinalizacion))
                {
                    campo = error.Campo;
                }

                ModelState.AddModelError(campo, error.Mensaje);
            }

            return View(modelo);
        }

        // Un presupuesto que no existe es un 404 y un usuario sin permiso, un acceso denegado.
        // En los demás casos volvemos al presupuesto y explicamos por qué no se puede.
        private IActionResult ResponderCreacionNoDisponible(
    int presupuestoId,
    SituacionCreacionDerivada situacion)
        {
            if (situacion == SituacionCreacionDerivada.PresupuestoNoEncontrado)
            {
                return NotFound();
            }

            if (situacion == SituacionCreacionDerivada.AccesoNoPermitido)
            {
                return Forbid();
            }

            if (situacion == SituacionCreacionDerivada.PresupuestoConProyecto)
            {
                TempData["MensajeAdvertencia"] =
                    "Este presupuesto ya tiene un proyecto asociado, así que no se crea otro.";
            }
            else if (situacion == SituacionCreacionDerivada.ClienteInactivo)
            {
                TempData["MensajeError"] =
                    "El cliente del presupuesto está inactivo. Hay que reactivarlo para crear el proyecto y registrar la aprobación.";
            }
            else if (situacion == SituacionCreacionDerivada.PresupuestoVencido)
            {
                // S4-T24 (RF-35 y RF-36):
                // No permitimos aprobar ni crear el proyecto
                // cuando terminó la vigencia del presupuesto.
                TempData["MensajeAdvertencia"] =
                    "El presupuesto está vencido. No se creó el proyecto ni se registró la aprobación.";
            }
            else if (situacion == SituacionCreacionDerivada.NoCompletada)
            {
                TempData["MensajeError"] =
                    "No se creó el proyecto ni se aprobó el presupuesto porque el presupuesto cambió mientras tanto. Revisalo y volvé a intentarlo.";
            }
            else
            {
                TempData["MensajeAdvertencia"] =
                    "Solo se puede crear el proyecto de un presupuesto que está Enviado / pendiente de respuesta del cliente.";
            }

            return RedirectToAction(
                "Index",
                "ConceptosPresupuesto",
                new { id = presupuestoId });
        }

        // Lo que se muestra en el formulario derivado: los datos del presupuesto y los responsables.
        private async Task CargarDatosDerivados(
            CrearProyectoDerivadoViewModel modelo, int presupuestoId, CancellationToken cancellationToken)
        {
            modelo.Presupuesto = await _consultarPresupuestoDetalle.EjecutarAsync(presupuestoId, cancellationToken);
            modelo.Responsables = await ObtenerResponsablesActivos(cancellationToken);
        }

        // GET: /Proyectos/Detalle/5?seccion=Participantes
        // Ficha de un proyecto. RF-54 y RF-73: la pueden consultar los tres roles.
        // Sin sección, o con una que no existe, se muestra el resumen.
        // En la sección Documentos, la búsqueda y los filtros (US-034, RF-60) llegan en la URL. RF-73:
        // los tres roles consultan los documentos; consultar no modifica ningún dato.
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public async Task<IActionResult> Detalle(
            int id,
            [FromQuery] FiltrosDocumentosViewModel filtrosDocumentos,
            SeccionFichaProyecto seccion = SeccionFichaProyecto.Resumen)
        {
            //HttpContext.RequestAborted hace que si el usuario cierra la pestaña, se cancele la consulta y no se siga cargando la ficha.
            ProyectoDetalleDto? proyecto = await _consultarProyectoDetalle.EjecutarAsync(id, HttpContext.RequestAborted);

            if (proyecto == null)
            {
                return NotFound();
            }

            return await MostrarFicha(proyecto, seccion, new CargarDocumentoViewModel(), filtrosDocumentos);
        }

        // POST: /Proyectos/CargarDocumento/5
        // Recibe el archivo y el tipo elegidos en la pestaña Documentos y los guarda (US-033, RF-59).
        // El atributo deja pasar a los tres roles porque el Operador también puede, pero solo en sus
        // proyectos: eso lo controla el caso de uso.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        [AvisarSiLaCargaEsDemasiadoGrande]
        // El servidor corta por defecto en unos 28 MB; solo acá lo subimos para admitir 100 MB.
        [RequestSizeLimit(AvisarSiLaCargaEsDemasiadoGrandeAttribute.TamanioMaximoDelEnvio)]
        [RequestFormLimits(MultipartBodyLengthLimit = AvisarSiLaCargaEsDemasiadoGrandeAttribute.TamanioMaximoDelEnvio)]
        public async Task<IActionResult> CargarDocumento([FromRoute] int id, CargarDocumentoViewModel formulario)
        {
            ProyectoDetalleDto? proyecto = await _consultarProyectoDetalle.EjecutarAsync(id, HttpContext.RequestAborted);

            if (proyecto == null)
            {
                return NotFound();
            }

            ResultadoGuardarDocumento resultado;

            try
            {
                // Si no eligió ningún archivo queda en null, y el caso de uso avisa que falta.
                using Stream? contenido = formulario.Archivo?.OpenReadStream();

                resultado = await _guardarDocumentoProyecto.EjecutarAsync(
                    id,
                    User.GetObjectId(),
                    formulario.TipoDocumentoId,
                    formulario.Archivo?.FileName,
                    contenido,
                    HttpContext.RequestAborted);
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                // RNF-12: igual que en el alta, registramos solo el tipo de error.
                _logger.LogError(
                    "No se pudo guardar un documento del proyecto {ProyectoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    id,
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                return VolverADocumentosConError(id, MensajeErrorAlGuardar);
            }

            switch (resultado.Estado)
            {
                case EstadoGuardarDocumento.SinAutorizacion:
                    return Forbid();

                case EstadoGuardarDocumento.DatosInvalidos:
                    if (resultado.ErrorTipoDocumento != null)
                    {
                        ModelState.AddModelError(nameof(formulario.TipoDocumentoId), resultado.ErrorTipoDocumento);
                    }

                    if (resultado.ErrorArchivo != null)
                    {
                        ModelState.AddModelError(nameof(formulario.Archivo), resultado.ErrorArchivo);
                    }

                    // Al corregir el formulario se muestra el listado completo, sin filtros.
                    return await MostrarFicha(
                        proyecto, SeccionFichaProyecto.Documentos, formulario, new FiltrosDocumentosViewModel());

                case EstadoGuardarDocumento.Guardado:
                    TempData["MensajeExito"] = "El documento se cargó correctamente.";

                    // Redirigimos para que recargar la página no vuelva a enviar el archivo.
                    return RedirectToAction(nameof(Detalle), new { id, seccion = SeccionFichaProyecto.Documentos });

                default:
                    // Falló el almacenamiento o la base (RNF-13). La referencia queda en el log para
                    // poder encontrar el archivo si llegó a guardarse sin su documento.
                    _logger.LogError(
                        "No se pudo guardar un documento del proyecto {ProyectoId}. Estado: {Estado}. Tipo de error: {TipoError}. Referencia sin asociar: {Referencia}. Id de solicitud: {IdSolicitud}",
                        id,
                        resultado.Estado,
                        resultado.TipoDeFalla,
                        resultado.ReferenciaSinAsociar,
                        HttpContext.TraceIdentifier);

                    return VolverADocumentosConError(id, MensajeErrorAlGuardar);
            }
        }

        // GET: /Proyectos/DescargarDocumento/5?documentoId=12
        // Descarga el documento 12 del proyecto 5 (US-034, RF-60). RF-73: pueden los tres roles.
        // El archivo es privado (RNF-5): no damos ninguna dirección de Azure, lo lee la aplicación y se
        // lo va pasando al navegador. NoStore le pide que no se quede con una copia en la caché.
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public Task<IActionResult> DescargarDocumento([FromRoute] int id, [FromQuery] int documentoId)
        {
            return EntregarDocumentoAsync(id, documentoId, paraVistaPrevia: false);
        }

        // GET: /Proyectos/VerDocumento/5?documentoId=12
        // Vista previa del documento 12 del proyecto 5 (US-034, RF-60): el PDF o la imagen se muestran en el
        // navegador sin descargarlos antes. Pasa por el mismo camino que la descarga, así que tiene los mismos
        // permisos (RF-73), no da ninguna dirección de Azure (RNF-5) y no deja copia en la caché.
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public Task<IActionResult> VerDocumento([FromRoute] int id, [FromQuery] int documentoId)
        {
            return EntregarDocumentoAsync(id, documentoId, paraVistaPrevia: true);
        }

        // Lo que tienen en común la descarga y la vista previa: pedir el archivo al caso de uso y contestar
        // según lo que haya pasado. Lo único que cambia es cómo se le entrega el archivo al navegador.
        private async Task<IActionResult> EntregarDocumentoAsync(int id, int documentoId, bool paraVistaPrevia)
        {
            ResultadoDescargarDocumento resultado;
            string mensajeDeError = MensajeErrorAlDescargar;

            if (paraVistaPrevia)
            {
                mensajeDeError = MensajeErrorAlVer;
            }

            try
            {
                if (paraVistaPrevia)
                {
                    resultado = await _descargarDocumentoProyecto.EjecutarVistaPreviaAsync(
                        id, documentoId, User.GetObjectId(), HttpContext.RequestAborted);
                }
                else
                {
                    resultado = await _descargarDocumentoProyecto.EjecutarAsync(
                        id, documentoId, User.GetObjectId(), HttpContext.RequestAborted);
                }
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                // RNF-12: igual que en la carga, registramos solo el tipo de error.
                _logger.LogError(
                    "No se pudo entregar el documento {DocumentoId} del proyecto {ProyectoId}. Vista previa: {VistaPrevia}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    documentoId,
                    id,
                    paraVistaPrevia,
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                return VolverADocumentosConError(id, mensajeDeError);
            }

            switch (resultado.Estado)
            {
                case EstadoDescargarDocumento.SinAutorizacion:
                    return Forbid();

                case EstadoDescargarDocumento.DocumentoNoEncontrado:
                    return NotFound();

                case EstadoDescargarDocumento.FormatoSinVistaPrevia:
                    // Alguien pidió ver un formato que solo se descarga (por ejemplo, escribiendo la dirección
                    // a mano). No es una falla: lo devolvemos a la pestaña y le avisamos.
                    TempData["MensajeAdvertencia"] = MensajeFormatoSinVistaPrevia;

                    return RedirectToAction(nameof(Detalle), new { id, seccion = SeccionFichaProyecto.Documentos });

                case EstadoDescargarDocumento.Disponible:
                    // Que el navegador respete el tipo que le decimos y no intente adivinarlo.
                    Response.Headers["X-Content-Type-Options"] = "nosniff";

                    if (paraVistaPrevia)
                    {
                        // «inline» le pide al navegador que lo muestre en la pestaña en lugar de guardarlo. El
                        // tipo viene de la extensión del documento, no del archivo guardado. El nombre va
                        // en el encabezado para que la pestaña lo muestre y, si el usuario lo guarda desde
                        // el visor, se llame igual que el original.
                        ContentDispositionHeaderValue disposicion = new ContentDispositionHeaderValue("inline");
                        disposicion.SetHttpFileName(resultado.NombreArchivo);
                        Response.Headers.ContentDisposition = disposicion.ToString();

                        return File(resultado.Archivo!.Contenido, resultado.TipoContenidoVistaPrevia!);
                    }

                    // Al pasarle el nombre, el archivo se descarga en lugar de abrirse en la pestaña.
                    // MVC lo va mandando de a partes y lo cierra al terminar.
                    return File(resultado.Archivo!.Contenido, resultado.Archivo.TipoContenido, resultado.NombreArchivo);

                default:
                    // El archivo no está o falló el almacenamiento (RNF-13): la ficha sigue funcionando.
                    _logger.LogError(
                        "No se pudo entregar el documento {DocumentoId} del proyecto {ProyectoId}. Vista previa: {VistaPrevia}. Estado: {Estado}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                        documentoId,
                        id,
                        paraVistaPrevia,
                        resultado.Estado,
                        resultado.TipoDeFalla,
                        HttpContext.TraceIdentifier);

                    return VolverADocumentosConError(id, mensajeDeError);
            }
        }

        // El mensaje no da detalles técnicos: esos quedan en los logs.
        private IActionResult VolverADocumentosConError(int proyectoId, string mensaje)
        {
            TempData["MensajeError"] = mensaje;

            return RedirectToAction(nameof(Detalle), new { id = proyectoId, seccion = SeccionFichaProyecto.Documentos });
        }

        // Arma la ficha. La usan el GET y la carga de documentos cuando hay que mostrar errores.
        private async Task<IActionResult> MostrarFicha(
            ProyectoDetalleDto proyecto,
            SeccionFichaProyecto seccion,
            CargarDocumentoViewModel formularioDocumento,
            FiltrosDocumentosViewModel filtrosDocumentos)
        {
            // El botón «Cambiar estado» solo se muestra a quien puede usarlo (US-030).
            ViewData["PuedeCambiarEstado"] = await _cambiarEstadoProyecto.PuedeCambiarEstadoAsync(
                proyecto.Id, User.GetObjectId(), HttpContext.RequestAborted);

            ViewData["PuedeModificarProyecto"] =
    await _modificarProyecto.PuedeModificarAsync(
        proyecto.Id,
        User.GetObjectId(),
        HttpContext.RequestAborted);
            //User sale de Microsoft.Identity.Web y devuelve el Id del usuario logueado en Azure AD, que es el mismo que se guarda en la base de datos.
            ViewData["Seccion"] = seccion;

            // Contamos en cada visita, así el resumen refleja lo que hay ahora en el proyecto (RF-55).
            if (seccion == SeccionFichaProyecto.Resumen)
            {
                ViewData["Resumen"] = new ResumenProyectoViewModel
                {
                    Proyecto = proyecto,
                    CantidadDocumentos = await _consultarDocumentosProyecto.ContarAsync(proyecto.Id, HttpContext.RequestAborted),
                    CantidadFacturasDeVenta = await _consultarFacturasProyecto.ContarVentasAsync(proyecto.Id, HttpContext.RequestAborted),
                    CantidadFacturasDeCompra = await _consultarFacturasProyecto.ContarComprasAsync(proyecto.Id, HttpContext.RequestAborted)
                };
            }

            // Las opciones del formulario solo hacen falta en la pestaña Documentos.
            if (seccion == SeccionFichaProyecto.Documentos)
            {
                // Es solo para la pantalla: CargarDocumento vuelve a controlar el permiso.
                ViewData["PuedeCargarDocumentos"] = await _autorizarCargaDocumento.PuedeCargarAsync(
                    proyecto.Id, User.GetObjectId(), HttpContext.RequestAborted);

                formularioDocumento.ProyectoId = proyecto.Id;

                var tiposDocumento = await _consultarTiposDocumento.EjecutarAsync(HttpContext.RequestAborted);

                foreach (var tipo in tiposDocumento)
                {
                    formularioDocumento.TiposDocumento.Add(new SelectListItem(tipo.Nombre, tipo.Id.ToString()));
                }

                ViewData["FormularioDocumento"] = formularioDocumento;
                ViewData["ListadoDocumentos"] = await ArmarListadoDocumentos(proyecto.Id, filtrosDocumentos, tiposDocumento);
            }

            // Cada categoría se consulta solo cuando se abre su pestaña (US-036, RF-82).
            if (seccion == SeccionFichaProyecto.FacturasDeVenta)
            {
                ViewData["ListadoFacturas"] = new ListadoFacturasViewModel
                {
                    ProyectoId = proyecto.Id,
                    SonDeVenta = true,
                    Facturas = await _consultarFacturasProyecto.ObtenerVentasAsync(proyecto.Id, HttpContext.RequestAborted)
                };
            }
            else if (seccion == SeccionFichaProyecto.FacturasDeCompra)
            {
                ViewData["ListadoFacturas"] = new ListadoFacturasViewModel
                {
                    ProyectoId = proyecto.Id,
                    SonDeVenta = false,
                    Facturas = await _consultarFacturasProyecto.ObtenerComprasAsync(proyecto.Id, HttpContext.RequestAborted)
                };
            }

            //Return View lo que hace es devolver la vista Detalle.cshtml con el modelo proyecto, que contiene
            //los datos del proyecto a mostrar en la ficha. Va con nombre porque también se llega desde CargarDocumento.
            return View(nameof(Detalle), proyecto);
        }

        // Arma el listado de la pestaña Documentos: las opciones del filtro de tipo, los criterios
        // elegidos y, si los criterios son válidos, los documentos del proyecto que los cumplen.
        private async Task<ListadoDocumentosViewModel> ArmarListadoDocumentos(
            int proyectoId, FiltrosDocumentosViewModel filtros, List<TipoDocumentoOpcionDto> tiposDocumento)
        {
            ListadoDocumentosViewModel listado = new ListadoDocumentosViewModel
            {
                ProyectoId = proyectoId,
                Filtros = filtros
            };

            // Los tipos son fijos (RF-59 y RF-60): el filtro solo ofrece esos.
            bool tipoElegidoExiste = false;

            foreach (TipoDocumentoOpcionDto tipo in tiposDocumento)
            {
                SelectListItem opcion = new SelectListItem(tipo.Nombre, tipo.Id.ToString());
                opcion.Selected = tipo.Id == filtros.TipoDocumento;
                listado.TiposDocumento.Add(opcion);

                if (opcion.Selected)
                {
                    tipoElegidoExiste = true;
                }
            }

            // RNF-10: alguien puede escribir la URL a mano, así que comprobamos en el servidor cada
            // criterio. Con uno inválido no consultamos: si lo ignoráramos, se verían documentos
            // que no responden a lo que se pidió. La vista explica qué pasó.
            if (HayErrorDeEnlace(nameof(filtros.Nombre))
                || HayErrorDeEnlace(nameof(filtros.TipoDocumento))
                || HayErrorDeEnlace(nameof(filtros.FechaSubida)))
            {
                listado.CriteriosValidos = false;
            }

            if (filtros.TipoDocumento.HasValue && !tipoElegidoExiste)
            {
                listado.CriteriosValidos = false;
            }

            // Un día imposible (año 1 o 9999) rompería el cálculo del intervalo en UTC.
            if (filtros.FechaSubida.HasValue)
            {
                DateTime primerDiaAdmitido = new DateTime(2000, 1, 1);
                DateTime ultimoDiaAdmitido = new DateTime(2100, 12, 31);

                if (filtros.FechaSubida.Value < primerDiaAdmitido || filtros.FechaSubida.Value > ultimoDiaAdmitido)
                {
                    listado.CriteriosValidos = false;
                }
            }

            if (listado.CriteriosValidos)
            {
                listado.Documentos = await _consultarDocumentosProyecto.EjecutarAsync(
                    proyectoId,
                    filtros.Nombre,
                    filtros.TipoDocumento,
                    filtros.FechaSubida,
                    HttpContext.RequestAborted);
            }

            return listado;
        }

        // Dice si el framework no pudo leer ese criterio de la URL (un texto donde va un número, una
        // fecha mal escrita) o si no cumple la validación de su ViewModel (un nombre demasiado largo).
        private bool HayErrorDeEnlace(string campo)
        {
            return ModelState.GetFieldValidationState(campo) == ModelValidationState.Invalid;
        }

        // POST: /Proyectos/CambiarEstado/5
        // Cambia el estado desde la ficha (US-030 / RF-51). El atributo deja pasar a los tres roles
        // porque el Operador también puede, pero solo en sus proyectos: eso lo controla el caso de uso.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public async Task<IActionResult> CambiarEstado(int id, string? nuevoEstado)
        {
            // RNF-10: el desplegable ofrece solo estados válidos, pero el pedido se puede armar a mano.
            EstadoProyecto? estadoElegido = BuscarEstadoPorValor(nuevoEstado);

            if (estadoElegido == null)
            {
                TempData["MensajeError"] = "No se pudo cambiar el estado: elegí uno de los estados disponibles.";

                return RedirectToAction(nameof(Detalle), new { id }); //esto hace que se vuelva a la ficha del proyecto con el id pasado como parámetro,
                                                                      //mostrando el mensaje de error en la vista.
            }

            ResultadoCambiarEstadoProyecto resultado; // El caso de uso devuelve un enum que indica qué pasó:
                                                      // si se cambió, si ya estaba así, si no se encontró el proyecto, etc.

            try
            {
                resultado = await _cambiarEstadoProyecto.EjecutarAsync(id, estadoElegido.Value, User.GetObjectId(), HttpContext.RequestAborted);
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                // RNF-12: igual que en el alta, registramos solo el tipo de error.
                _logger.LogError(
                    "No se pudo cambiar el estado de un proyecto. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                TempData["MensajeError"] = "No se pudo cambiar el estado por un error inesperado. Volvé a intentarlo.";

                return RedirectToAction(nameof(Detalle), new { id });
            }

            switch (resultado)
            {
                case ResultadoCambiarEstadoProyecto.ProyectoNoEncontrado:
                    return NotFound();

                case ResultadoCambiarEstadoProyecto.SinAutorizacion:
                    return Forbid();

                case ResultadoCambiarEstadoProyecto.EstadoCambiado:
                    TempData["MensajeExito"] =
                        "El estado del proyecto cambió a " + NombreDeEstadoProyecto.Obtener(estadoElegido.Value) + ".";
                    break;

                case ResultadoCambiarEstadoProyecto.YaTeniaEseEstado:
                    TempData["MensajeAdvertencia"] =
                        "El proyecto ya estaba en " + NombreDeEstadoProyecto.Obtener(estadoElegido.Value) + ". No se realizaron cambios.";
                    break;

                case ResultadoCambiarEstadoProyecto.ResponsableModificado:
                    TempData["MensajeError"] =
                        "No se cambió el estado porque el proyecto se modificó mientras tanto. Revisalo y volvé a intentarlo.";
                    break;

                default:
                    TempData["MensajeError"] = "No se pudo cambiar el estado: elegí uno de los estados disponibles.";
                    break;
            }

            // Volvemos a la ficha con un GET: muestra el estado nuevo y, si se recarga la página,
            // no se repite el envío.
            return RedirectToAction(nameof(Detalle), new { id });
        }

        // Busca cuál de los cinco estados corresponde al valor que llegó del formulario.
        // Lo comparamos nosotros porque la conversión automática del framework acepta cosas como
        // "1,2" y las transforma en otro estado.
        private static EstadoProyecto? BuscarEstadoPorValor(string? valorRecibido)
        {
            foreach (EstadoProyecto estado in Enum.GetValues<EstadoProyecto>())
            {
                int valorDelEstado = (int)estado;

                if (valorDelEstado.ToString() == valorRecibido)
                {
                    return estado;
                }
            }

            return null;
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

        // Arma las opciones de los filtros del listado y deja marcada la que se eligió.
        // Ojo que no son las mismas que las del alta: acá van también los clientes y usuarios
        // inactivos, porque pueden tener proyectos anteriores que hay que poder encontrar.
        private async Task CargarOpcionesDeFiltros(ListadoProyectosViewModel modelo, CancellationToken cancellationToken)
        {
            // El null en «activo» trae a todos los clientes.
            var clientes = await _consultarClientes.EjecutarAsync(null, null, cancellationToken);

            foreach (var cliente in clientes)
            {
                SelectListItem opcion = new SelectListItem(cliente.Nombre, cliente.Id.ToString());
                opcion.Selected = cliente.Id == modelo.Filtros.ClienteId;
                modelo.Clientes.Add(opcion);
            }

            // Los estados son fijos (RF-51), así que salen directo del enum.
            foreach (EstadoProyecto estado in Enum.GetValues<EstadoProyecto>())
            {
                int valorDelEstado = (int)estado;

                SelectListItem opcion = new SelectListItem(NombreDeEstadoProyecto.Obtener(estado), valorDelEstado.ToString());
                opcion.Selected = estado == modelo.Filtros.Estado;
                modelo.Estados.Add(opcion);
            }

            // Los tipos de proyecto fijos de la aplicación (RF-47).
            var tiposProyecto = await _consultarTiposProyecto.EjecutarAsync(cancellationToken);

            foreach (var tipo in tiposProyecto)
            {
                SelectListItem opcion = new SelectListItem(tipo.Nombre, tipo.Id.ToString());
                opcion.Selected = tipo.Id == modelo.Filtros.TipoProyectoId;
                modelo.TiposProyecto.Add(opcion);
            }

            var usuarios = await _consultarUsuarios.EjecutarAsync(cancellationToken);

            foreach (var usuario in usuarios)
            {
                SelectListItem opcion = new SelectListItem(usuario.NombreCompleto, usuario.Id.ToString());
                opcion.Selected = usuario.Id == modelo.Filtros.ResponsableId;
                modelo.Responsables.Add(opcion);
            }
        }

        // Si se eligió un valor y ninguna opción quedó marcada, ese valor no existe.
        private void ComprobarFiltroElegido(string campo, int? valorElegido, List<SelectListItem> opciones)
        {
            if (!valorElegido.HasValue)
            {
                return;
            }

            foreach (SelectListItem opcion in opciones)
            {
                if (opcion.Selected)
                {
                    return;
                }
            }

            ModelState.AddModelError(campo, "La opción elegida no existe.");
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

            modelo.Responsables = await ObtenerResponsablesActivos(cancellationToken);
        }

        // El Responsable puede tener cualquier rol, pero tiene que estar activo (RF-48 y RF-52).
        private async Task<List<SelectListItem>> ObtenerResponsablesActivos(CancellationToken cancellationToken)
        {
            var usuarios = await _consultarUsuarios.EjecutarAsync(cancellationToken);
            List<SelectListItem> responsables = new List<SelectListItem>();

            foreach (var usuario in usuarios)
            {
                if (usuario.Activo)
                {
                    responsables.Add(new SelectListItem(usuario.NombreCompleto, usuario.Id.ToString()));
                }
            }

            return responsables;
        }

        // GET: /Proyectos/Modificar/5
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public async Task<IActionResult> Modificar([FromRoute] int id)
        {
            var consulta = await _modificarProyecto.ObtenerParaModificarAsync(
                id, User.GetObjectId(), HttpContext.RequestAborted);

            if (consulta.Resultado == ResultadoModificarProyecto.ProyectoNoEncontrado)
            {
                return NotFound();
            }

            if (consulta.Proyecto == null)
            {
                return Forbid();
            }

            Proyecto proyecto = consulta.Proyecto;

            // Cargamos los datos actuales para que el formulario
            // aparezca completo cuando el usuario entra a modificarlo.
            ModificarProyectoViewModel modelo = new ModificarProyectoViewModel
            {
                Nombre = proyecto.Nombre,
                TipoProyectoId = proyecto.TipoProyectoId,
                FechaInicio = proyecto.FechaInicio,
                FechaEstimadaFinalizacion = proyecto.FechaEstimadaFinalizacion
            };

            bool datosCargados = await CargarDatosModificacion(
                modelo, id, HttpContext.RequestAborted);

            if (!datosCargados)
            {
                return NotFound();
            }

            return View(modelo);
        }


        // POST: /Proyectos/Modificar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public async Task<IActionResult> Modificar(
            [FromRoute] int id,
            ModificarProyectoViewModel modelo)
        {
            // Comprobamos los permisos incluso si el formulario
            // llega con errores de validación.
            var consulta = await _modificarProyecto.ObtenerParaModificarAsync(
                id, User.GetObjectId(), HttpContext.RequestAborted);

            if (consulta.Resultado == ResultadoModificarProyecto.ProyectoNoEncontrado)
            {
                return NotFound();
            }

            if (consulta.Proyecto == null)
            {
                return Forbid();
            }

            bool datosCargados = await CargarDatosModificacion(
                modelo, id, HttpContext.RequestAborted);

            if (!datosCargados)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                return View(modelo);
            }

            (ResultadoModificarProyecto Resultado, List<ErrorProyectoDto> Errores) resultado;

            try
            {
                resultado = await _modificarProyecto.EjecutarAsync(
                    id,
                    modelo.Nombre,
                    modelo.TipoProyectoId,
                    modelo.FechaInicio,
                    modelo.FechaEstimadaFinalizacion,
                    User.GetObjectId(),
                    HttpContext.RequestAborted);
            }
            catch (OperationCanceledException)
                when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                _logger.LogError(
                    "No se pudo modificar el proyecto {ProyectoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    id,
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                TempData["MensajeError"] =
                    "No se pudo modificar el proyecto. Volvé a intentarlo.";

                return View(modelo);
            }

            switch (resultado.Resultado)
            {
                case ResultadoModificarProyecto.Modificado:
                    TempData["MensajeExito"] =
                        "El proyecto se modificó correctamente.";

                    return RedirectToAction(nameof(Detalle), new { id });

                case ResultadoModificarProyecto.DatosInvalidos:
                    foreach (ErrorProyectoDto error in resultado.Errores)
                    {
                        ModelState.AddModelError(error.Campo, error.Mensaje);
                    }

                    return View(modelo);

                case ResultadoModificarProyecto.SinAutorizacion:
                    return Forbid();

                case ResultadoModificarProyecto.ProyectoNoEncontrado:
                    return NotFound();

                case ResultadoModificarProyecto.ResponsableModificado:
                    TempData["MensajeError"] =
                        "El proyecto se modificó mientras tanto. Revisalo y volvé a intentarlo.";

                    return RedirectToAction(nameof(Detalle), new { id });

                default:
                    TempData["MensajeError"] =
                        "No se pudo modificar el proyecto.";

                    return View(modelo);
            }
        }

        private async Task<bool> CargarDatosModificacion(
    ModificarProyectoViewModel modelo,
    int proyectoId,
    CancellationToken cancellationToken)
        {
            ProyectoDetalleDto? proyecto = await _consultarProyectoDetalle
                .EjecutarAsync(proyectoId, cancellationToken);

            if (proyecto == null)
            {
                return false;
            }

            // Estos datos siempre se obtienen desde la base de datos.
            // No confiamos en valores enviados por el navegador.
            modelo.Id = proyecto.Id;
            modelo.Codigo = proyecto.Codigo;
            modelo.NombreCliente = proyecto.NombreCliente;
            modelo.NombreResponsable = proyecto.NombreResponsable;

            modelo.TiposProyecto.Clear();

            var tiposProyecto = await _consultarTiposProyecto
                .EjecutarAsync(cancellationToken);

            foreach (var tipo in tiposProyecto)
            {
                modelo.TiposProyecto.Add(
                    new SelectListItem(tipo.Nombre, tipo.Id.ToString()));
            }

            return true;
        }


    }
}
