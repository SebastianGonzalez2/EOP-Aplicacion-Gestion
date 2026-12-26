using System.ComponentModel.DataAnnotations;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EOP.Gestion.WebApp.ViewModels.Facturacion
{
    public class RegistrarFacturaVentaViewModel
    {
        // Estos datos los obtiene el servidor.
        // No permitimos que el usuario los cambie desde el formulario.

        // Estos datos los obtiene el servidor.
        // No permitimos que el usuario los cambie desde el formulario.

        [BindNever]
        [ValidateNever]
        public int ProyectoId { get; set; }

        [BindNever]
        [ValidateNever]
        public int ClienteId { get; set; }

        [BindNever]
        [ValidateNever]
        public string NombreProyecto { get; set; } = string.Empty;

        [BindNever]
        [ValidateNever]
        public string NombreCliente { get; set; } = string.Empty;

        [BindNever]
        [ValidateNever]
        public string NombreEmisor { get; set; } = "EOP";

        [BindNever]
        [ValidateNever]
        public string RutEmisor { get; set; } = string.Empty;

        [BindNever]
        [ValidateNever]
        public string RutReceptor { get; set; } = string.Empty;

        // Datos que debe ingresar manualmente el usuario.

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
        public string? Serie { get; set; }

        [Display(Name = "Número real del comprobante")]
        [Required(ErrorMessage = "Ingresá el número del comprobante.")]
        public string? NumeroReal { get; set; }

        // El importe llega como texto y lo convertimos en el Controller. Si fuera decimal,
        // ASP.NET Core lo leería según el idioma del servidor y "1500.50" podría terminar
        // guardado como 150050.
        [Display(Name = "Importe")]
        [Required(ErrorMessage = "Ingresá el importe.")]
        public string? Importe { get; set; }

        // Lo usan las facturas de venta y también las de compra.
        public const string MensajeImporteNoValido =
            "Ingresá un importe válido. Usá coma o punto solo para los decimales (hasta 10), sin separador de miles.";

        [Display(Name = "Moneda")]
        [Required(ErrorMessage = "Seleccioná una moneda.")]
        public Moneda? Moneda { get; set; }

        // Las opciones disponibles las prepara el servidor.
        [BindNever]
        [ValidateNever]
        public List<SelectListItem> TiposComprobante { get; set; } = new();
    }
}