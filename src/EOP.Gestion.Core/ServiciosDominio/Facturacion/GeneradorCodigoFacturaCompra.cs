using System.Globalization;

namespace EOP.Gestion.Core.ServiciosDominio.Facturacion
{
    // Arma el código interno de las facturas de compra: FC-0001, FC-0002, ..., FC-9999, FC-10000.
    public static class GeneradorCodigoFacturaCompra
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

            // D4 completa con ceros hasta llegar a cuatro cifras.
            // Si el número ya tiene más, lo deja como está.
            string numeroFormateado = correlativo.ToString("D4", CultureInfo.InvariantCulture);

            return "FC-" + numeroFormateado;
        }
    }
}
