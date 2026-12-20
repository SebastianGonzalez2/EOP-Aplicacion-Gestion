using System.Globalization;

namespace EOP.Gestion.Core.ServiciosDominio.Facturacion
{
    public static class GeneradorCodigoFacturaVenta
    {
        public const int CorrelativoMinimo = 1;

        public static string Generar(int correlativo)
        {
            if (correlativo < CorrelativoMinimo)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(correlativo),
                    "El correlativo debe ser mayor a cero.");
            }

            // D4 completa con ceros hasta tener al menos cuatro cifras.
            // Si supera las cuatro cifras, conserva el número completo.
            string numeroFormateado = correlativo.ToString(
                "D4", CultureInfo.InvariantCulture);

            return "FV-" + numeroFormateado;
        }
    }
}