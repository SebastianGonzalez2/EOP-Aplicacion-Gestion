using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.DTOs.Proveedores;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Proveedores;
using EOP.Gestion.Infrastructure.Consultas.Proyectos;
using EOP.Gestion.WebApp.Servicios;
using EOP.Gestion.WebApp.ViewModels.Facturacion;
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

        public FacturasCompraController(
            ConsultarProyectoDetalle consultarProyecto,
            ConsultarProveedoresParaSeleccion consultarProveedores,
            DatosFiscalesEop datosFiscalesEop,
            ValidarFacturaCompra validarFacturaCompra)
        {
            _consultarProyecto = consultarProyecto;
            _consultarProveedores = consultarProveedores;
            _datosFiscalesEop = datosFiscalesEop;
            _validarFacturaCompra = validarFacturaCompra;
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

            Dictionary<string, string> errores = await _validarFacturaCompra.EjecutarAsync(
                modelo.ProveedorId,
                modelo.TipoComprobante,
                modelo.FechaEmision,
                modelo.Serie,
                modelo.NumeroReal,
                modelo.Importe,
                modelo.Moneda,
                modelo.RutReceptor,
                modelo.PdfOriginal?.FileName,
                contenidoPdf,
                HttpContext.RequestAborted);

            AgregarErroresAlFormulario(errores);

            if (!ModelState.IsValid)
            {
                return View(modelo);
            }

            // El guardado definitivo se implementará en la S5-T16.
            ModelState.AddModelError(
                string.Empty,
                "El guardado de facturas todavía no está disponible.");

            return View(modelo);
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
                // El RUT de EOP es un dato automático, así que su error
                // va en el resumen general y no debajo de un campo.
                if (error.Key == nameof(RegistrarFacturaCompraViewModel.RutReceptor))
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
