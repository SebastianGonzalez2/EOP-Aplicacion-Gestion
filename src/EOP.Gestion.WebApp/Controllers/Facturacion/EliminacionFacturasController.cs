using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.WebApp.ViewModels.Proyectos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web;

namespace EOP.Gestion.WebApp.Controllers
{
    // Recibe la confirmación de eliminar una factura desde las pestañas de la ficha del proyecto
    // (US-049, RF-78). Solo hay acciones POST: eliminar nunca se puede disparar con un enlace.
    [Authorize]
    public class EliminacionFacturasController : Controller
    {
        private readonly EliminarFactura _eliminarFactura;
        private readonly ILogger<EliminacionFacturasController> _logger;

        public EliminacionFacturasController(
            EliminarFactura eliminarFactura,
            ILogger<EliminacionFacturasController> logger)
        {
            _eliminarFactura = eliminarFactura;
            _logger = logger;
        }

        // POST: /EliminacionFacturas/Venta/5
        // El id de la ruta es el del proyecto y facturaId viene del formulario de confirmación.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Supervisor,Administrador")]
        public Task<IActionResult> Venta([FromRoute] int id, [FromForm] int facturaId, [FromForm] bool confirmar)
        {
            return EliminarAsync(id, facturaId, confirmar, esVenta: true);
        }

        // POST: /EliminacionFacturas/Compra/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Supervisor,Administrador")]
        public Task<IActionResult> Compra([FromRoute] int id, [FromForm] int facturaId, [FromForm] bool confirmar)
        {
            return EliminarAsync(id, facturaId, confirmar, esVenta: false);
        }

        // Lo que tienen en común las dos categorías. Cambian el caso de uso, los textos y la
        // pestaña a la que se vuelve.
        private async Task<IActionResult> EliminarAsync(int proyectoId, int facturaId, bool confirmar, bool esVenta)
        {
            string nombreFactura;
            SeccionFichaProyecto seccion;

            if (esVenta)
            {
                nombreFactura = "factura de venta";
                seccion = SeccionFichaProyecto.FacturasDeVenta;
            }
            else
            {
                nombreFactura = "factura de compra";
                seccion = SeccionFichaProyecto.FacturasDeCompra;
            }

            // RNF-1: sin la confirmación del diálogo no se elimina nada.
            if (!confirmar)
            {
                TempData["MensajeAdvertencia"] = "No se eliminó la factura porque falta confirmar la operación.";

                return VolverALaPestana(proyectoId, seccion);
            }

            ResultadoEliminarFactura resultado;

            try
            {
                if (esVenta)
                {
                    resultado = await _eliminarFactura.EliminarVentaAsync(
                        proyectoId, facturaId, User.GetObjectId(), HttpContext.RequestAborted);
                }
                else
                {
                    resultado = await _eliminarFactura.EliminarCompraAsync(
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
                    "No se pudo eliminar la factura {FacturaId} del proyecto {ProyectoId}. Es de venta: {EsVenta}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    facturaId,
                    proyectoId,
                    esVenta,
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                // Con un error no sabemos si la base llegó a marcarla, así que no afirmamos
                // ninguna de las dos cosas: el listado muestra cómo quedó.
                TempData["MensajeError"] =
                    "No se pudo confirmar la eliminación. Revisá el listado y, si la factura sigue ahí, intentá de nuevo más tarde.";

                return VolverALaPestana(proyectoId, seccion);
            }

            if (resultado == ResultadoEliminarFactura.SinAutorizacion)
            {
                return Forbid();
            }

            if (resultado == ResultadoEliminarFactura.Eliminada)
            {
                TempData["MensajeExito"] = "La " + nombreFactura + " se eliminó correctamente.";
            }
            else
            {
                TempData["MensajeAdvertencia"] =
                    "No se encontró esa " + nombreFactura + " entre las activas del proyecto. Puede que ya se haya eliminado.";
            }

            return VolverALaPestana(proyectoId, seccion);
        }

        // Redirigimos para que recargar la página no vuelva a enviar la eliminación.
        private IActionResult VolverALaPestana(int proyectoId, SeccionFichaProyecto seccion)
        {
            return RedirectToAction("Detalle", "Proyectos", new { id = proyectoId, seccion });
        }
    }
}
