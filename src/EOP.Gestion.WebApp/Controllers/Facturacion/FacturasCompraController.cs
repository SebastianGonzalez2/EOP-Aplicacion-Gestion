using EOP.Gestion.Core.DTOs.Proveedores;
using EOP.Gestion.Core.DTOs.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Proveedores;
using EOP.Gestion.Infrastructure.Consultas.Proyectos;
using EOP.Gestion.WebApp.Servicios;
using EOP.Gestion.WebApp.ViewModels.Facturacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

        public FacturasCompraController(
            ConsultarProyectoDetalle consultarProyecto,
            ConsultarProveedoresParaSeleccion consultarProveedores,
            DatosFiscalesEop datosFiscalesEop)
        {
            _consultarProyecto = consultarProyecto;
            _consultarProveedores = consultarProveedores;
            _datosFiscalesEop = datosFiscalesEop;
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

            if (string.IsNullOrWhiteSpace(modelo.RutReceptor))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "El RUT de EOP todavía no está configurado.");
            }

            // La lista del navegador se puede manipular, así que comprobamos
            // que el proveedor elegido sea uno de los registrados.
            if (modelo.ProveedorId != null && !EsProveedorRegistrado(modelo))
            {
                ModelState.AddModelError(
                    nameof(modelo.ProveedorId),
                    "El proveedor seleccionado no existe.");
            }

            // El accept del campo es solo una ayuda del navegador.
            if (modelo.PdfOriginal != null && !TieneExtensionPdf(modelo.PdfOriginal))
            {
                ModelState.AddModelError(
                    nameof(modelo.PdfOriginal),
                    "El archivo debe ser un PDF.");
            }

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

        private static bool EsProveedorRegistrado(RegistrarFacturaCompraViewModel modelo)
        {
            string idElegido = modelo.ProveedorId!.Value.ToString(CultureInfo.InvariantCulture);

            foreach (SelectListItem opcion in modelo.Proveedores)
            {
                if (opcion.Value == idElegido)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TieneExtensionPdf(IFormFile archivo)
        {
            string extension = Path.GetExtension(archivo.FileName);

            return string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase);
        }
    }
}
