using System.Globalization;
using System.Text;

namespace EOP.Gestion.Tests.Compartido;

internal static class PdfDePrueba
{
    public static byte[] Crear()
    {
        string[] objetos =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << >> /Contents 4 0 R >>",
            "<< /Length 0 >>\nstream\nendstream"
        ];

        var contenido = new StringBuilder("%PDF-1.4\n");
        var posiciones = new List<int>();

        for (int i = 0; i < objetos.Length; i++)
        {
            posiciones.Add(contenido.Length);

            contenido.Append($"{i + 1} 0 obj\n");
            contenido.Append(objetos[i]);
            contenido.Append("\nendobj\n");
        }

        int posicionXref = contenido.Length;

        contenido.Append("xref\n0 5\n");
        contenido.Append("0000000000 65535 f \n");

        foreach (int posicion in posiciones)
        {
            contenido.Append(posicion.ToString(
                "D10", CultureInfo.InvariantCulture));

            contenido.Append(" 00000 n \n");
        }

        contenido.Append("trailer\n<< /Size 5 /Root 1 0 R >>\n");
        contenido.Append($"startxref\n{posicionXref}\n%%EOF\n");

        return Encoding.ASCII.GetBytes(contenido.ToString());
    }
}