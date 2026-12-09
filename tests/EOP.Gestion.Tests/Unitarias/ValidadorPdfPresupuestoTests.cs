using System.Text;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

public class ValidadorPdfPresupuestoTests
{
    [Theory]
    [InlineData("Propuesta.pdf")]
    [InlineData("Propuesta.PDF")]
    [InlineData("Propuesta.Pdf")]
    public void PdfCorrecto_NoDevuelveError(string nombre)
    {
        using var contenido = new MemoryStream(PdfDePrueba.Crear());

        string? error = ValidadorPdfPresupuesto.ObtenerError(
            nombre, contenido);

        Assert.Null(error);
    }

    [Fact]
    public void SinArchivo_DevuelveError()
    {
        string? error = ValidadorPdfPresupuesto.ObtenerError(
            null, null);

        Assert.Equal("Seleccioná un archivo PDF.", error);
    }

    [Fact]
    public void ArchivoVacio_DevuelveError()
    {
        using var contenido = new MemoryStream();

        string? error = ValidadorPdfPresupuesto.ObtenerError(
            "Propuesta.pdf", contenido);

        Assert.Equal(
            "El archivo seleccionado está vacío.", error);
    }

    [Theory]
    [InlineData("Propuesta.docx")]
    [InlineData("Propuesta.xlsx")]
    [InlineData("Propuesta.txt")]
    [InlineData("Propuesta.jpg")]
    [InlineData("Propuesta")]
    public void ExtensionIncorrecta_DevuelveError(string nombre)
    {
        using var contenido = new MemoryStream(PdfDePrueba.Crear());

        string? error = ValidadorPdfPresupuesto.ObtenerError(
            nombre, contenido);

        Assert.Equal(
            "La propuesta comercial debe estar en formato PDF.",
            error);
    }

    [Fact]
    public void ArchivoRenombradoAPdf_DevuelveError()
    {
        byte[] bytes = Encoding.UTF8.GetBytes(
            "Este archivo es un texto, no un PDF.");

        using var contenido = new MemoryStream(bytes);

        string? error = ValidadorPdfPresupuesto.ObtenerError(
            "Propuesta.pdf", contenido);

        Assert.Equal(
            "El archivo seleccionado no tiene un formato PDF válido.",
            error);
    }

    [Fact]
    public void PdfSinMarcadorFinal_DevuelveError()
    {
        byte[] bytes = Encoding.ASCII.GetBytes(
            "%PDF-1.4\nDocumento incompleto");

        using var contenido = new MemoryStream(bytes);

        string? error = ValidadorPdfPresupuesto.ObtenerError(
            "Propuesta.pdf", contenido);

        Assert.Equal(
            "El archivo PDF está incompleto o tiene un formato incorrecto.",
            error);
    }

    [Fact]
    public void ValidarPdf_ConservaLaPosicionOriginal()
    {
        using var contenido = new MemoryStream(PdfDePrueba.Crear());

        contenido.Position = 3;

        string? error = ValidadorPdfPresupuesto.ObtenerError(
            "Propuesta.pdf", contenido);

        Assert.Null(error);
        Assert.Equal(3L, contenido.Position);
        Assert.True(contenido.CanRead);
    }

    [Fact]
    public void PdfConSaltosDeLineaAlFinal_EsAceptado()
    {
        byte[] bytes = PdfDePrueba.Crear()
            .Concat(Encoding.ASCII.GetBytes("\r\n"))
            .ToArray();

        using var contenido = new MemoryStream(bytes);

        Assert.Null(ValidadorPdfPresupuesto.ObtenerError(
            "Propuesta.pdf", contenido));
    }
}