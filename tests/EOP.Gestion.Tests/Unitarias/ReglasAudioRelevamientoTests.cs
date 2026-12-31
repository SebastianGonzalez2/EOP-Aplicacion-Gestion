using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

public class ReglasAudioRelevamientoTests
{
    [Fact]
    public void TamanioMaximo_EsDe25Megabytes()
    {
        Assert.Equal(25, ReglasAudioRelevamiento.TamanioMaximoEnMegabytes);
        Assert.Equal(25L * 1024 * 1024, ReglasAudioRelevamiento.TamanioMaximoEnBytes);
    }

    [Fact]
    public void ExtensionesAdmitidas_CoincidenConRf07()
    {
        Assert.Equal(4, ReglasAudioRelevamiento.ExtensionesAdmitidas.Count);
        Assert.Contains(".mp3", ReglasAudioRelevamiento.ExtensionesAdmitidas);
        Assert.Contains(".m4a", ReglasAudioRelevamiento.ExtensionesAdmitidas);
        Assert.Contains(".wav", ReglasAudioRelevamiento.ExtensionesAdmitidas);
        Assert.Contains(".webm", ReglasAudioRelevamiento.ExtensionesAdmitidas);
    }

    [Theory]
    [InlineData("relevamiento.mp3")]
    [InlineData("relevamiento.m4a")]
    [InlineData("relevamiento.wav")]
    [InlineData("relevamiento.webm")]
    [InlineData("AUDIO_VISITA.M4A")]
    [InlineData("Grabacion.WEBM")]
    public void EsExtensionAdmitida_AceptaFormatosDeRf07SinDistinguirMayusculas(string nombreArchivo)
    {
        Assert.True(ReglasAudioRelevamiento.EsExtensionAdmitida(nombreArchivo));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sin-extension")]
    [InlineData("nota.ogg")]
    [InlineData("nota.aac")]
    [InlineData("propuesta.pdf")]
    [InlineData("audio.mp3.exe")]
    public void EsExtensionAdmitida_RechazaFormatosNoAdmitidos(string? nombreArchivo)
    {
        Assert.False(ReglasAudioRelevamiento.EsExtensionAdmitida(nombreArchivo));
    }
}
