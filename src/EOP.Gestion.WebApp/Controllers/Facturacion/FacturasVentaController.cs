using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.ServiciosDominio.Clientes;
using EOP.Gestion.Infrastructure.Consultas.Facturacion;
using EOP.Gestion.WebApp.Servicios;
using EOP.Gestion.WebApp.ViewModels.Facturacion;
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

        public FacturasVentaController(
            ConsultarDatosRegistroFacturaVenta consultarDatosRegistro,
            DatosFiscalesEop datosFiscalesEop,
            ValidarFacturaVenta validarFacturaVenta)
        {
            _consultarDatosRegistro = consultarDatosRegistro;
            _datosFiscalesEop = datosFiscalesEop;
            _validarFacturaVenta = validarFacturaVenta;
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

            Dictionary<string, string> errores =
                await _validarFacturaVenta.EjecutarAsync(
                    modelo.TipoComprobante,
                    modelo.FechaEmision,
                    modelo.Serie,
                    modelo.NumeroReal,
                    modelo.Importe,
                    modelo.Moneda,
                    modelo.RutEmisor,
                    modelo.RutReceptor,
                    modelo.PdfOriginal?.FileName,
                    contenidoPdf,
                    HttpContext.RequestAborted);

            foreach (var error in errores)
            {
                // Los RUT son datos automáticos, por eso mostramos
                // sus errores en el resumen general del formulario.
                if (error.Key == "RutEmisor" ||
                    error.Key == "RutReceptor")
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

            if (!ModelState.IsValid)
            {
                return View(modelo);
            }

            // El guardado definitivo se implementará en la S5-T13.
            ModelState.AddModelError(
                string.Empty,
                "El guardado de facturas todavía no está disponible.");

            return View(modelo);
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