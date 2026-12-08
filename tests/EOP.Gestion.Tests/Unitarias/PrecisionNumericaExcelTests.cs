using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T10: Excel conserva 15 cifras significativas; estas reglas deciden qué se exporta exacto.
public class PrecisionNumericaExcelTests
{
    [Theory]
    [InlineData("0", 0)]
    [InlineData("1500", 2)]
    [InlineData("1500.00", 2)]
    [InlineData("12.50", 3)]
    [InlineData("0.0015", 2)]
    [InlineData("-40.25", 4)]
    [InlineData("123456789012345", 15)]
    [InlineData("1234567890123.45", 15)]
    [InlineData("1234567890123.456", 16)]
    [InlineData("50.0000000000000001", 18)]
    public void ContarCifrasSignificativas(string valor, int esperado)
    {
        Assert.Equal(esperado, PrecisionNumericaExcel.ContarCifrasSignificativas(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData("3", 0)]
    [InlineData("12.50", 1)]
    [InlineData("4307.875", 3)]
    [InlineData("0.123456789", 9)]
    public void ContarDecimales(string valor, int esperado)
    {
        Assert.Equal(esperado, PrecisionNumericaExcel.ContarDecimales(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData("1234567890123.45", true, true)]
    [InlineData("1234567890123.456", false, true)]
    [InlineData("6046.181251234567891", false, true)]
    [InlineData("12345678901234.56", false, false)]
    public void EntraExactoYHastaElCentesimo(string valor, bool exacto, bool hastaCentesimo)
    {
        decimal numero = decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(exacto, PrecisionNumericaExcel.EntraExacto(numero));
        Assert.Equal(hastaCentesimo, PrecisionNumericaExcel.EntraHastaElCentesimo(numero));
    }
}
