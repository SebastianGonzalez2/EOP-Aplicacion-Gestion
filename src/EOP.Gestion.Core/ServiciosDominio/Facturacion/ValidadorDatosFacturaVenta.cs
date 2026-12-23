using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;

namespace EOP.Gestion.Core.ServiciosDominio.Facturacion
{
    public static class ValidadorDatosFacturaVenta
    {
        // Límites técnicos establecidos en FacturaVentaConfiguracion.
        public const int LargoMaximoIdentificador = 200;

        public const int CantidadMaximaDeDecimales = 10;

        public const decimal ImporteMaximo =
            999999999999999999.9999999999m;

        public static Dictionary<string, string> Validar(
            TipoComprobante? tipoComprobante,
            DateOnly? fechaEmision,
            string? serie,
            string? numeroReal,
            decimal? importe,
            Moneda? moneda)
        {
            var errores = new Dictionary<string, string>();

            // Solo se permiten los seis tipos definidos en el enum.
            if (!tipoComprobante.HasValue)
            {
                errores.Add(
                    "TipoComprobante",
                    "Seleccioná un tipo de comprobante.");
            }
            else if (!Enum.IsDefined(tipoComprobante.Value))
            {
                errores.Add(
                    "TipoComprobante",
                    "El tipo de comprobante seleccionado no es válido.");
            }

            if (!fechaEmision.HasValue)
            {
                errores.Add(
                    "FechaEmision",
                    "Ingresá la fecha de emisión.");
            }

            // Normalizamos antes de validar para evitar diferencias
            // de formato y valores que solo contienen separadores.
            string serieNormalizada =
                NormalizadorIdentificacionComprobante.Normalizar(serie);

            string numeroRealNormalizado =
                NormalizadorIdentificacionComprobante.Normalizar(numeroReal);

            if (serieNormalizada.Length == 0)
            {
                errores.Add("Serie", "Ingresá la serie.");
            }
            else if (serieNormalizada.Length > LargoMaximoIdentificador)
            {
                errores.Add(
                    "Serie",
                    "La serie no puede superar los 200 caracteres.");
            }

            if (numeroRealNormalizado.Length == 0)
            {
                errores.Add(
                    "NumeroReal",
                    "Ingresá el número del comprobante.");
            }
            else if (numeroRealNormalizado.Length > LargoMaximoIdentificador)
            {
                errores.Add(
                    "NumeroReal",
                    "El número no puede superar los 200 caracteres.");
            }

            // Incluso las notas de crédito deben registrar
            // su importe original como un valor positivo.
            if (!importe.HasValue)
            {
                errores.Add("Importe", "Ingresá el importe.");
            }
            else if (importe.Value <= 0)
            {
                errores.Add(
                    "Importe",
                    "El importe debe ser mayor que cero.");
            }
            else if (importe.Value > ImporteMaximo)
            {
                errores.Add(
                    "Importe",
                    "El importe admite hasta 18 dígitos enteros.");
            }
            else if (Math.Round(
                importe.Value,
                CantidadMaximaDeDecimales) != importe.Value)
            {
                // Evitamos que SQL Server redondee el importe original.
                errores.Add(
                    "Importe",
                    "El importe admite hasta 10 decimales.");
            }

            if (!moneda.HasValue)
            {
                errores.Add("Moneda", "Seleccioná una moneda.");
            }
            else if (moneda.Value != Moneda.UYU &&
                     moneda.Value != Moneda.USD)
            {
                errores.Add(
                    "Moneda",
                    "La moneda debe ser UYU o USD.");
            }

            return errores;
        }
    }
}