using EOP.Gestion.Core.ServiciosDominio.Facturacion;

namespace EOP.Gestion.Tests.Unitarias;

public class GeneradorCodigoFacturaVentaTests
{
    [Theory]
    [InlineData(1, "FV-0001")]
    [InlineData(25, "FV-0025")]
    [InlineData(9999, "FV-9999")]
    [InlineData(10000, "FV-10000")]
    [InlineData(10001, "FV-10001")]
    public void Generar_DevuelveCodigoCorrecto(
        int correlativo, string esperado)
    {
        string codigo =
            GeneradorCodigoFacturaVenta.Generar(correlativo);

        Assert.Equal(esperado, codigo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Generar_ConCorrelativoInvalido_LanzaExcepcion(
        int correlativo)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            GeneradorCodigoFacturaVenta.Generar(correlativo));
    }
}