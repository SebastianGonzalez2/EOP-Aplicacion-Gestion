namespace EOP.Gestion.Core.DTOs.Facturacion
{
    // Lo que pasó al intentar guardar una factura de compra (US-068).
    public class ResultadoGuardarFacturaCompra
    {
        // El código FC-#### asignado, o null si la factura no se guardó.
        public string? Codigo { get; set; }

        // Los motivos del rechazo, por campo. Queda vacío si la factura se guardó.
        public Dictionary<string, string> Errores { get; set; } = new();

        // Datos para los logs, no para mostrar (RNF-12). El tipo de la excepción, si hubo
        // una falla técnica del almacenamiento o de la base.
        public string? TipoDeFalla { get; set; }

        // La referencia del PDF subido que pudo quedar sin factura, para poder revisarlo.
        public string? ReferenciaSinAsociar { get; set; }
    }
}
