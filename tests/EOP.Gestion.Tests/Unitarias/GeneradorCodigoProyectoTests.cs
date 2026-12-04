using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T03: formato del código interno PRO-AAAAMMDD-NOMBRE DEL PROYECTO-#### (RF-48) y estado inicial.
public class GeneradorCodigoProyectoTests
{
    private static readonly DateTime Fecha = new(2026, 12, 7, 15, 30, 0);

    [Fact]
    public void ProyectoNuevo_QuedaPendienteDeInicio()
    {
        Assert.Equal(EstadoProyecto.PendienteDeInicio, new Proyecto().Estado);
    }

    [Theory]
    [InlineData(1, "0001")]
    [InlineData(42, "0042")]
    [InlineData(9999, "9999")]
    public void Generar_ArmaElCodigoConFechaNombreYCorrelativoDeCuatroCifras(int correlativo, string esperado)
    {
        string codigo = GeneradorCodigoProyecto.Generar(Fecha, "Instalación solar", correlativo);

        Assert.Equal($"PRO-20261207-INSTALACIÓN SOLAR-{esperado}", codigo);
    }

    [Fact]
    public void Generar_ElNombreVaEnMayusculasYSinEspaciosSobrantes()
    {
        string codigo = GeneradorCodigoProyecto.Generar(Fecha, "  año    ñandú  ", 1);

        Assert.Equal("PRO-20261207-AÑO ÑANDÚ-0001", codigo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Generar_ConNombreEnBlanco_LanzaExcepcion(string nombre)
    {
        Assert.Throws<ArgumentException>(() => GeneradorCodigoProyecto.Generar(Fecha, nombre, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10000)]
    public void Generar_ConCorrelativoFueraDeCuatroCifras_LanzaExcepcion(int correlativo)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GeneradorCodigoProyecto.Generar(Fecha, "Obra", correlativo));
    }

    [Theory]
    [InlineData(7, 3, 0, "20261207")]  // 00:00 en Uruguay: primer instante del día
    [InlineData(7, 2, 59, "20261206")] // 23:59 en Uruguay: todavía es el día anterior
    public void GenerarDesdeFechaUtc_UsaElDiaDeUruguay(int dia, int hora, int minuto, string fechaEsperada)
    {
        var fechaUtc = new DateTime(2026, 12, dia, hora, minuto, 0, DateTimeKind.Utc);

        string codigo = GeneradorCodigoProyecto.GenerarDesdeFechaUtc(fechaUtc, "Obra", 1);

        Assert.Equal($"PRO-{fechaEsperada}-OBRA-0001", codigo);
    }
}
