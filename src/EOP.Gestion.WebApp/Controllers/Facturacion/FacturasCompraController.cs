using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.DTOs.Proveedores;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Proveedores;
using EOP.Gestion.Infrastructure.Consultas.Proyectos;
using EOP.Gestion.WebApp.Servicios;
using EOP.Gestion.WebApp.ViewModels.Facturacion;
using EOP.Gestion.WebApp.ViewModels.Presupuestos;
using EOP.Gestion.WebApp.ViewModels.Proyectos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Globalization;

namespace EOP.Gestion.WebApp.Controllers
{
    [Authorize]
    public class FacturasCompraController : Controller
    {
        private readonly ConsultarProyectoDetalle _consultarProyecto;
        private readonly ConsultarProveedoresParaSeleccion _consultarProveedores;
        private readonly DatosFiscalesEop _datosFiscalesEop;
        private readonly ValidarFacturaCompra _validarFacturaCompra;
        private readonly GuardarFacturaCompra _guardarFacturaCompra;
        private readonly ILogger<FacturasCompraController> _logger;

        public FacturasCompraController(
            ConsultarProyectoDetalle consultarProyecto,
            ConsultarProveedoresParaSeleccion consultarProveedores,
            DatosFiscalesEop datosFiscalesEop,
            ValidarFacturaCompra validarFacturaCompra,
            GuardarFacturaCompra guardarFacturaCompra,
            ILogger<FacturasCompraController> logger)
        {
            _consultarProyecto = consultarProyecto;
            _consultarProveedores = consultarProveedores;
            _datosFiscalesEop = datosFiscalesEop;
            _validarFacturaCompra = validarFacturaCompra;
            _guardarFacturaCompra = guardarFacturaCompra;
            _logger = logger;
        }

        // El id de la ruta es el del proyecto desde el que se inicia el registro.
        [HttpGet]
        [Authorize(Roles = "Administrador,Supervisor")]
        public async Task<IActionResult> Registrar([FromRoute] int id)
        {
            var modelo = new RegistrarFacturaCompraViewModel();

            bool proyectoEncontrado = await PrepararFormularioAsync(id, modelo);

            if (!proyectoEncontrado)
            {
                return NotFound();
            }

            return View(modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Supervisor")]
        public async Task<IActionResult> Registrar([FromRoute] int id, RegistrarFacturaCompraViewModel modelo)
        {
            // Volvemos a obtener los datos desde la base.
            // No confiamos en valores enviados por el navegador.
            bool proyectoEncontrado = await PrepararFormularioAsync(id, modelo);

            if (!proyectoEncontrado)
            {
                return NotFound();
            }

            // Abrimos el archivo para comprobar su contenido.
            using Stream? contenidoPdf = modelo.PdfOriginal?.OpenReadStream();

            // Leemos el importe con la misma regla que en presupuestos: coma o punto para
            // los decimales, sin importar el idioma del servidor.
            decimal? importe;

            if (!ConceptoManualViewModel.InterpretarDecimal(modelo.Importe, out importe))
            {
                ModelState.AddModelError(
                    nameof(modelo.Importe),
                    RegistrarFacturaVentaViewModel.MensajeImporteNoValido);
            }

            if (!ModelState.IsValid)
            {
                // MVC ya encontró errores, así que no guardamos. Igual corremos nuestras
                // validaciones para que el usuario vea todo lo que tiene que corregir.
                Dictionary<string, string> errores = await _validarFacturaCompra.EjecutarAsync(
                    modelo.ProveedorId,
                    modelo.TipoComprobante,
                    modelo.FechaEmision,
                    modelo.Serie,
                    modelo.NumeroReal,
                    importe,
                    modelo.Moneda,
                    modelo.RutReceptor,
                    modelo.PdfOriginal?.FileName,
                    contenidoPdf,
                    HttpContext.RequestAborted);

                AgregarErroresAlFormulario(errores);

                return View(modelo);
            }

            var datos = new DatosFacturaCompraDto
            {
                ProyectoId = modelo.ProyectoId,
                RutReceptor = modelo.RutReceptor,
                ProveedorId = modelo.ProveedorId,
                TipoComprobante = modelo.TipoComprobante,
                FechaEmision = modelo.FechaEmision,
                Serie = modelo.Serie,
                NumeroReal = modelo.NumeroReal,
                Importe = importe,
                Moneda = modelo.Moneda,
                NombrePdf = modelo.PdfOriginal?.FileName,
                ContenidoPdf = contenidoPdf
            };

            ResultadoGuardarFacturaCompra resultado;

            try
            {
                resultado = await _guardarFacturaCompra.EjecutarAsync(
                    datos,
                    HttpContext.RequestAborted);
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                // El usuario cerró la pestaña: no es una falla y no hay a quién avisarle.
                throw;
            }
            catch (Exception excepcion)
            {
                // Por ejemplo, la base dejó de responder mientras validábamos. Todavía no se subió
                // el PDF, así que alcanza con avisar (RNF-13). Registramos solo el tipo de error
                // porque el mensaje puede traer datos de la factura (RNF-12).
                _logger.LogError(
                    "No se pudo guardar una factura de compra del proyecto {ProyectoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    id,
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                ModelState.AddModelError(string.Empty, GuardarFacturaCompra.MensajeFallaAlRegistrar);

                return View(modelo);
            }

            if (resultado.TipoDeFalla != null || resultado.ReferenciaSinAsociar != null)
            {
                // La referencia permite encontrar el PDF si quedó en el almacenamiento sin su factura.
                _logger.LogError(
                    "No se pudo guardar una factura de compra del proyecto {ProyectoId}. Tipo de error: {TipoError}. Referencia sin asociar: {Referencia}. Id de solicitud: {IdSolicitud}",
                    id,
                    resultado.TipoDeFalla,
                    resultado.ReferenciaSinAsociar,
                    HttpContext.TraceIdentifier);
            }

            if (resultado.Errores.Count > 0)
            {
                AgregarErroresAlFormulario(resultado.Errores);

                return View(modelo);
            }

            TempData["MensajeExito"] =
                "La factura de compra " + resultado.Codigo + " se registró correctamente.";

            // Redirigimos para que recargar la página no vuelva a enviar la factura.
            return RedirectToAction(
                "Detalle",
                "Proyectos",
                new { id, seccion = SeccionFichaProyecto.FacturasDeCompra });
        }

        private async Task<bool> PrepararFormularioAsync(
            int proyectoId,
            RegistrarFacturaCompraViewModel modelo)
        {
            ProyectoDetalleDto? proyecto = await _consultarProyecto.EjecutarAsync(
                proyectoId,
                HttpContext.RequestAborted);

            if (proyecto == null)
            {
                return false;
            }

            modelo.ProyectoId = proyecto.Id;
            modelo.NombreProyecto = proyecto.Nombre;
            modelo.NombreReceptor = "EOP";

            modelo.RutReceptor =
                _datosFiscalesEop.ObtenerRutNormalizado()
                ?? string.Empty;

            List<ProveedorOpcionDto> proveedores =
                await _consultarProveedores.EjecutarAsync(HttpContext.RequestAborted);

            modelo.Proveedores = new List<SelectListItem>();

            foreach (ProveedorOpcionDto proveedor in proveedores)
            {
                modelo.Proveedores.Add(new SelectListItem
                {
                    Text = proveedor.Nombre,
                    Value = proveedor.Id.ToString(CultureInfo.InvariantCulture)
                });
            }

            return true;
        }

        private void AgregarErroresAlFormulario(Dictionary<string, string> errores)
        {
            foreach (KeyValuePair<string, string> error in errores)
            {
                // El RUT de EOP y la cotización son datos automáticos, y las fallas técnicas no
                // son de ningún campo: van en el resumen general y no debajo de un campo.
                if (error.Key == nameof(RegistrarFacturaCompraViewModel.RutReceptor) ||
                    error.Key == GuardarFacturaCompra.ClaveErrorCotizacion ||
                    error.Key == GuardarFacturaCompra.ClaveErrorGuardado)
                {
                    ModelState.AddModelError(string.Empty, error.Value);
                }
                else if (ModelState.GetFieldValidationState(error.Key) != ModelValidationState.Invalid)
                {
                    // Si MVC ya marcó el campo, no repetimos el error.
                    ModelState.AddModelError(error.Key, error.Value);
                }
            }
        }
    }
}
