using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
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

        public FacturasVentaController(
            ConsultarDatosRegistroFacturaVenta consultarDatosRegistro,
            DatosFiscalesEop datosFiscalesEop)
        {
            _consultarDatosRegistro = consultarDatosRegistro;
            _datosFiscalesEop = datosFiscalesEop;
        }

        [HttpGet]
        [Authorize(Roles = "Administrador,Supervisor")]
        public async Task<IActionResult> Registrar([FromRoute] int id)
        {
            var modelo = new RegistrarFacturaVentaViewModel();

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
        public async Task<IActionResult> Registrar([FromRoute] int id,RegistrarFacturaVentaViewModel modelo)
        {
            // Volvemos a obtener los datos desde la base.
            // No confiamos en valores enviados por el navegador.
            bool proyectoEncontrado = await PrepararFormularioAsync(id, modelo);

            if (!proyectoEncontrado)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(modelo.RutEmisor))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "El RUT de EOP todavía no está configurado.");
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
            modelo.RutReceptor = datos.RutReceptor;
            modelo.NombreEmisor = "EOP";

            modelo.RutEmisor =
                _datosFiscalesEop.ObtenerRutNormalizado()
                ?? string.Empty;

            modelo.TiposComprobante = new List<SelectListItem>
            {
                CrearOpcion(
                    TipoComprobante.EFactura, "e-Factura (111)"),

                CrearOpcion(
                    TipoComprobante.ETicket, "e-Ticket (101)"),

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
                Value = ((int)tipo).ToString(CultureInfo.InvariantCulture)
            };
        }
    }
}