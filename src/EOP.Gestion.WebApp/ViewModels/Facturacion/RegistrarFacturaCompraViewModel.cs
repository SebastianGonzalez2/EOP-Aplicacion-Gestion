using System.ComponentModel.DataAnnotations;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.ViewModels.Facturacion
{
    // S5-T14 (US-068): formulario de registro manual de una factura de compra.
    public class RegistrarFacturaCompraViewModel
    {
        // Estos datos los obtiene el servidor.
        // No permitimos que el usuario los cambie desde el formulario.

        [BindNever]
        public int ProyectoId { get; set; }

        [BindNever]
        public string NombreProyecto { get; set; } = string.Empty;

        // En una compra, EOP es quien recibe el comprobante.
        [BindNever]
        public string NombreReceptor { get; set; } = "EOP";

        [BindNever]
        public string RutReceptor { get; set; } = string.Empty;

        // Datos que elige o ingresa manualmente el usuario.

        [Display(Name = "Proveedor")]
        [Required(ErrorMessage = "Seleccioná un proveedor.")]
        public int? ProveedorId { get; set; }

        [Display(Name = "Tipo de comprobante")]
        [Required(ErrorMessage = "Seleccioná un tipo de comprobante.")]
        public TipoComprobante? TipoComprobante { get; set; }

        [Display(Name = "PDF original")]
        [Required(ErrorMessage = "Seleccioná el PDF original.")]
        public IFormFile? PdfOriginal { get; set; }

        [Display(Name = "Fecha de emisión")]
        [Required(ErrorMessage = "Ingresá la fecha de emisión.")]
        public DateOnly? FechaEmision { get; set; }

        [Display(Name = "Serie")]
        [Required(ErrorMessage = "Ingresá la serie.")]
        [StringLength(200, ErrorMessage = "La serie no puede superar los 200 caracteres.")]
        public string? Serie { get; set; }

        [Display(Name = "Número real del comprobante")]
        [Required(ErrorMessage = "Ingresá el número del comprobante.")]
        [StringLength(200, ErrorMessage = "El número no puede superar los 200 caracteres.")]
        public string? NumeroReal { get; set; }

        // Llega como texto para que no dependa del idioma del servidor (igual que en la venta).
        [Display(Name = "Importe")]
        [Required(ErrorMessage = "Ingresá el importe.")]
        public string? Importe { get; set; }

        [Display(Name = "Moneda")]
        [Required(ErrorMessage = "Seleccioná una moneda.")]
        public Moneda? Moneda { get; set; }

        // Los proveedores registrados los prepara el servidor.
        [BindNever]
        [ValidateNever]
        public List<SelectListItem> Proveedores { get; set; } = new();
    }
}
