using EOP.Gestion.WebApp.Servicios;
using Microsoft.Extensions.Configuration;

namespace EOP.Gestion.Tests.Unitarias;

public class DatosFiscalesEopTests
{
    [Theory]
    [InlineData("215521750017")]
    [InlineData("21.552175-0017")]
    public void RutValido_DevuelveRutNormalizado(string rut)
    {
        DatosFiscalesEop servicio = CrearServicio(rut);

        Assert.Equal(
            "215521750017",
            servicio.ObtenerRutNormalizado());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("123")]
    [InlineData("000000000000")]
    [InlineData("215521750018")]
    public void RutInvalidoONoConfigurado_DevuelveNull(string? rut)
    {
        DatosFiscalesEop servicio = CrearServicio(rut);

        Assert.Null(servicio.ObtenerRutNormalizado());
    }

    // Creamos una configuración temporal exclusivamente
    // para las pruebas, sin modificar appsettings.json.
    private static DatosFiscalesEop CrearServicio(string? rut)
    {
        IConfiguration configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Facturacion:RutEop"] = rut
                })
            .Build();

        return new DatosFiscalesEop(configuracion);
    }
}