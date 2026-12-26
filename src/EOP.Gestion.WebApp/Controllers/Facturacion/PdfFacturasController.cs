using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.WebApp.ViewModels.Proyectos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web;
using Microsoft.Net.Http.Headers;

namespace EOP.Gestion.WebApp.Controllers
{
    // Entrega el PDF original de las facturas que se ven en las pestañas de la ficha del proyecto
    // (US-036, RF-83). El archivo es privado (RNF-5): no damos ninguna dirección de Azure, lo lee la
    // aplicación y se lo va pasando al navegador. NoStore le pide que no se quede con una copia.
    //
    // El id de la ruta es siempre el del proyecto, y facturaId llega en la consulta.
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class PdfFacturasController : Controller
    {
        private const string TipoPdf = "application/pdf";

        private readonly DescargarPdfFactura _descargarPdfFactura;
        private readonly ILogger<PdfFacturasController> _logger;

        public PdfFacturasController(
            DescargarPdfFactura descargarPdfFactura,
            ILogger<PdfFacturasController> logger)
        {
            _descargarPdfFactura = descargarPdfFactura;
            _logger = logger;
        }

        // GET: /PdfFacturas/VerVenta/5?facturaId=12
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public Task<IActionResult> VerVenta([FromRoute] int id, [FromQuery] int facturaId)
        {
            return EntregarAsync(id, facturaId, esVenta: true, paraVer: true);
        }

        // GET: /PdfFacturas/DescargarVenta/5?facturaId=12
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public Task<IActionResult> DescargarVenta([FromRoute] int id, [FromQuery] int facturaId)
        {
            return EntregarAsync(id, facturaId, esVenta: true, paraVer: false);
        }

        // GET: /PdfFacturas/VerCompra/5?facturaId=12
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public Task<IActionResult> VerCompra([FromRoute] int id, [FromQuery] int facturaId)
        {
            return EntregarAsync(id, facturaId, esVenta: false, paraVer: true);
        }

        // GET: /PdfFacturas/DescargarCompra/5?facturaId=12
        [HttpGet]
        [Authorize(Roles = "Operador,Supervisor,Administrador")]
        public Task<IActionResult> DescargarCompra([FromRoute] int id, [FromQuery] int facturaId)
        {
            return EntregarAsync(id, facturaId, esVenta: false, paraVer: false);
        }

        // Lo que tienen en común las cuatro acciones: pedir el PDF al caso de uso y contestar según
        // lo que haya pasado.
        private async Task<IActionResult> EntregarAsync(int proyectoId, int facturaId, bool esVenta, bool paraVer)
        {
            SeccionFichaProyecto seccion;

            if (esVenta)
            {
                seccion = SeccionFichaProyecto.FacturasDeVenta;
            }
            else
            {
                seccion = SeccionFichaProyecto.FacturasDeCompra;
            }

            string mensajeDeError;

            if (paraVer)
            {
                mensajeDeError = "No se pudo abrir el PDF de la factura. Intentá de nuevo más tarde.";
            }
            else
            {
                mensajeDeError = "No se pudo descargar el PDF de la factura. Intentá de nuevo más tarde.";
            }

            ResultadoDescargarPdfFactura resultado;

            try
            {
                if (esVenta)
                {
                    resultado = await _descargarPdfFactura.EjecutarVentaAsync(
                        proyectoId, facturaId, User.GetObjectId(), HttpContext.RequestAborted);
                }
                else
                {
                    resultado = await _descargarPdfFactura.EjecutarCompraAsync(
                        proyectoId, facturaId, User.GetObjectId(), HttpContext.RequestAborted);
                }
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                // RNF-12: registramos solo el tipo de error, porque el mensaje puede traer datos
                // de la factura.
                _logger.LogError(
                    "No se pudo entregar el PDF de la factura {FacturaId} del proyecto {ProyectoId}. Es de venta: {EsVenta}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    facturaId,
                    proyectoId,
                    esVenta,
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                return VolverALaPestanaConError(proyectoId, seccion, mensajeDeError);
            }

            if (resultado.Estado == EstadoDescargarPdfFactura.SinAutorizacion)
            {
                return Forbid();
            }

            if (resultado.Estado == EstadoDescargarPdfFactura.FacturaNoEncontrada)
            {
                return NotFound();
            }

            if (resultado.Estado != EstadoDescargarPdfFactura.Disponible)
            {
                // El PDF no está o falló el almacenamiento (RNF-13): la ficha sigue funcionando.
                _logger.LogError(
                    "No se pudo entregar el PDF de la factura {FacturaId} del proyecto {ProyectoId}. Es de venta: {EsVenta}. Estado: {Estado}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    facturaId,
                    proyectoId,
                    esVenta,
                    resultado.Estado,
                    resultado.TipoDeFalla,
                    HttpContext.TraceIdentifier);

                return VolverALaPestanaConError(proyectoId, seccion, mensajeDeError);
            }

            // Que el navegador respete el tipo que le decimos y no intente adivinarlo. Una factura
            // siempre es un PDF, así que no dependemos del tipo que diga el almacenamiento.
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            if (paraVer)
            {
                // «inline» le pide al navegador que lo muestre en la pestaña en lugar de guardarlo.
                ContentDispositionHeaderValue disposicion = new ContentDispositionHeaderValue("inline");
                disposicion.SetHttpFileName(resultado.NombreArchivo);
                Response.Headers.ContentDisposition = disposicion.ToString();

                return File(resultado.Archivo!.Contenido, TipoPdf);
            }

            // Al pasarle el nombre, el archivo se descarga. MVC lo va mandando de a partes y lo cierra.
            return File(resultado.Archivo!.Contenido, TipoPdf, resultado.NombreArchivo);
        }

        // El mensaje no da detalles técnicos: esos quedan en los logs.
        private IActionResult VolverALaPestanaConError(int proyectoId, SeccionFichaProyecto seccion, string mensaje)
        {
            TempData["MensajeError"] = mensaje;

            return RedirectToAction("Detalle", "Proyectos", new { id = proyectoId, seccion });
        }
    }
}
