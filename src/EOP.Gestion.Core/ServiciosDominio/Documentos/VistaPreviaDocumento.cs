namespace EOP.Gestion.Core.ServiciosDominio.Documentos;

// Regla de la vista previa de documentos (US-034, RF-60): solo se pueden ver en el navegador los PDF,
// JPG/JPEG y PNG. Los demás formatos admitidos se descargan, sin visor ni conversión.
//
// La regla vive acá, en un solo lugar, para que la pantalla (que decide si ofrece el botón «Ver») y el
// servidor (que decide si lo permite) usen exactamente la misma lista. Ocultar el botón no alcanza (RNF-4).
public static class VistaPreviaDocumento
{
    public static readonly IReadOnlyList<string> ExtensionesConVistaPrevia = [".pdf", ".jpg", ".jpeg", ".png"];

    // Lo que manda es la última extensión, sin mirar mayúsculas: "plano.pdf.exe" no se puede ver
    // y "FOTO.JPG" sí.
    public static bool SePuedePrevisualizar(string nombreArchivo)
    {
        string extension = Path.GetExtension(nombreArchivo);

        return ExtensionesConVistaPrevia.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    // El tipo con el que el navegador va a mostrar el archivo. Lo sacamos de la extensión, igual que al
    // guardar, y no de lo que diga el almacenamiento: así un archivo nunca se muestra como una página
    // (por ejemplo "text/html"). Solo se llama con un nombre que ya pasó por SePuedePrevisualizar.
    public static string ObtenerTipoContenido(string nombreArchivo)
    {
        return TipoContenidoDocumento.Obtener(nombreArchivo);
    }
}
