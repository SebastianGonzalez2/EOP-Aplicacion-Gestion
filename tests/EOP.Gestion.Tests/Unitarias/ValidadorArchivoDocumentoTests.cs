using EOP.Gestion.Core.ServiciosDominio.Documentos;

namespace EOP.Gestion.Tests.Unitarias;

// S5-T05: formatos y tamaño de un documento de proyecto (US-033, RF-59).
public class ValidadorArchivoDocumentoTests
{
    private const long Maximo = 100 * 1024 * 1024;

    [Theory]
    [InlineData("pdf")]
    [InlineData("doc")]
    [InlineData("docx")]
    [InlineData("xls")]
    [InlineData("xlsx")]
    [InlineData("ppt")]
    [InlineData("pptx")]
    [InlineData("csv")]
    [InlineData("txt")]
    [InlineData("jpg")]
    [InlineData("jpeg")]
    [InlineData("png")]
    [InlineData("heic")]
    [InlineData("tif")]
    [InlineData("tiff")]
    [InlineData("dwg")]
    [InlineData("dxf")]
    public void ObtenerError_FormatoAdmitido_EnMinusculasOMayusculas(string extension)
    {
        Assert.Null(ValidadorArchivoDocumento.ObtenerError("archivo." + extension, 1));
        Assert.Null(ValidadorArchivoDocumento.ObtenerError("ARCHIVO." + extension.ToUpperInvariant(), 1));
    }

    [Theory]
    [InlineData("programa.exe")]
    [InlineData("comprimido.zip")]
    [InlineData("pagina.html")]
    [InlineData("plano.pdf.exe")]
    [InlineData("plano.pdfx")]
    [InlineData("plano.pdf ")]
    [InlineData("sin_extension")]
    [InlineData("pdf")]
    [InlineData("")]
    public void ObtenerError_FormatoNoAdmitido(string nombre) =>
        Assert.Equal(ValidadorArchivoDocumento.MensajeFormatoNoAdmitido, ValidadorArchivoDocumento.ObtenerError(nombre, 1));

    [Theory]
    [InlineData(255, null)]
    [InlineData(256, ValidadorArchivoDocumento.MensajeNombreDemasiadoLargo)]
    public void ObtenerError_SegunElLargoDelNombre(int largo, string? esperado) =>
        Assert.Equal(esperado, ValidadorArchivoDocumento.ObtenerError(".pdf".PadLeft(largo, 'a'), 1));

    [Theory]
    [InlineData(0, ValidadorArchivoDocumento.MensajeArchivoVacio)]
    [InlineData(1, null)]
    [InlineData(Maximo - 1, null)]
    [InlineData(Maximo, null)]
    [InlineData(Maximo + 1, ValidadorArchivoDocumento.MensajeTamanioExcedido)]
    public void ObtenerError_SegunElTamanio(long tamanio, string? esperado) =>
        Assert.Equal(esperado, ValidadorArchivoDocumento.ObtenerError("plano.pdf", tamanio));
}
