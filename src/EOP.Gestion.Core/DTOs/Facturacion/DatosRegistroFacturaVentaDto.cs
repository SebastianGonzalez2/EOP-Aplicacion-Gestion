namespace EOP.Gestion.Core.DTOs.Facturacion
{
    public class DatosRegistroFacturaVentaDto
    {
        public int ProyectoId { get; set; }

        public string NombreProyecto { get; set; } = string.Empty;

        public int ClienteId { get; set; }

        public string NombreCliente { get; set; } = string.Empty;

        public string RutReceptor { get; set; } = string.Empty;
    }
}