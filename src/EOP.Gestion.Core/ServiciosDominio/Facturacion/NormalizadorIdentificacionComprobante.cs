using System.Text;

namespace EOP.Gestion.Core.ServiciosDominio.Facturacion;

public static class NormalizadorIdentificacionComprobante
{
    public static string Normalizar(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return string.Empty;
        }

        var resultado = new StringBuilder();

        foreach (char caracter in valor)
        {
            // Quitamos los separadores habituales para evitar
            // registrar el mismo comprobante con otro formato.
            if (char.IsWhiteSpace(caracter) ||
                caracter == '.' ||
                caracter == '-')
            {
                continue;
            }

            resultado.Append(caracter);
        }

        // Conservamos los ceros iniciales porque estos datos
        // identifican un comprobante, no son valores numéricos.
        return resultado.ToString().ToUpperInvariant();
    }
}