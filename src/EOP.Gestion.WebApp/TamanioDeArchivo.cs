using System.Globalization;

namespace EOP.Gestion.WebApp
{
    // Convierte el tamaño de un archivo, en bytes, en un texto fácil de leer: «850 KB», «1,5 MB».
    public static class TamanioDeArchivo
    {
        private const double BytesPorKilobyte = 1024;
        private const double BytesPorMegabyte = 1024 * 1024;

        public static string Formatear(long tamanioEnBytes)
        {
            if (tamanioEnBytes < BytesPorKilobyte)
            {
                return tamanioEnBytes + " B";
            }

            if (tamanioEnBytes < BytesPorMegabyte)
            {
                return RedondearConUnDecimal(tamanioEnBytes / BytesPorKilobyte) + " KB";
            }

            return RedondearConUnDecimal(tamanioEnBytes / BytesPorMegabyte) + " MB";
        }

        // Un decimal solo si hace falta, y con coma como se escribe en Uruguay. Lo armamos con la
        // cultura invariable para que el resultado no dependa de cómo esté configurado el servidor.
        private static string RedondearConUnDecimal(double valor)
        {
            string texto = valor.ToString("0.#", CultureInfo.InvariantCulture);

            return texto.Replace('.', ',');
        }
    }
}
