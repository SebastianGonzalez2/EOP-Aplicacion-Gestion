using System.Globalization;
using System.Numerics;

namespace EOP.Gestion.Core.Comun;

// S3-T37: un número guardado como fracción (numerador / denominador), sin perder ningún decimal.
//
// Por qué hace falta: un decimal de C# tiene unas 28 cifras. Una cantidad, un precio y una cotización
// con 10 decimales cada uno pueden dar un resultado con más cifras, y entonces C# lo redondea sin
// avisar. Ese redondeo, aunque es mínimo, puede mover un total justo en el medio centésimo: un total
// exacto de 0,00499… pasaba a 0,005 y se mostraba 0,01 en vez de 0,00. RF-29 pide no hacer redondeos
// intermedios.
//
// Se usa solo dentro de las cuentas. Al final se convierte a decimal, una única vez.
// BigInteger es un entero sin límite de tamaño y viene con .NET. No se usa float ni double.
public sealed record ImporteExacto
{
    public static readonly ImporteExacto Cero = new(0, 1);

    // El entero más grande que entra en un decimal.
    private static readonly BigInteger MayorEnteroDeUnDecimal = new(decimal.MaxValue);

    private const int MaximoDeDecimales = 28;

    private ImporteExacto(BigInteger numerador, BigInteger denominador)
    {
        // Simplificamos la fracción (2/4 pasa a 1/2) para que los números no crezcan de más.
        BigInteger divisor = BigInteger.GreatestCommonDivisor(numerador, denominador);

        Numerador = numerador / divisor;
        Denominador = denominador / divisor;
    }

    private BigInteger Numerador { get; }

    // Siempre es mayor que cero: el signo lo lleva el numerador.
    private BigInteger Denominador { get; }

    public bool EsCero
    {
        get { return Numerador.IsZero; }
    }

    public bool EsPositivo
    {
        get { return Numerador > 0; }
    }

    // Permite usar un decimal donde se espera un ImporteExacto: no se pierde nada al convertirlo.
    public static implicit operator ImporteExacto(decimal valor)
    {
        // Un decimal ya es un entero y una cantidad de decimales: 2,5 se guarda como 25 con 1 decimal.
        int[] partes = decimal.GetBits(valor);
        int cantidadDeDecimales = (partes[3] >> 16) & 0xFF;

        var entero = new BigInteger(new decimal(partes[0], partes[1], partes[2], valor < 0, 0));

        return new ImporteExacto(entero, BigInteger.Pow(10, cantidadDeDecimales));
    }

    public static ImporteExacto operator +(ImporteExacto a, ImporteExacto b)
    {
        return new ImporteExacto(
            a.Numerador * b.Denominador + b.Numerador * a.Denominador,
            a.Denominador * b.Denominador);
    }

    public static ImporteExacto operator *(ImporteExacto a, ImporteExacto b)
    {
        return new ImporteExacto(a.Numerador * b.Numerador, a.Denominador * b.Denominador);
    }

    public static ImporteExacto operator /(ImporteExacto a, ImporteExacto b)
    {
        if (b.EsCero)
        {
            throw new DivideByZeroException();
        }

        BigInteger numerador = a.Numerador * b.Denominador;
        BigInteger denominador = a.Denominador * b.Numerador;

        if (denominador < 0)
        {
            numerador = -numerador;
            denominador = -denominador;
        }

        return new ImporteExacto(numerador, denominador);
    }

    // Lo convierte a decimal con la mayor precisión posible. Devuelve null si ni siquiera entra la
    // parte entera.
    public decimal? ADecimal()
    {
        for (int cantidad = MaximoDeDecimales; cantidad >= 0; cantidad--)
        {
            BigInteger entero = RedondearAEntero(Numerador * BigInteger.Pow(10, cantidad), Denominador);

            if (BigInteger.Abs(entero) <= MayorEnteroDeUnDecimal)
            {
                int[] partes = decimal.GetBits((decimal)entero);

                return new decimal(partes[0], partes[1], partes[2], entero < 0, (byte)cantidad);
            }
        }

        return null;
    }

    // Redondeo matemático habitual (RF-29): con 5 o más en la cifra siguiente se sube, y en los
    // negativos es igual pero hacia el otro lado (−0,005 pasa a −0,01).
    //
    // S3-T37 (tercera auditoría): nunca reduce la escala perdiendo decimales significativos. Si el
    // número redondeado a la cantidad pedida solo entra quitando ceros finales (sin alterar su valor),
    // se quitan esos ceros; si perdería precisión (por ejemplo 10^27 + 0,01 con 2 decimales),
    // devuelve null para no entregar un importe alterado como si fuera exacto.
    public decimal? Redondear(int decimales)
    {
        if (decimales < 0 || decimales > MaximoDeDecimales)
        {
            throw new ArgumentOutOfRangeException(nameof(decimales));
        }

        BigInteger entero = RedondearAEntero(Numerador * BigInteger.Pow(10, decimales), Denominador);
        int escala = decimales;

        // Solo reducimos la escala si se quitan ceros al final: el valor numérico no cambia.
        while (BigInteger.Abs(entero) > MayorEnteroDeUnDecimal && escala > 0 && entero % 10 == 0)
        {
            entero = entero / 10;
            escala = escala - 1;
        }

        if (BigInteger.Abs(entero) > MayorEnteroDeUnDecimal)
        {
            return null;
        }

        int[] partes = decimal.GetBits((decimal)entero);

        return new decimal(partes[0], partes[1], partes[2], entero < 0, (byte)escala);
    }

    // Formatea el importe redondeado a exactamente «decimales» cifras decimales, con separador de
    // miles según la cultura indicada, sin pasar por decimal. Sirve para mostrar totales exactos
    // incluso cuando superan lo que un decimal puede representar con dos decimales (por ejemplo
    // 10^27 + 0,01).
    public string FormatearRedondeado(int decimales, CultureInfo cultura)
    {
        if (decimales < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(decimales));
        }

        BigInteger factor = BigInteger.Pow(10, decimales);
        BigInteger escalado = RedondearAEntero(Numerador * factor, Denominador);

        string signo = string.Empty;
        if (escalado < 0)
        {
            signo = cultura.NumberFormat.NegativeSign;
        }

        BigInteger absoluto = BigInteger.Abs(escalado);

        if (decimales == 0)
        {
            return signo + absoluto.ToString("N0", cultura);
        }

        BigInteger parteEntera = BigInteger.DivRem(absoluto, factor, out BigInteger parteDecimal);
        string textoEntero = parteEntera.ToString("N0", cultura);
        string textoDecimal = parteDecimal.ToString(CultureInfo.InvariantCulture).PadLeft(decimales, '0');

        return signo + textoEntero + cultura.NumberFormat.NumberDecimalSeparator + textoDecimal;
    }

    // Formatea el importe con hasta «maximoDecimales» cifras decimales, sin separador de miles y
    // sin ceros sobrantes al final (equivale a "0.##########", pero sin pérdida silenciosa al pasar
    // por decimal).
    public string FormatearHastaDecimales(int maximoDecimales, CultureInfo cultura)
    {
        if (maximoDecimales < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximoDecimales));
        }

        BigInteger factor = BigInteger.Pow(10, maximoDecimales);
        BigInteger escalado = RedondearAEntero(Numerador * factor, Denominador);

        string signo = string.Empty;
        if (escalado < 0)
        {
            signo = cultura.NumberFormat.NegativeSign;
        }

        BigInteger absoluto = BigInteger.Abs(escalado);

        if (maximoDecimales == 0)
        {
            return signo + absoluto.ToString(CultureInfo.InvariantCulture);
        }

        BigInteger parteEntera = BigInteger.DivRem(absoluto, factor, out BigInteger parteDecimal);
        string textoEntero = parteEntera.ToString(CultureInfo.InvariantCulture);

        if (parteDecimal.IsZero)
        {
            return signo + textoEntero;
        }

        string textoDecimal = parteDecimal
            .ToString(CultureInfo.InvariantCulture)
            .PadLeft(maximoDecimales, '0')
            .TrimEnd('0');

        return signo + textoEntero + cultura.NumberFormat.NumberDecimalSeparator + textoDecimal;
    }

    // Construye un ImporteExacto directamente desde un número escrito en formato invariante o JSON
    // (por ejemplo "40.00000000000000000000000000001" o "4.0697e1"), sin pasar por decimal.
    // Devuelve null si el texto no es un número válido o tiene un exponente desmedido.
    public static ImporteExacto? IntentarDesdeTextoNumero(string? textoCrudo, int limiteExponente = 1000)
    {
        if (!IntentarDescomponerNumero(textoCrudo, out bool negativo, out BigInteger mantisa, out int exponente))
        {
            return null;
        }

        if (mantisa.IsZero)
        {
            return Cero;
        }

        if (exponente < -limiteExponente || exponente > limiteExponente)
        {
            return null;
        }

        BigInteger numerador = mantisa;
        if (negativo)
        {
            numerador = -numerador;
        }

        if (exponente >= 0)
        {
            return new ImporteExacto(numerador * BigInteger.Pow(10, exponente), BigInteger.One);
        }

        return new ImporteExacto(numerador, BigInteger.Pow(10, -exponente));
    }

    // Comprueba si el número escrito en «textoCrudo» (formato JSON / invariante) tiene exactamente el
    // mismo valor matemático que «valorDecimal», sin redondeos ni truncamientos silenciosos.
    public static bool CoincideExactamenteConDecimal(string? textoCrudo, decimal valorDecimal)
    {
        if (!IntentarDescomponerNumero(textoCrudo, out bool negativoTexto, out BigInteger mantisaTexto, out int exponenteTexto))
        {
            return false;
        }

        if (mantisaTexto.IsZero)
        {
            return valorDecimal == 0m;
        }

        if (valorDecimal == 0m)
        {
            return false;
        }

        int[] partes = decimal.GetBits(valorDecimal);
        int decimales = (partes[3] >> 16) & 0xFF;
        bool negativoDecimal = valorDecimal < 0;
        var mantisaDecimal = new BigInteger(new decimal(partes[0], partes[1], partes[2], false, 0));
        int exponenteDecimal = -decimales;

        while (mantisaDecimal % 10 == 0)
        {
            mantisaDecimal = mantisaDecimal / 10;
            exponenteDecimal = exponenteDecimal + 1;
        }

        return negativoTexto == negativoDecimal
            && mantisaTexto == mantisaDecimal
            && exponenteTexto == exponenteDecimal;
    }

    // Descompone un número JSON / invariante en su forma canónica: signo, mantisa entera sin ceros
    // finales y exponente en base 10. Por ejemplo, "40.00" queda (false, 4, 1).
    private static bool IntentarDescomponerNumero(
        string? textoCrudo,
        out bool negativo,
        out BigInteger mantisa,
        out int exponente)
    {
        negativo = false;
        mantisa = BigInteger.Zero;
        exponente = 0;

        if (string.IsNullOrWhiteSpace(textoCrudo))
        {
            return false;
        }

        string texto = textoCrudo.Trim();
        int indice = 0;

        if (texto[0] == '-')
        {
            negativo = true;
            indice = 1;
        }
        else if (texto[0] == '+')
        {
            indice = 1;
        }

        if (indice >= texto.Length)
        {
            return false;
        }

        int indiceExponente = texto.IndexOfAny(['e', 'E'], indice);
        string parteMantisa;
        int exponenteExplicito = 0;

        if (indiceExponente >= 0)
        {
            parteMantisa = texto.Substring(indice, indiceExponente - indice);
            string textoExponente = texto.Substring(indiceExponente + 1);

            if (!int.TryParse(
                textoExponente,
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out exponenteExplicito))
            {
                return false;
            }
        }
        else
        {
            parteMantisa = texto.Substring(indice);
        }

        if (parteMantisa.Length == 0)
        {
            return false;
        }

        string parteEntera;
        string parteFraccionaria = string.Empty;
        int indicePunto = parteMantisa.IndexOf('.');

        if (indicePunto >= 0)
        {
            parteEntera = parteMantisa.Substring(0, indicePunto);
            parteFraccionaria = parteMantisa.Substring(indicePunto + 1);

            if (parteFraccionaria.IndexOf('.') >= 0)
            {
                return false;
            }
        }
        else
        {
            parteEntera = parteMantisa;
        }

        if (parteEntera.Length == 0 && parteFraccionaria.Length == 0)
        {
            return false;
        }

        string digitos = parteEntera + parteFraccionaria;

        foreach (char caracter in digitos)
        {
            if (caracter < '0' || caracter > '9')
            {
                return false;
            }
        }

        string sinCerosIniciales = digitos.TrimStart('0');

        if (sinCerosIniciales.Length == 0)
        {
            negativo = false;
            mantisa = BigInteger.Zero;
            exponente = 0;
            return true;
        }

        string canonica = sinCerosIniciales.TrimEnd('0');
        int cerosFinalesQuitados = sinCerosIniciales.Length - canonica.Length;

        long exponenteCalculado = (long)exponenteExplicito - parteFraccionaria.Length + cerosFinalesQuitados;

        if (exponenteCalculado < int.MinValue || exponenteCalculado > int.MaxValue)
        {
            return false;
        }

        mantisa = BigInteger.Parse(canonica, CultureInfo.InvariantCulture);
        exponente = (int)exponenteCalculado;
        return true;
    }

    private static BigInteger RedondearAEntero(BigInteger numerador, BigInteger denominador)
    {
        // Sumar medio y quedarse con la parte entera es lo mismo que redondear.
        BigInteger sinSigno = (BigInteger.Abs(numerador) * 2 + denominador) / (denominador * 2);

        if (numerador < 0)
        {
            return -sinSigno;
        }

        return sinSigno;
    }
}
