using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T15 (US-016, RF-44): sustitución y vigencia de la propuesta comercial en PDF.
public class VigenciaPdfComercialTests
{
    private static readonly DateTime Confirmacion = new(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Publicacion = new(2026, 11, 30);
    private static readonly DateTime PrimeraCarga = new(2026, 12, 1, 15, 30, 0, DateTimeKind.Utc);
    private static readonly DateTime SegundaCarga = new(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);

    private static Presupuesto CrearConfirmado()
    {
        var presupuesto = new Presupuesto { NombreProyecto = "Proyecto" };
        presupuesto.ConfirmarDatosEconomicos(6200m, 155m, 40m, Publicacion, Confirmacion);
        return presupuesto;
    }

    private static Presupuesto CrearConPdf()
    {
        Presupuesto presupuesto = CrearConfirmado();
        presupuesto.AsociarPdfComercial("propuestas-comerciales/uno.pdf", "Pres. 20261130 - Proyecto.pdf", PrimeraCarga);
        return presupuesto;
    }

    [Fact]
    public void SinPdf_NoHayVigenciaNiDesactualizacion()
    {
        Presupuesto presupuesto = CrearConfirmado();

        presupuesto.MarcarPdfComercialDesactualizado();

        Assert.False(presupuesto.TienePdfComercial);
        Assert.False(presupuesto.PdfComercialVigente);
        Assert.False(presupuesto.PdfComercialDesactualizado);
    }

    [Fact]
    public void PdfCargado_EsVigente()
    {
        Presupuesto presupuesto = CrearConPdf();

        Assert.True(presupuesto.PdfComercialVigente);
        Assert.False(presupuesto.PdfComercialDesactualizado);
        Assert.Equal(PrimeraCarga, presupuesto.FechaCargaPdfComercial);
    }

    [Fact]
    public void SinPdf_NoHayFechaDeCarga()
    {
        Presupuesto presupuesto = CrearConfirmado();

        Assert.Null(presupuesto.FechaCargaPdfComercial);
    }

    [Fact]
    public void ModificacionesGuardadas_DejanElPdfDesactualizadoPeroAsociado()
    {
        Presupuesto presupuesto = CrearConPdf();

        presupuesto.MarcarPdfComercialDesactualizado();

        Assert.True(presupuesto.PdfComercialDesactualizado);
        Assert.False(presupuesto.PdfComercialVigente);
        Assert.True(presupuesto.TienePdfComercial);
        Assert.Equal("propuestas-comerciales/uno.pdf", presupuesto.ReferenciaPdfComercial);
    }

    [Fact]
    public void Sustituir_ReemplazaElPdfAnteriorYRestableceLaVigencia()
    {
        Presupuesto presupuesto = CrearConPdf();
        presupuesto.MarcarPdfComercialDesactualizado();

        presupuesto.AsociarPdfComercial("propuestas-comerciales/dos.pdf", "Pres. 20261130 - Proyecto.pdf", SegundaCarga);

        Assert.Equal("propuestas-comerciales/dos.pdf", presupuesto.ReferenciaPdfComercial);
        Assert.True(presupuesto.PdfComercialVigente);
        // La fecha de carga pasa a ser la del PDF nuevo (RF-34).
        Assert.Equal(SegundaCarga, presupuesto.FechaCargaPdfComercial);
    }

    [Fact]
    public void ConfirmarNuevamenteConOtrosValores_DejaElPdfDesactualizado()
    {
        Presupuesto presupuesto = CrearConPdf();

        presupuesto.ConfirmarDatosEconomicos(6700m, 167.5m, 40m, Publicacion, Confirmacion.AddHours(1));

        Assert.True(presupuesto.PdfComercialDesactualizado);
    }

    [Theory]
    [InlineData("cotizacion")]
    [InlineData("fechaCotizacion")]
    public void ConfirmarNuevamenteConOtraCotizacion_DejaElPdfDesactualizado(string cambio)
    {
        Presupuesto presupuesto = CrearConPdf();
        decimal cotizacion = 40m;
        DateOnly fechaCotizacion = Publicacion;

        if (cambio == "cotizacion")
        {
            cotizacion = 41m;
        }
        else
        {
            fechaCotizacion = Publicacion.AddDays(1);
        }

        presupuesto.ConfirmarDatosEconomicos(6200m, 155m, cotizacion, fechaCotizacion, Confirmacion.AddHours(1));

        Assert.True(presupuesto.PdfComercialDesactualizado);
    }

    [Fact]
    public void ConfirmarNuevamenteConLosMismosValores_NoAlteraLaVigencia()
    {
        Presupuesto presupuesto = CrearConPdf();

        presupuesto.ConfirmarDatosEconomicos(6200m, 155m, 40m, Publicacion, Confirmacion.AddHours(1));

        Assert.True(presupuesto.PdfComercialVigente);
    }

    [Fact]
    public void ConfirmarNuevamente_NoRecuperaLaVigenciaDeUnPdfDesactualizado()
    {
        Presupuesto presupuesto = CrearConPdf();
        presupuesto.MarcarPdfComercialDesactualizado();

        presupuesto.ConfirmarDatosEconomicos(6200m, 155m, 40m, Publicacion, Confirmacion.AddHours(1));

        Assert.True(presupuesto.PdfComercialDesactualizado);
        Assert.False(presupuesto.PdfComercialVigente);
    }

    [Fact]
    public void PrimeraConfirmacion_NoMarcaNada()
    {
        var presupuesto = new Presupuesto { NombreProyecto = "Proyecto" };

        presupuesto.ConfirmarDatosEconomicos(6200m, 155m, 40m, Publicacion, Confirmacion);

        Assert.False(presupuesto.PdfComercialDesactualizado);
    }

    // RF-44: Pres. AAAAMMDD - Nombre del Proyecto.pdf, con la fecha de creación en hora de Uruguay
    // y sin sufijos de versión, también cuando el PDF se sustituye.
    [Theory]
    [InlineData(2026, 11, 30, 12, "Proyecto Confirmación", "Pres. 20261130 - Proyecto Confirmación.pdf")]
    [InlineData(2026, 12, 1, 1, "Obra Norte", "Pres. 20261130 - Obra Norte.pdf")] // 01:00 UTC es el día anterior en Uruguay
    [InlineData(2026, 11, 30, 12, "Obra: 50/50?", "Pres. 20261130 - Obra_ 50_50_.pdf")]
    public void NombreDelPdf_SigueLaNomenclaturaDeRF44(
        int anio, int mes, int dia, int hora, string nombreProyecto, string nombreEsperado)
    {
        var presupuesto = new Presupuesto
        {
            NombreProyecto = nombreProyecto,
            FechaCreacion = new DateTime(anio, mes, dia, hora, 0, 0, DateTimeKind.Utc)
        };

        Assert.Equal(nombreEsperado, GuardarPdfComercialPresupuesto.GenerarNombreArchivo(presupuesto));
    }
}
