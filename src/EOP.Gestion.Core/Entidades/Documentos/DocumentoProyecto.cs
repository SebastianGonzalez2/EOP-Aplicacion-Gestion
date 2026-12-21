namespace EOP.Gestion.Core.Entidades.Documentos
{
    // Un archivo cargado en un proyecto (US-033, RF-59). Acá van solo sus datos: el archivo está en
    // el almacenamiento privado y lo encontramos con ReferenciaArchivo (RNF-6).
    public class DocumentoProyecto
    {
        public int Id { get; set; }

        // Cada documento pertenece a un único proyecto.
        public int ProyectoId { get; set; }

        public int TipoDocumentoId { get; set; }

        // El nombre que tenía el archivo en la computadora de quien lo subió, para poder mostrarlo.
        public string NombreArchivo { get; set; } = string.Empty;

        // Lo que devuelve IServicioAlmacenamiento al guardar. Es un dato interno: no es una URL y
        // no se le muestra al usuario (RNF-5).
        public string ReferenciaArchivo { get; set; } = string.Empty;

        public long TamanioEnBytes { get; set; }

        // Momento en que se subió, en UTC.
        public DateTime FechaSubida { get; set; }

        // El usuario que lo subió.
        public int SubidoPorId { get; set; }
    }
}
