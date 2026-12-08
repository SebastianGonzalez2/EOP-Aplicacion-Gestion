using System.Globalization;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

// S4-T10: Excel guarda los números como double y solo conserva 15 cifras significativas.
// Un decimal de C# tiene hasta 28, así que antes de exportar hay que comprobar que cada importe
// entre en Excel sin cambiar. Si no se comprobara, Excel redondearía en silencio y la planilla
// podría mostrar un importe distinto al del sistema.
public static class PrecisionNumericaExcel
{
    public const int CifrasSignificativasDeExcel = 15;

    // Cuenta las cifras que importan: sin ceros a la izquierda ni ceros finales.
    // Ejemplos: 1500 → 2 (1 y 5), 0,0015 → 2, 12,50 → 3, 0 → 0.
    public static int ContarCifrasSignificativas(decimal valor)
    {
        string texto = Math.Abs(valor).ToString(CultureInfo.InvariantCulture);

        bool tieneDecimales = texto.Contains('.');
        if (tieneDecimales)
        {
            // Los ceros al final de la parte decimal no cambian el valor (12,50 = 12,5).
            texto = texto.TrimEnd('0').TrimEnd('.');
        }

        string digitos = texto.Replace(".", string.Empty).TrimStart('0');

        // Si no quedó parte decimal, los ceros finales de la parte entera tampoco son cifras
        // significativas (1500 se guarda igual que 15 × 100).
        if (!texto.Contains('.'))
        {
            digitos = digitos.TrimEnd('0');
        }

        return digitos.Length;
    }

    // true si Excel puede guardar el número tal cual, sin redondearlo.
    public static bool EntraExacto(decimal valor)
    {
        return ContarCifrasSignificativas(valor) <= CifrasSignificativasDeExcel;
    }

    // Para los importes calculados (subtotales, sumas, margen): alcanza con que entren exactos
    // hasta el centésimo, que es lo que importa para la plata. Si tienen más decimales que eso,
    // Excel puede recortar las últimas cifras, y por eso la planilla lo avisa.
    public static bool EntraHastaElCentesimo(decimal valor)
    {
        decimal redondeado = Math.Round(valor, 2, MidpointRounding.AwayFromZero);

        return EntraExacto(redondeado);
    }

    // Cuántos decimales tiene el número escrito sin ceros finales (12,50 → 1; 3 → 0).
    // Sirve para mostrar en Excel exactamente los decimales que tiene el valor, ni más ni menos.
    public static int ContarDecimales(decimal valor)
    {
        string texto = Math.Abs(valor).ToString(CultureInfo.InvariantCulture);

        int posicionDelPunto = texto.IndexOf('.');
        if (posicionDelPunto < 0)
        {
            return 0;
        }

        string parteDecimal = texto.Substring(posicionDelPunto + 1).TrimEnd('0');

        return parteDecimal.Length;
    }
}
