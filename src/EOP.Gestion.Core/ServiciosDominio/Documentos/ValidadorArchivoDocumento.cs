namespace EOP.Gestion.Core.ServiciosDominio.Documentos;

// Reglas que tiene que cumplir un archivo para cargarlo como documento de un proyecto
// (US-033, RF-59): un formato admitido y hasta 100 MB.
public static class ValidadorArchivoDocumento
{
    public const long TamanioMaximoEnBytes = 100L * 1024 * 1024;

    // El nombre más largo que permite Windows, y lo que entra en la columna de la base.
    public const int LargoMaximoDelNombre = 255;

    public const string MensajeNombreDemasiadoLargo = "El nombre del archivo es demasiado largo. Usá hasta 255 caracteres.";

    public const string MensajeArchivoVacio = "El archivo seleccionado está vacío.";

    public const string MensajeTamanioExcedido = "El archivo supera el tamaño máximo de 100 MB.";

    public const string MensajeFormatoNoAdmitido =
        "El formato del archivo no está admitido. Usá PDF, DOC, DOCX, XLS, XLSX, PPT, PPTX, CSV, TXT, "
        + "JPG, JPEG, PNG, HEIC, TIF, TIFF, DWG o DXF.";

    public static readonly IReadOnlyList<string> ExtensionesAdmitidas =
    [
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".csv", ".txt",
        ".jpg", ".jpeg", ".png", ".heic", ".tif", ".tiff", ".dwg", ".dxf"
    ];

    // Devuelve el mensaje de error, o null si el archivo se puede cargar.
    public static string? ObtenerError(string nombreArchivo, long tamanioEnBytes)
    {
        // Lo que manda es la última extensión: "plano.pdf.exe" es un .exe.
        // Comparamos sin mirar mayúsculas, porque "FOTO.JPG" es tan válido como "foto.jpg".
        string extension = Path.GetExtension(nombreArchivo);

        if (!ExtensionesAdmitidas.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            return MensajeFormatoNoAdmitido;
        }

        if (nombreArchivo.Length > LargoMaximoDelNombre)
        {
            return MensajeNombreDemasiadoLargo;
        }

        if (tamanioEnBytes == 0)
        {
            return MensajeArchivoVacio;
        }

        if (tamanioEnBytes > TamanioMaximoEnBytes)
        {
            return MensajeTamanioExcedido;
        }

        return null;
    }
}
