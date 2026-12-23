using System.Globalization;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.ServiciosDominio.Facturacion;

namespace EOP.Gestion.Tests.Unitarias;

public class ValidadorDatosFacturaVentaTests
{
    [Theory]
    [InlineData(TipoComprobante.EFactura)]
    [InlineData(TipoComprobante.ETicket)]
    [InlineData(TipoComprobante.NotaCreditoEFactura)]
    [InlineData(TipoComprobante.NotaCreditoETicket)]
    [InlineData(TipoComprobante.NotaDebitoEFactura)]
    [InlineData(TipoComprobante.NotaDebitoETicket)]
    public void ComprobanteValido_NoDevuelveErrores(
        TipoComprobante tipo)
    {
        var errores = ValidadorDatosFacturaVenta.Validar(
            tipo,
            new DateOnly(2026, 12, 22),
            "A",
            "1234",
            1500m,
            Moneda.UYU);

        Assert.Empty(errores);
    }

    [Fact]
    public void CamposVacios_DevuelveTodosLosErrores()
    {
        var errores = ValidadorDatosFacturaVenta.Validar(
            null, null, null, null, null, null);

        Assert.Equal(6, errores.Count);
        Assert.Contains("TipoComprobante", errores.Keys);
        Assert.Contains("FechaEmision", errores.Keys);
        Assert.Contains("Serie", errores.Keys);
        Assert.Contains("NumeroReal", errores.Keys);
        Assert.Contains("Importe", errores.Keys);
        Assert.Contains("Moneda", errores.Keys);
    }

    [Fact]
    public void TipoInexistente_DevuelveError()
    {
        var errores = ValidadorDatosFacturaVenta.Validar(
            (TipoComprobante)999,
            new DateOnly(2026, 12, 22),
            "A",
            "1234",
            1500m,
            Moneda.UYU);

        Assert.Contains("TipoComprobante", errores.Keys);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1500")]
    [InlineData("0.00000000001")]
    [InlineData("1000000000000000000")]
    public void ImporteInvalido_DevuelveError(string valor)
    {
        decimal importe = decimal.Parse(
            valor, CultureInfo.InvariantCulture);

        var errores = ValidadorDatosFacturaVenta.Validar(
            TipoComprobante.EFactura,
            new DateOnly(2026, 12, 22),
            "A",
            "1234",
            importe,
            Moneda.UYU);

        Assert.Contains("Importe", errores.Keys);
    }

    [Theory]
    [InlineData("0.0000000001")]
    [InlineData("1500.25")]
    [InlineData("999999999999999999.9999999999")]
    public void ImporteValido_NoDevuelveErrores(string valor)
    {
        decimal importe = decimal.Parse(
            valor, CultureInfo.InvariantCulture);

        var errores = ValidadorDatosFacturaVenta.Validar(
            TipoComprobante.EFactura,
            new DateOnly(2026, 12, 22),
            "A",
            "1234",
            importe,
            Moneda.UYU);

        Assert.Empty(errores);
    }

    [Theory]
    [InlineData(Moneda.UYU)]
    [InlineData(Moneda.USD)]
    public void MonedaValida_NoDevuelveErrores(Moneda moneda)
    {
        var errores = ValidadorDatosFacturaVenta.Validar(
            TipoComprobante.EFactura,
            new DateOnly(2026, 12, 22),
            "A",
            "1234",
            1500m,
            moneda);

        Assert.Empty(errores);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    public void MonedaInvalida_DevuelveError(int moneda)
    {
        var errores = ValidadorDatosFacturaVenta.Validar(
            TipoComprobante.EFactura,
            new DateOnly(2026, 12, 22),
            "A",
            "1234",
            1500m,
            (Moneda)moneda);

        Assert.Contains("Moneda", errores.Keys);
    }

    [Theory]
    [InlineData("a-01", "A01")]
    [InlineData("12.345", "12345")]
    [InlineData("12 345", "12345")]
    [InlineData("001234", "001234")]
    [InlineData("  a.01-23  ", "A0123")]
    [InlineData("---", "")]
    [InlineData(" ", "")]
    [InlineData(null, "")]
    public void Identificacion_SeNormalizaCorrectamente(
        string? original,
        string esperado)
    {
        Assert.Equal(
            esperado,
            NormalizadorIdentificacionComprobante.Normalizar(original));
    }

    [Fact]
    public void IdentificadoresConSoloSeparadores_DevuelvenError()
    {
        var errores = ValidadorDatosFacturaVenta.Validar(
            TipoComprobante.EFactura,
            new DateOnly(2026, 12, 22),
            "---",
            "...",
            1500m,
            Moneda.UYU);

        Assert.Contains("Serie", errores.Keys);
        Assert.Contains("NumeroReal", errores.Keys);
    }

    [Fact]
    public void IdentificadoresDemasiadoLargos_DevuelvenError()
    {
        var errores = ValidadorDatosFacturaVenta.Validar(
            TipoComprobante.EFactura,
            new DateOnly(2026, 12, 22),
            new string('A', 201),
            new string('1', 201),
            1500m,
            Moneda.UYU);

        Assert.Contains("Serie", errores.Keys);
        Assert.Contains("NumeroReal", errores.Keys);
    }
}