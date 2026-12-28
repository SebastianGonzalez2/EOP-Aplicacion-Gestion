using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Proveedores;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proveedores;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.Interfaces.Proveedores;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

// S5-T15 (US-068): reglas propias de la compra. Las de los datos del comprobante, que son
// las mismas que en la venta, están en ValidadorDatosFacturaVentaTests.
public class ValidarFacturaCompraTests
{
    internal const int ProveedorId = 7;
    private const string RutEop = "214873040018";
    private const string RutProveedor = "215521750017";

    private readonly FacturasFalsas _facturas = new();
    private readonly ProveedoresFalsos _proveedores = new() { Rut = RutProveedor };
    private readonly EstructuraFalsa _estructura = new();

    private Task<Dictionary<string, string>> ValidarAsync(
        int? proveedorId = ProveedorId,
        decimal? importe = 1500m,
        Moneda? moneda = Moneda.UYU,
        string? rutReceptor = RutEop,
        string nombrePdf = "compra.pdf") =>
        new ValidarFacturaCompra(_facturas, _proveedores, _estructura).EjecutarAsync(
            proveedorId, TipoComprobante.EFactura, new DateOnly(2026, 12, 22), " a-01 ", "00.12-3",
            importe, moneda, rutReceptor, nombrePdf, new MemoryStream(PdfDePrueba.Crear()));

    [Fact]
    public async Task DatosValidos_NoDevuelveErroresYConsultaLaClaveNormalizada()
    {
        _proveedores.Rut = "21.552.175-0017";

        Assert.Empty(await ValidarAsync());
        Assert.Equal((RutProveedor, TipoComprobante.EFactura, "A01", "00123"), _facturas.ClaveConsultada);
    }

    [Fact]
    public async Task ComprobanteActivoExistente_SeRechaza()
    {
        _facturas.Existe = true;

        var error = Assert.Single(await ValidarAsync());

        Assert.Equal("NumeroReal", error.Key);
        Assert.Equal(ValidarFacturaCompra.MensajeDuplicado, error.Value);
    }

    [Theory]
    [InlineData(null, RutProveedor, "Seleccioná un proveedor.")]
    [InlineData(ProveedorId, null, "El proveedor seleccionado no existe.")]
    [InlineData(ProveedorId, "215521750018", "El RUT del proveedor seleccionado no es válido.")]
    public async Task ProveedorInvalido_SeRechaza(int? proveedorId, string? rutGuardado, string mensaje)
    {
        _proveedores.Rut = rutGuardado;

        Assert.Equal(mensaje, (await ValidarAsync(proveedorId))["ProveedorId"]);
        Assert.Null(_facturas.ClaveConsultada);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ImporteNoPositivo_SeRechazaSinConsultarDuplicados(int importe)
    {
        Assert.Equal("Importe", Assert.Single(await ValidarAsync(importe: importe)).Key);
        Assert.Null(_facturas.ClaveConsultada);
    }

    [Theory]
    [InlineData(null)]
    [InlineData((Moneda)3)]
    public async Task MonedaAusenteODistintaDeUyuYUsd_SeRechaza(Moneda? moneda) =>
        Assert.Equal("Moneda", Assert.Single(await ValidarAsync(moneda: moneda)).Key);

    [Theory]
    [InlineData("")]
    [InlineData("214873040019")]
    public async Task RutDeEopInvalido_SeRechaza(string rut) =>
        Assert.Equal("RutReceptor", Assert.Single(await ValidarAsync(rutReceptor: rut)).Key);

    [Fact]
    public async Task PdfQueNoSePuedeAbrir_SeRechaza()
    {
        _estructura.Error = "PDF dañado";

        Assert.Equal("PDF dañado", (await ValidarAsync())["PdfOriginal"]);
    }

    [Theory]
    [InlineData(250, true)]
    [InlineData(251, false)]
    public async Task NombreDelPdf_TieneUnLargoMaximo(int largo, bool valido)
    {
        string nombre = @"C:\facturas\" + new string('a', largo - 4) + ".pdf";

        Assert.Equal(!valido, (await ValidarAsync(nombrePdf: nombre)).ContainsKey("PdfOriginal"));
    }

    internal sealed class FacturasFalsas : IRepositorioFacturasCompra
    {
        public bool Existe { get; set; }
        public int SiguienteCorrelativo { get; set; } = 1;
        public bool OtroLlegoPrimero { get; set; }
        public Exception? FallaAlNumerar { get; set; }
        public Exception? FallaAlAgregar { get; set; }
        public bool GuardaAntesDeFallar { get; set; }
        public Exception? FallaAlComprobar { get; set; }
        public List<FacturaCompra> Agregadas { get; } = [];
        public (string, TipoComprobante, string, string)? ClaveConsultada { get; private set; }

        public Task<bool> ExisteComprobanteActivoAsync(
            string rutEmisor, TipoComprobante tipoComprobante, string serie, string numeroReal,
            CancellationToken cancellationToken = default)
        {
            ClaveConsultada = (rutEmisor, tipoComprobante, serie, numeroReal);
            return Task.FromResult(Existe);
        }

        public Task<int> ObtenerSiguienteCorrelativoAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return FallaAlNumerar != null
                ? Task.FromException<int>(FallaAlNumerar)
                : Task.FromResult(SiguienteCorrelativo++);
        }

        public Task<bool> ExisteCorrelativoAsync(int numeroCorrelativo, CancellationToken cancellationToken = default) =>
            FallaAlComprobar != null
                ? Task.FromException<bool>(FallaAlComprobar)
                : Task.FromResult(Agregadas.Any(f => f.NumeroCorrelativo == numeroCorrelativo));

        public Task<FacturaCompra?> ObtenerActivaDelProyectoAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("El registro no consulta facturas guardadas.");

        public Task<bool> AgregarAsync(FacturaCompra factura, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!OtroLlegoPrimero && (FallaAlAgregar == null || GuardaAntesDeFallar))
            {
                Agregadas.Add(factura);
            }

            if (FallaAlAgregar != null)
            {
                return Task.FromException<bool>(FallaAlAgregar);
            }

            return Task.FromResult(!OtroLlegoPrimero);
        }
    }

    internal sealed class ProveedoresFalsos : IRepositorioProveedores
    {
        public string? Rut { get; set; }

        public Task<string?> ObtenerRutPorIdAsync(int proveedorId, CancellationToken cancellationToken = default) =>
            Task.FromResult(proveedorId == ProveedorId ? Rut : null);

        public Task<bool> ExistePorIdAsync(int proveedorId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> ExistePorNombreNormalizadoAsync(string nombreNormalizado, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> ExistePorRutAsync(string rutNormalizado, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ResultadoAgregarProveedor> AgregarAsync(Proveedor proveedor, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    internal sealed class EstructuraFalsa : IValidadorEstructuraPdf
    {
        public string? Error { get; set; }

        public string? ObtenerError(Stream contenido) => Error;
    }
}
