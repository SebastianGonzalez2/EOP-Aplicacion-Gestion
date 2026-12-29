namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

// S6-T02 (US-004, RF-07): reglas compartidas para el audio del relevamiento.
// Centralizamos los formatos admitidos por RF-07 y el límite técnico de 25 MB de la API de
// transcripción de OpenAI, para reutilizarlos desde la grabación, la carga y la transcripción.
public static class ReglasAudioRelevamiento
{
    public const int TamanioMaximoEnMegabytes = 25;

    // 25 MB en bytes (26.214.400 bytes), alineado con el tope de la API de transcripción de OpenAI.
    public const long TamanioMaximoEnBytes = TamanioMaximoEnMegabytes * 1024L * 1024L;

    // Formatos de audio establecidos por RF-07 y US-004.
    public static readonly IReadOnlyList<string> ExtensionesAdmitidas =
    [
        ".mp3",
        ".m4a",
        ".wav",
        ".webm"
    ];

    public static bool EsExtensionAdmitida(string? nombreArchivo)
    {
        if (string.IsNullOrWhiteSpace(nombreArchivo))
        {
            return false;
        }

        // Comprobamos solo la última extensión y sin distinguir mayúsculas, para que
        // «AUDIO.M4A» sea válido y «audio.mp3.exe» se rechace.
        string extension = Path.GetExtension(nombreArchivo);

        if (string.IsNullOrWhiteSpace(extension))
        {
            return false;
        }

        return ExtensionesAdmitidas.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }
}
