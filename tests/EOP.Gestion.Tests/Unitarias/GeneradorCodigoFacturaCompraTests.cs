using EOP.Gestion.Core.ServiciosDominio.Facturacion;

namespace EOP.Gestion.Tests.Unitarias;

public class GeneradorCodigoFacturaCompraTests
{
    [Theory]
    [InlineData(1, "FC-0001")]
    [InlineData(9999, "FC-9999")]
    [InlineData(10000, "FC-10000")]
    public void Generar_CompletaHastaCuatroCifrasYSigueDespuesDel9999(int correlativo, string esperado) =>
        Assert.Equal(esperado, GeneradorCodigoFacturaCompra.Generar(correlativo));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Generar_ConCorrelativoInvalido_LanzaExcepcion(int correlativo) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => GeneradorCodigoFacturaCompra.Generar(correlativo));
}
