namespace EOP.Gestion.Core.DTOs.Facturacion
{
    public class ResultadoGuardarFacturaVenta
    {
        // Código interno generado si la factura quedó registrada.
        public string? Codigo { get; set; }

        // Errores de validación o guardado.
        public Dictionary<string, string> Errores { get; set; } = new();

        // Información técnica para registrar en los logs.
        // No se muestra directamente al usuario.
        public string? TipoDeFalla { get; set; }

        // Referencia del PDF que puede haber quedado sin asociar.
        // Permite identificarlo si es necesario revisarlo.
        public string? ReferenciaSinAsociar { get; set; }
    }
}