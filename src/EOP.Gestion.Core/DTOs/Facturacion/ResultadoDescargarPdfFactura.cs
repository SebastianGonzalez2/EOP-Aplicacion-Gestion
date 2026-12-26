using EOP.Gestion.Core.DTOs.Almacenamiento;

namespace EOP.Gestion.Core.DTOs.Facturacion
{
    public enum EstadoDescargarPdfFactura
    {
        Disponible,
        SinAutorizacion,

        // La factura no existe, está eliminada o es de otro proyecto. No distinguimos los casos a
        // propósito: así nadie puede averiguar qué facturas hay probando números en la URL.
        FacturaNoEncontrada,

        // Los datos de la factura están en la base, pero su PDF no está en el almacenamiento.
        ArchivoNoEncontrado,
        AlmacenamientoNoDisponible
    }

    // Lo que pasó al pedir el PDF original de una factura (RF-83).
    // La referencia al archivo no está acá: es un dato interno que no sale del caso de uso (RNF-5).
    public class ResultadoDescargarPdfFactura
    {
        public EstadoDescargarPdfFactura Estado { get; set; }

        // Solo con Disponible. El contenido se lee a medida que se manda y hay que cerrarlo al terminar.
        public ArchivoDescargado? Archivo { get; set; }

        // Solo con Disponible: el nombre que tenía el PDF cuando se subió.
        public string? NombreArchivo { get; set; }

        // Para los logs cuando falla el almacenamiento. No se le muestra al usuario.
        public string? TipoDeFalla { get; set; }
    }
}
