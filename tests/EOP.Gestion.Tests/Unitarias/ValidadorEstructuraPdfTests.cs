using System.Text;
using EOP.Gestion.Infrastructure.Almacenamiento;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

public class ValidadorEstructuraPdfTests
{
    [Fact]
    public void PdfReal_EsAceptado()
    {
        using var contenido = new MemoryStream(PdfDePrueba.Crear());

        Assert.Null(ValidadorEstructuraPdf.ObtenerError(contenido));
    }

    [Fact]
    public void PdfFalsoConCabeceraYMarcadorFinal_EsRechazado()
    {
        byte[] bytes = Encoding.ASCII.GetBytes(
            "%PDF-1.4\nEste documento es falso.\n%%EOF");

        using var contenido = new MemoryStream(bytes);

        Assert.NotNull(
            ValidadorEstructuraPdf.ObtenerError(contenido));
    }

    [Fact]
    public void ValidarPdf_ConservaLaPosicionOriginal()
    {
        using var contenido = new MemoryStream(PdfDePrueba.Crear());

        contenido.Position = 3;

        Assert.Null(ValidadorEstructuraPdf.ObtenerError(contenido));

        Assert.Equal(3L, contenido.Position);
    }
}