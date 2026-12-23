using System.ComponentModel.DataAnnotations;

namespace EOP.Gestion.Core.Entidades.Facturacion
{
    // Los seis tipos de comprobante fijos definidos en RF-077.
    // Cada valor corresponde a su código de comprobante de DGI.
    public enum TipoComprobante
    {
        [Display(Name = "e-Factura (111)")]
        EFactura = 111,
        [Display(Name = "e-Ticket (101)")]
        ETicket = 101,
        [Display(Name = "Nota de crédito de e-Factura (112)")]
        NotaCreditoEFactura = 112,
        [Display(Name = "Nota de crédito de e-Ticket (102)")]
        NotaCreditoETicket = 102,
        [Display(Name = "Nota de débito de e-Factura (113)")]
        NotaDebitoEFactura = 113,
        [Display(Name = "Nota de débito de e-Ticket (103)")]
        NotaDebitoETicket = 103
    }
}