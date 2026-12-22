using EOP.Gestion.Core.DTOs.Almacenamiento;

namespace EOP.Gestion.Core.DTOs.Documentos
{
    public enum EstadoDescargarDocumento
    {
        Disponible,
        SinAutorizacion,

        // El documento no existe o es de otro proyecto. No distinguimos los dos casos a propósito:
        // así nadie puede averiguar qué documentos hay probando números en la URL.
        DocumentoNoEncontrado,

        // Los datos del documento están en la base, pero su archivo no está en el almacenamiento.
        ArchivoNoEncontrado,
        AlmacenamientoNoDisponible,

        // Solo en la vista previa: el documento existe, pero su formato no es PDF, JPG/JPEG ni PNG.
        // Se puede descargar, pero no ver (RF-60).
        FormatoSinVistaPrevia
    }

    // Lo que pasó al pedir la descarga o la vista previa de un documento (US-034).
    // La referencia al archivo no está acá: es un dato interno que no sale del caso de uso (RNF-5).
    public class ResultadoDescargarDocumento
    {
        public EstadoDescargarDocumento Estado { get; set; }

        // Solo con Disponible. El contenido se lee a medida que se manda y hay que cerrarlo al terminar.
        public ArchivoDescargado? Archivo { get; set; }

        // Solo con Disponible: el nombre que tenía el archivo cuando se subió.
        public string? NombreArchivo { get; set; }

        // Solo con Disponible y en la vista previa: el tipo con el que se muestra el archivo, decidido
        // por su extensión. En la descarga queda en null y se usa el del archivo guardado.
        public string? TipoContenidoVistaPrevia { get; set; }

        // Para los logs cuando falla el almacenamiento. No se le muestra al usuario.
        public string? TipoDeFalla { get; set; }
    }
}
