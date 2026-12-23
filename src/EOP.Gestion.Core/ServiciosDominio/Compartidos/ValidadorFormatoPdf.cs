using System.Text;

namespace EOP.Gestion.Core.ServiciosDominio.Compartidos;

public static class ValidadorFormatoPdf
{
    public static string? ObtenerError(
        string? nombreArchivo,
        Stream? contenido,
        string mensajeExtensionIncorrecta =
            "El archivo debe estar en formato PDF.")
    {
        if (string.IsNullOrWhiteSpace(nombreArchivo) ||
            contenido == null)
        {
            return "Seleccioná un archivo PDF.";
        }

        if (!contenido.CanRead || !contenido.CanSeek)
        {
            return "No se pudo leer el archivo seleccionado.";
        }

        if (contenido.Length == 0)
        {
            return "El archivo seleccionado está vacío.";
        }

        string extension = Path.GetExtension(nombreArchivo);

        if (!string.Equals(
            extension, ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return mensajeExtensionIncorrecta;
        }

        long posicionOriginal = contenido.Position;

        try
        {
            contenido.Position = 0;

            // Un PDF comienza con la firma %PDF-.
            // Revisamos el contenido porque cambiarle la extensión
            // a otro archivo no lo convierte en un PDF.
            byte[] cabecera = new byte[5];

            int bytesLeidos = contenido.ReadAtLeast(
                cabecera, cabecera.Length, false);

            if (bytesLeidos != cabecera.Length)
            {
                return "El archivo seleccionado no tiene un formato PDF válido.";
            }

            string firma = Encoding.ASCII.GetString(cabecera);

            if (firma != "%PDF-")
            {
                return "El archivo seleccionado no tiene un formato PDF válido.";
            }

            if (!TieneMarcadorFinal(contenido))
            {
                return "El archivo PDF está incompleto o tiene un formato incorrecto.";
            }

            return null;
        }
        finally
        {
            // Dejamos el archivo en la posición en la que lo recibimos,
            // para que después pueda utilizarse al guardarlo.
            contenido.Position = posicionOriginal;
        }
    }

    private static bool TieneMarcadorFinal(Stream contenido)
    {
        long posicion = contenido.Length - 1;

        // Un PDF puede tener espacios o saltos de línea
        // después de su marcador de finalización.
        while (posicion >= 0)
        {
            contenido.Position = posicion;

            int caracter = contenido.ReadByte();

            if (caracter != 0 && caracter != 9 && caracter != 10
                && caracter != 12 && caracter != 13 && caracter != 32)
            {
                break;
            }

            posicion--;
        }

        if (posicion < 4)
        {
            return false;
        }

        contenido.Position = posicion - 4;

        byte[] marcador = new byte[5];

        int bytesLeidos = contenido.ReadAtLeast(
            marcador, marcador.Length, false);

        return bytesLeidos == marcador.Length &&
            Encoding.ASCII.GetString(marcador) == "%%EOF";
    }
}