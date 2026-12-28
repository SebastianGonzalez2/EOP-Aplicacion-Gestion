using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.ServiciosDominio.Clientes;
using EOP.Gestion.Infrastructure.Consultas.Facturacion;
using EOP.Gestion.WebApp.Servicios;
using EOP.Gestion.WebApp.ViewModels.Facturacion;
using EOP.Gestion.WebApp.ViewModels.Presupuestos;
using EOP.Gestion.WebApp.ViewModels.Proyectos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Globalization;

namespace EOP.Gestion.WebApp.Controllers
{
    [Authorize]
    public class FacturasVentaController : Controller
    {
        private readonly ConsultarDatosRegistroFacturaVenta
            _consultarDatosRegistro;

        private readonly DatosFiscalesEop _datosFiscalesEop;

        private readonly ValidarFacturaVenta _validarFacturaVenta;

        private readonly GuardarFacturaVenta _guardarFacturaVenta;

        private readonly ILogger<FacturasVentaController> _logger;

        public FacturasVentaController(
            ConsultarDatosRegistroFacturaVenta consultarDatosRegistro,
            DatosFiscalesEop datosFiscalesEop,
            ValidarFacturaVenta validarFacturaVenta,
            GuardarFacturaVenta guardarFacturaVenta,
            ILogger<FacturasVentaController> logger)
        {
            _consultarDatosRegistro = consultarDatosRegistro;
            _datosFiscalesEop = datosFiscalesEop;
            _validarFacturaVenta = validarFacturaVenta;
            _guardarFacturaVenta = guardarFacturaVenta;
            _logger = logger;
        }

        [HttpGet]
        [Authorize(Roles = "Administrador,Supervisor")]
        public async Task<IActionResult> Registrar([FromRoute] int id)
        {
            var modelo = new RegistrarFacturaVentaViewModel();

            bool proyectoEncontrado =
                await PrepararFormularioAsync(id, modelo);

            if (!proyectoEncontrado)
            {
                return NotFound();
            }

            return View(modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Supervisor")]
        public async Task<IActionResult> Registrar(
            [FromRoute] int id,
            RegistrarFacturaVentaViewModel modelo)
        {
            // Volvemos a obtener los datos desde la base.
            // No confiamos en valores enviados por el navegador.
            bool proyectoEncontrado =
                await PrepararFormularioAsync(id, modelo);

            if (!proyectoEncontrado)
            {
                return NotFound();
            }

            // Abrimos el archivo para comprobar su contenido.
            using Stream? contenidoPdf =
                modelo.PdfOriginal?.OpenReadStream();

            // Leemos el importe con la misma regla que en presupuestos: coma o punto para
            // los decimales, sin importar el idioma del servidor.
            decimal? importe;

            if (!ConceptoManualViewModel.InterpretarDecimal(modelo.Importe, out importe))
            {
                ModelState.AddModelError(
                    nameof(modelo.Importe),
                    RegistrarFacturaVentaViewModel.MensajeImporteNoValido);
            }

            // Si MVC ya encontró errores, completamos las validaciones
            // para mostrar todo lo que el usuario debe corregir.
            if (!ModelState.IsValid)
            {
                Dictionary<string, string> errores =
                    await _validarFacturaVenta.EjecutarAsync(
                        modelo.TipoComprobante,
                        modelo.FechaEmision,
                        modelo.Serie,
                        modelo.NumeroReal,
                        importe,
                        modelo.Moneda,
                        modelo.RutEmisor,
                        modelo.RutReceptor,
                        modelo.PdfOriginal?.FileName,
                        contenidoPdf,
                        HttpContext.RequestAborted);

                AgregarErroresAlFormulario(errores);

                return View(modelo);
            }

            // Armamos el DTO con los datos manuales y los datos
            // del proyecto y cliente obtenidos desde el servidor.
            var datos = new DatosFacturaVentaDto
            {
                ProyectoId = modelo.ProyectoId,
                ClienteId = modelo.ClienteId,
                RutEmisor = modelo.RutEmisor,
                RutReceptor = modelo.RutReceptor,
                TipoComprobante = modelo.TipoComprobante,
                FechaEmision = modelo.FechaEmision,
                Serie = modelo.Serie,
                NumeroReal = modelo.NumeroReal,
                Importe = importe,
                Moneda = modelo.Moneda,
                NombrePdf = modelo.PdfOriginal?.FileName,
                ContenidoPdf = contenidoPdf
            };

            ResultadoGuardarFacturaVenta resultado;

            try
            {
                resultado =
                    await _guardarFacturaVenta.EjecutarAsync(
                        datos,
                        HttpContext.RequestAborted);
            }
            catch (OperationCanceledException)
                when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                // Si el usuario cerró la pestaña antes de comenzar
                // el guardado, no lo consideramos una falla.
                throw;
            }
            catch (Exception excepcion)
            {
                // Registramos solamente información técnica.
                // No guardamos RUT, importes ni mensajes de excepción
                // que puedan contener datos de la factura.
                _logger.LogError(
                    "No se pudo guardar una factura de venta del proyecto {ProyectoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    id,
                    excepcion.GetType().Name,
                    HttpContext.TraceIdentifier);

                ModelState.AddModelError(
                    string.Empty,
                    GuardarFacturaVenta.MensajeFallaAlRegistrar);

                return View(modelo);
            }

            if (resultado.TipoDeFalla != null ||
                resultado.ReferenciaSinAsociar != null)
            {
                // Si quedó un PDF sin asociar, registramos su referencia
                // para poder revisar qué ocurrió.
                _logger.LogError(
                    "Falla al registrar una factura de venta del proyecto {ProyectoId}. Tipo de error: {TipoError}. Referencia sin asociar: {Referencia}. Id de solicitud: {IdSolicitud}",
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
                "La factura de venta " +
                resultado.Codigo +
                " se registró correctamente.";

            // Redirigimos a la sección de facturas de venta.
            // Así evitamos que recargar la página vuelva a enviar
            // el formulario y registre otra factura.
            return RedirectToAction(
                "Detalle",
                "Proyectos",
                new
                {
                    id,
                    seccion = SeccionFichaProyecto.FacturasDeVenta
                });
        }

        private void AgregarErroresAlFormulario(
            Dictionary<string, string> errores)
        {
            foreach (var error in errores)
            {
                // Los RUT son datos automáticos, por eso mostramos
                // sus errores en el resumen general del formulario.
                // También mostramos ahí los errores de cotización
                // y las fallas técnicas del guardado.
                if (error.Key == "RutEmisor" ||
                    error.Key == "RutReceptor" ||
                    error.Key == GuardarFacturaVenta.ClaveErrorCotizacion ||
                    error.Key == GuardarFacturaVenta.ClaveErrorGuardado)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        error.Value);
                }
                else
                {
                    // Evitamos repetir errores que MVC ya detectó.
                    if (ModelState.TryGetValue(
                        error.Key, out var estadoCampo)
                        && estadoCampo.Errors.Count > 0)
                    {
                        continue;
                    }

                    ModelState.AddModelError(
                        error.Key,
                        error.Value);
                }
            }
        }

        private async Task<bool> PrepararFormularioAsync(
            int proyectoId,
            RegistrarFacturaVentaViewModel modelo)
        {
            DatosRegistroFacturaVentaDto? datos =
                await _consultarDatosRegistro.EjecutarAsync(
                    proyectoId,
                    HttpContext.RequestAborted);

            if (datos == null)
            {
                return false;
            }

            modelo.ProyectoId = datos.ProyectoId;
            modelo.ClienteId = datos.ClienteId;
            modelo.NombreProyecto = datos.NombreProyecto;
            modelo.NombreCliente = datos.NombreCliente;

            // El RUT receptor siempre sale del cliente asociado.
            modelo.RutReceptor =
                ValidadorRut.Normalizar(datos.RutReceptor);

            modelo.NombreEmisor = "EOP";

            modelo.RutEmisor =
                _datosFiscalesEop.ObtenerRutNormalizado()
                ?? string.Empty;

            modelo.TiposComprobante = new List<SelectListItem>
            {
                CrearOpcion(
                    TipoComprobante.EFactura,
                    "e-Factura (111)"),

                CrearOpcion(
                    TipoComprobante.ETicket,
                    "e-Ticket (101)"),

                CrearOpcion(
                    TipoComprobante.NotaCreditoEFactura,
                    "Nota de crédito de e-Factura (112)"),

                CrearOpcion(
                    TipoComprobante.NotaCreditoETicket,
                    "Nota de crédito de e-Ticket (102)"),

                CrearOpcion(
                    TipoComprobante.NotaDebitoEFactura,
                    "Nota de débito de e-Factura (113)"),

                CrearOpcion(
                    TipoComprobante.NotaDebitoETicket,
                    "Nota de débito de e-Ticket (103)")
            };

            return true;
        }

        private static SelectListItem CrearOpcion(
            TipoComprobante tipo,
            string texto)
        {
            return new SelectListItem
            {
                Text = texto,
                Value = ((int)tipo).ToString(
                    CultureInfo.InvariantCulture)
            };
        }
    }
}