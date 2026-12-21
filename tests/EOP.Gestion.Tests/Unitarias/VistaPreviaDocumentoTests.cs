using EOP.Gestion.Core.DTOs.Documentos;
using EOP.Gestion.Core.ServiciosDominio.Documentos;

namespace EOP.Gestion.Tests.Unitarias;

// S5-T09: qué formatos de documento se pueden ver en el navegador (US-034, RF-60).
public class VistaPreviaDocumentoTests
{
    [Theory]
    [InlineData("contrato.pdf", "application/pdf")]
    [InlineData("foto.jpg", "image/jpeg")]
    [InlineData("foto.jpeg", "image/jpeg")]
    [InlineData("captura.png", "image/png")]
    // Las mayúsculas no cambian el formato.
    [InlineData("CONTRATO.PDF", "application/pdf")]
    [InlineData("Foto.JpG", "image/jpeg")]
    [InlineData("plano.v2.final.PNG", "image/png")]
    public void PdfJpgJpegYPng_SePuedenPrevisualizar(string nombre, string tipoEsperado)
    {
        Assert.True(VistaPreviaDocumento.SePuedePrevisualizar(nombre));
        Assert.Equal(tipoEsperado, VistaPreviaDocumento.ObtenerTipoContenido(nombre));
    }

    [Theory]
    [InlineData("contrato.doc")]
    [InlineData("contrato.docx")]
    [InlineData("costos.xls")]
    [InlineData("costos.xlsx")]
    [InlineData("presentacion.ppt")]
    [InlineData("presentacion.pptx")]
    [InlineData("datos.csv")]
    [InlineData("notas.txt")]
    [InlineData("foto.heic")]
    [InlineData("escaneo.tif")]
    [InlineData("escaneo.tiff")]
    [InlineData("plano.dwg")]
    [InlineData("plano.dxf")]
    public void LosDemasFormatosAdmitidos_SoloSeDescargan(string nombre)
    {
        Assert.False(VistaPreviaDocumento.SePuedePrevisualizar(nombre));
    }

    [Theory]
    // Lo que manda es la última extensión, no un «.pdf» escondido en el medio del nombre.
    [InlineData("plano.pdf.exe")]
    [InlineData("foto.png.html")]
    [InlineData("pdf")]
    [InlineData(".pdfx")]
    [InlineData("sin-extension")]
    [InlineData("")]
    public void UnNombreSinExtensionPrevisualizable_NoSePuedePrevisualizar(string nombre)
    {
        Assert.False(VistaPreviaDocumento.SePuedePrevisualizar(nombre));
    }

    [Fact]
    public void ElTipoDeLaVistaPreviaNuncaEsUnaPaginaWeb()
    {
        foreach (string extension in VistaPreviaDocumento.ExtensionesConVistaPrevia)
        {
            string tipo = VistaPreviaDocumento.ObtenerTipoContenido("archivo" + extension);

            Assert.Matches("^(application/pdf|image/(jpeg|png))$", tipo);
        }
    }

    [Fact]
    public void TodaVistaPreviaEsUnFormatoAdmitidoParaCargar()
    {
        Assert.All(VistaPreviaDocumento.ExtensionesConVistaPrevia,
            extension => Assert.Contains(extension, ValidadorArchivoDocumento.ExtensionesAdmitidas));
    }

    [Theory]
    [InlineData("contrato.pdf", true)]
    [InlineData("plano.dwg", false)]
    public void ElListadoSabeCuandoOfrecerVer(string nombre, bool seOfrece)
    {
        var fila = new DocumentoListadoDto { NombreArchivo = nombre };

        Assert.Equal(seOfrece, fila.SePuedePrevisualizar);
    }
}
