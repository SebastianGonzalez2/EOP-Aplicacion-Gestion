using EOP.Gestion.Core.ServiciosDominio.Documentos;

namespace EOP.Gestion.Core.DTOs.Documentos
{
    // Una fila del listado de documentos de un proyecto (US-034, RF-60).
    // Solo lleva lo que se muestra: la referencia al archivo en el almacenamiento es un dato
    // interno que no sale de la consulta (RNF-5).
    public class DocumentoListadoDto
    {
        public int Id { get; set; }

        public string NombreArchivo { get; set; } = string.Empty;

        public string NombreTipoDocumento { get; set; } = string.Empty;

        // En UTC, como se guarda. Convertirla a hora de Uruguay es cosa de la pantalla.
        public DateTime FechaSubida { get; set; }

        public string NombreUsuarioQueSubio { get; set; } = string.Empty;

        public long TamanioEnBytes { get; set; }

        // La pantalla ofrece «Ver» solo si el formato tiene vista previa (RF-60). Se calcula con el nombre,
        // así que no hace falta guardarlo. El servidor lo vuelve a controlar al pedir la vista previa.
        public bool SePuedePrevisualizar
        {
            get { return VistaPreviaDocumento.SePuedePrevisualizar(NombreArchivo); }
        }
    }
}
