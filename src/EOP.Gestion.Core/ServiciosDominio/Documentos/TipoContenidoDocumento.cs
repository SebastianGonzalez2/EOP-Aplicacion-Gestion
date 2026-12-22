namespace EOP.Gestion.Core.ServiciosDominio.Documentos;

// El tipo de contenido (MIME) con el que se guarda cada formato admitido (US-033, RF-59).
//
// Lo decidimos nosotros por la extensión y no usamos el que manda el navegador, porque ese dato se
// puede falsificar: alguien podría subir "plano.pdf" diciendo que es "text/html" y, al abrirlo, el
// navegador lo ejecutaría como una página.
public static class TipoContenidoDocumento
{
    private static readonly Dictionary<string, string> TiposPorExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".csv"] = "text/csv",
        [".txt"] = "text/plain",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".heic"] = "image/heic",
        [".tif"] = "image/tiff",
        [".tiff"] = "image/tiff",
        [".dwg"] = "image/vnd.dwg",
        [".dxf"] = "image/vnd.dxf"
    };

    // El archivo ya tiene que haber pasado por ValidadorArchivoDocumento.
    public static string Obtener(string nombreArchivo)
    {
        return TiposPorExtension[Path.GetExtension(nombreArchivo)];
    }
}
