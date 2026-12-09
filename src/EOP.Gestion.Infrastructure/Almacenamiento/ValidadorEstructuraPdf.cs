using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace EOP.Gestion.Infrastructure.Almacenamiento;

public static class ValidadorEstructuraPdf
{
    public static string? ObtenerError(Stream contenido)
    {
        long posicionOriginal = contenido.Position;

        try
        {
            contenido.Position = 0;

            // No alcanza con comprobar la cabecera y el final.
            // Intentamos abrir el documento para verificar
            // que tenga una estructura PDF que se pueda interpretar.
            using PdfDocument documento = PdfReader.Open(
                contenido, PdfDocumentOpenMode.Import);

            if (documento.PageCount == 0)
            {
                return "El archivo PDF no contiene páginas.";
            }

            return null;
        }
        catch (Exception excepcion) when (
            excepcion is PdfReaderException
                or InvalidOperationException
                or IOException
                or ArgumentException
                or FormatException
                or NotSupportedException
                or OverflowException)
        {
            return "No se pudo abrir el documento. Seleccioná un PDF válido que se pueda leer.";
        }
        catch (Exception excepcion) when (
            excepcion.GetType() == typeof(Exception)
            && excepcion.Message.StartsWith(
                "The StartXRef table could not be found",
                StringComparison.Ordinal))
        {
            // PDFsharp 6.2.4 lanza una excepción genérica
            // cuando no encuentra la tabla de referencias del PDF.
            return "No se pudo abrir el documento. Seleccioná un PDF válido que se pueda leer.";
        }
        finally
        {
            if (contenido.CanSeek)
            {
                contenido.Position = posicionOriginal;
            }
        }
    }
}