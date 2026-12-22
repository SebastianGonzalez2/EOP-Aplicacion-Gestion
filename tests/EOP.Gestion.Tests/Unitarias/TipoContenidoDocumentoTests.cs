using EOP.Gestion.Core.ServiciosDominio.Documentos;

namespace EOP.Gestion.Tests.Unitarias;

// S5-T06: tipo de contenido con el que se guarda cada documento (US-033).
public class TipoContenidoDocumentoTests
{
    public static TheoryData<string> Extensiones => new(ValidadorArchivoDocumento.ExtensionesAdmitidas);

    [Theory]
    [MemberData(nameof(Extensiones))]
    public void Obtener_TodoFormatoAdmitidoTieneSuTipo(string extension)
    {
        string tipo = TipoContenidoDocumento.Obtener("archivo" + extension);

        Assert.Matches("^(application|image|text)/[a-z0-9.-]+$", tipo);
        Assert.NotEqual("text/html", tipo);
        Assert.Equal(tipo, TipoContenidoDocumento.Obtener("ARCHIVO" + extension.ToUpperInvariant()));
    }
}
