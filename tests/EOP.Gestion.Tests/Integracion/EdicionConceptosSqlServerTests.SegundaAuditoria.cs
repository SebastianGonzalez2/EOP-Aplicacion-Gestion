using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// Regresión de la segunda auditoría de S3-T37, con SQL Server y SqlClient de verdad: totales y cotizaciones
// que la base no puede guardar exactos, y redondeo del margen.
public partial class EdicionConceptosSqlServerTests
{
    // ----- Hallazgo 1: totales que no se pueden guardar -----

    // El escenario de Codex: 10^12 × 10^15 con 10 % de margen = 1,1 × 10^27.
    [FactConSqlServer]
    public async Task TotalQueNoSePuedeGuardar_AvisaEnElResumenNoConfirmaYSePuedeCorregir()
    {
        await PonerPrecioDeCatalogoAsync(_referenciaBId, Billon, Moneda.UYU);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await EliminarAsync(navegador, _andamioId);
        await AgregarAsync(navegador, DatosDeMaterial("1000000000000000"));

        string resumen = await LeerResumenAsync(navegador);
        Assert.Contains("1.100.000.000.000.000.000.000.002.200,00", resumen);
        AssertNoSePuedeConfirmar(resumen, ValidadorConfirmacionPresupuesto.MensajeTotalesNoGuardables);

        // Un envío a mano tampoco confirma, y no es un error inesperado: conserva lo pendiente.
        await EnviarConfirmacionAsync(navegador, resumen);
        string vuelta = await LeerResumenAsync(navegador);
        Assert.DoesNotContain("error inesperado", vuelta);
        Assert.Contains(ValidadorConfirmacionPresupuesto.MensajeTotalesNoGuardables, vuelta);
        Assert.Equal((null, false), await LeerConfirmacionAsync());
        Assert.Equal(4, (await LeerFilasAsync()).Count);
        Assert.Contains("data-cambios-pendientes=\"true\"", await LeerPantallaAsync(navegador));

        // El borrador sí se guarda y se recupera en otra sesión.
        await GuardarAsync(navegador);
        ConceptoPresupuesto fila = (await LeerFilasAsync()).Single(f => f.MaterialProveedorId == _referenciaBId);
        Assert.Equal((1_000_000_000_000_000m, Billon), (fila.Cantidad, fila.PrecioUnitario));
        var otraSesion = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        AssertNoSePuedeConfirmar(await LeerResumenAsync(otraSesion), ValidadorConfirmacionPresupuesto.MensajeTotalesNoGuardables);

        // Se corrige y se confirma: 25 × 40 + 1000 + 10 × 10^12 = base; más 10 %.
        await EditarAsync(navegador, fila.Id, new() { ["Edicion.Cantidad"] = "10" });
        AssertSePuedeConfirmar(await LeerResumenAsync(navegador));
        await ConfirmarAsync(navegador);
        Assert.Equal((11_000_000_002_200m, false), await LeerConfirmacionAsync());
    }

    // El mayor total que se puede guardar y el primero que no. Lo que el resumen ofrece confirmar se guarda
    // exacto. (Con datos válidos no se llega a un negativo así de grande: la cantidad es siempre positiva.)
    [TheoryConSqlServer]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TotalEnElLimite_SoloSeConfirmaSiSeGuardaExacto(bool pasadoPorUnCentesimo)
    {
        // La parte grande sale de un material y el resto, de la mano de obra (admite hasta 18 cifras enteras).
        decimal limite = ValidadorConfirmacionPresupuesto.MayorTotalGuardable;
        decimal total = limite + (pasadoPorUnCentesimo ? 0.01m : 0m);
        decimal grande = 792_281_625_142m;
        decimal resto = pasadoPorUnCentesimo ? 643_375_935_439_503.36m : 643_375_935_439_503.35m;
        await SoloDejarAsync(cantidad: grande, precio: 1_000_000_000_000_000m, resto, porcentaje: 0m, Moneda.UYU);
        PublicarSolo(1m);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        string resumen = await LeerResumenAsync(navegador);
        await EnviarConfirmacionAsync(navegador, resumen);

        if (pasadoPorUnCentesimo)
        {
            AssertNoSePuedeConfirmar(resumen, ValidadorConfirmacionPresupuesto.MensajeTotalesNoGuardables);
            Assert.Null((await LeerPresupuestoAsync()).TotalUYUConfirmado);
            return;
        }

        AssertSePuedeConfirmar(resumen);
        Presupuesto confirmado = await LeerPresupuestoAsync();
        Assert.Equal(total, confirmado.TotalUYUConfirmado);
        Assert.Equal(total, confirmado.TotalUSDConfirmado);
    }

    // Por qué el límite es ese: SQL Server admite números mayores, pero SqlClient no los puede enviar con dos
    // decimales ni devolver sus centésimos en un decimal de C#. Si un día cambia, esta prueba avisa.
    [FactConSqlServer]
    public async Task SqlClient_NoPuedeEnviarNiDevolverUnTotalMayorQueElLimite()
    {
        decimal limite = ValidadorConfirmacionPresupuesto.MayorTotalGuardable;
        Assert.Equal(limite, await EnviarConDosDecimalesAsync(limite));
        Assert.Equal(-limite, await EnviarConDosDecimalesAsync(-limite));
        await Assert.ThrowsAsync<OverflowException>(() => EnviarConDosDecimalesAsync(limite + 1m));

        await using var conexion = new SqlConnection(_cadenaConexion);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand("SELECT CAST('1100000000000000000000000000.01' AS decimal(38,2))", conexion);
        await using SqlDataReader lector = await comando.ExecuteReaderAsync();
        await lector.ReadAsync();
        Assert.Throws<OverflowException>(() => lector.GetDecimal(0));
    }

    // ----- Hallazgo 2: redondeo del margen -----

    // Cotización y margen del escenario de Codex. El total exacto es 0,004999…9950 (un poco menos que 0,005).
    [FactConSqlServer]
    public async Task TotalUnPocoMenorQueMedioCentesimo_SeRedondeaACeroEnPantallaYAlConfirmar()
    {
        await SoloDejarAsync(
            cantidad: 0.0000000001m, precio: 147_961_694_395_884.0119721843m, importe: -592_193.5948322121m,
            porcentaje: 0.0586m, Moneda.USD);
        PublicarSolo(40.0000000025m);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        Assert.Contains("UYU 0,00", TextoVisible(await LeerResumenAsync(navegador)));
        await ConfirmarAsync(navegador);

        Presupuesto confirmado = await LeerPresupuestoAsync();
        Assert.Equal((0.00m, 40.0000000025m), (confirmado.TotalUYUConfirmado, confirmado.CotizacionConfirmada));
    }

    // ----- Hallazgo 3: cotización que no se puede guardar exacta -----

    [TheoryConSqlServer]
    [InlineData("40.12345678901")]
    [InlineData("1000000000000000000")]
    [InlineData("0.00000000001")]
    public async Task CotizacionQueNoSePuedeGuardarExacta_PermiteGuardarElBorradorPeroNoConfirmar(string valor)
    {
        PublicarSolo(decimal.Parse(valor, CultureInfo.InvariantCulture));
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await EditarImporteAsync(navegador, _cuadrillaId, "Cuadrilla", "1500", "UYU");

        string resumen = await LeerResumenAsync(navegador);
        AssertNoSePuedeConfirmar(resumen, ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable);
        Assert.DoesNotContain("No disponible", TextoVisible(resumen));

        await EnviarConfirmacionAsync(navegador, resumen);
        string vuelta = await LeerResumenAsync(navegador);
        Assert.DoesNotContain("error inesperado", vuelta);
        Assert.Contains(ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable, vuelta);
        Assert.Null((await LeerPresupuestoAsync()).CotizacionConfirmada);

        await GuardarAsync(navegador);
        Assert.Equal(1500m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
    }

    [FactConSqlServer]
    public async Task CotizacionQueNoSePuedeGuardar_SeMuestraCompleta()
    {
        PublicarSolo(40.12345678901m);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        Assert.Contains("40,12345678901", TextoVisible(await LeerPantallaAsync(navegador)));
        Assert.Contains("40,12345678901", TextoVisible(await LeerResumenAsync(navegador)));
    }

    // Las que entran justo se guardan idénticas a la que se usó para calcular.
    [TheoryConSqlServer]
    [InlineData("40.643")]
    [InlineData("40.1234567890")]
    [InlineData("40.12345678900000")]
    [InlineData("0.0000000001")]
    [InlineData("999999999999999999.9999999999")]
    public async Task CotizacionQueEntra_SeConservaLaMismaQueSeUso(string valor)
    {
        decimal cotizacion = decimal.Parse(valor, CultureInfo.InvariantCulture);
        PublicarSolo(cotizacion);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        await ConfirmarAsync(navegador);

        Presupuesto confirmado = await LeerPresupuestoAsync();
        Assert.Equal(cotizacion, confirmado.CotizacionConfirmada);
        // (25 × cotización + 1000) × 1,1 + 100 × cotización.
        Assert.Equal(
            Math.Round(127.5m * cotizacion + 1100m, 2, MidpointRounding.AwayFromZero), confirmado.TotalUYUConfirmado);
    }

    // Cuando aparece otra cotización que sí entra, se puede confirmar sin tocar nada.
    [FactConSqlServer]
    public async Task ConUnaCotizacionPosteriorQueEntra_SeVuelveAPoderConfirmar()
    {
        PublicarSolo(40.12345678901m);
        await using (var fabrica = CrearFabrica())
        {
            AssertNoSePuedeConfirmar(
                await LeerResumenAsync(await IniciarSesionAsync(fabrica, RolUsuario.Supervisor)),
                ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable);
        }

        PublicarSolo(40m);
        await using var otraFabrica = CrearFabrica();
        await ConfirmarAsync(await IniciarSesionAsync(otraFabrica, RolUsuario.Administrador));
        Assert.Equal((6200m, false), await LeerConfirmacionAsync());
    }

    // ----- Ayudas -----

    private Task<string> LeerResumenAsync(FabricaConEntraSimulado.Navegador navegador) =>
        LeerPaginaAsync(navegador, $"/ConceptosPresupuesto/Resumen/{_presupuestoId}");

    private async Task EnviarConfirmacionAsync(FabricaConEntraSimulado.Navegador navegador, string resumen)
    {
        HttpResponseMessage respuesta = await navegador.PostAsync(
            $"/ConceptosPresupuesto/ConfirmarDatos/{_presupuestoId}", CamposOcultosDe(resumen, "formulario-confirmar-datos"));
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
    }

    private static void AssertNoSePuedeConfirmar(string resumen, string motivo)
    {
        Assert.Contains(motivo, TextoVisible(resumen));
        Assert.Matches("<button[^>]*\\bdisabled\\b[^>]*>(?:(?!</button>).)*Confirmar datos y continuar", Aplanar(resumen));
    }

    private static void AssertSePuedeConfirmar(string resumen)
    {
        Assert.DoesNotContain("aviso-no-confirmable", resumen);
        Assert.DoesNotMatch("<button[^>]*\\bdisabled\\b[^>]*>(?:(?!</button>).)*Confirmar datos y continuar", Aplanar(resumen));
    }

    private static string Aplanar(string pagina) => Regex.Replace(pagina, "\\s+", " ");

    private void PublicarSolo(decimal valor) => _datosUruguay.Responder = (_, _) => Task.FromResult(
        ProveedorDatosUruguaySimulado.Json(ProveedorDatosUruguaySimulado.ArmarJson([(_fechaPublicacion, valor)], false)));

    // Deja el presupuesto con un material, una mano de obra en pesos y el margen sobre los materiales.
    private async Task SoloDejarAsync(decimal cantidad, decimal precio, decimal importe, decimal porcentaje, Moneda moneda)
    {
        using EopDbContext contexto = CrearContexto();
        await contexto.ConceptosPresupuesto.Where(c => c.Id == _andamioId).ExecuteDeleteAsync();
        await contexto.MargenesBaseTipo.Where(b => b.TipoConceptoId == TipoConcepto.ManoDeObraId).ExecuteDeleteAsync();
        await contexto.ConceptosPresupuesto.Where(c => c.Id == _cableId).ExecuteUpdateAsync(c => c
            .SetProperty(f => f.Cantidad, cantidad).SetProperty(f => f.PrecioUnitario, precio).SetProperty(f => f.Moneda, moneda));
        await contexto.ConceptosPresupuesto.Where(c => c.Id == _cuadrillaId)
            .ExecuteUpdateAsync(c => c.SetProperty(f => f.PrecioUnitario, importe));
        await contexto.ConceptosPresupuesto.Where(c => c.Id == _margenId)
            .ExecuteUpdateAsync(c => c.SetProperty(f => f.PorcentajeMargen, porcentaje));
    }

    private async Task<Presupuesto> LeerPresupuestoAsync()
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.Presupuestos.AsNoTracking().SingleAsync(p => p.Id == _presupuestoId);
    }

    private async Task<decimal> EnviarConDosDecimalesAsync(decimal valor)
    {
        await using var conexion = new SqlConnection(_cadenaConexion);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand("SELECT @valor", conexion);
        comando.Parameters.Add(new SqlParameter("@valor", System.Data.SqlDbType.Decimal) { Precision = 38, Scale = 2, Value = valor });
        return (decimal)(await comando.ExecuteScalarAsync())!;
    }
}
