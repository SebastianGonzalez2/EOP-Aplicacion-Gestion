using EOP.Gestion.WebApp;

namespace EOP.Gestion.Tests.Unitarias;

// S5-T07: el tamaño que se muestra en el listado de documentos (US-034, RF-60).
public class TamanioDeArchivoTests
{
    [Theory]
    [InlineData(1, "1 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1,5 KB")]
    [InlineData(870 * 1024, "870 KB")]
    [InlineData(1024 * 1024, "1 MB")]
    [InlineData(1024 * 1024 * 3 / 2, "1,5 MB")]
    [InlineData(100L * 1024 * 1024, "100 MB")]
    public void Formatear_UsaLaUnidadQueCorresponde(long bytes, string esperado)
    {
        Assert.Equal(esperado, TamanioDeArchivo.Formatear(bytes));
    }
}
