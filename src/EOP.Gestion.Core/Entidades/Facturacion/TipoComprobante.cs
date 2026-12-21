namespace EOP.Gestion.Core.Entidades.Facturacion
{
    // Los seis tipos de comprobante fijos definidos en RF-077.
    // Cada valor corresponde a su código de comprobante de DGI.
    public enum TipoComprobante
    {
        EFactura = 111,
        ETicket = 101,
        NotaCreditoEFactura = 112,
        NotaCreditoETicket = 102,
        NotaDebitoEFactura = 113,
        NotaDebitoETicket = 103
    }
}