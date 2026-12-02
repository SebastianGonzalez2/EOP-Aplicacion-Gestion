using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Integracion;

// Regresión de la tercera auditoría de S3-T37:
// 1. Total exacto UYU 10^27 + 0,01 (sin pérdida silenciosa de precisión a ,00).
// 2. Cotización 10^-28: botón de confirmación deshabilitado y motivo correcto.
// 3. Cotización JSON 40.00000000000000000000000000001: detección de pérdida de precisión desde el JSON hasta la confirmación.
public partial class EdicionConceptosSqlServerTests
{
    // ----- Hallazgo 1: total exacto UYU 10^27 + 0,01 -----

    [FactConSqlServer]
    public async Task TotalDiezALaVeintisieteMasUnCentesimo_SeMuestraExactoNoConfirmaYPermiteGuardarYCorregir()
    {
        // Material 10^15 × 10^12 = 10^27 UYU + Mano de obra 0,01 UYU, margen 0 %.
        await SoloDejarAsync(
            cantidad: 1_000_000_000_000_000m,
            precio: Billon,
            importe: 0.01m,
            porcentaje: 0m,
            Moneda.UYU);
        PublicarSolo(40m);

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        string elaboracion = await LeerPantallaAsync(navegador);
        string resumen = await LeerResumenAsync(navegador);

        // No debe perder el centésimo mostrando ,00.
        Assert.DoesNotContain("1.000.000.000.000.000.000.000.000.000,00", TextoVisible(elaboracion));
        Assert.DoesNotContain("1.000.000.000.000.000.000.000.000.000,00", TextoVisible(resumen));
        Assert.Contains("UYU 1.000.000.000.000.000.000.000.000.000,01", TextoVisible(elaboracion));
        Assert.Contains("UYU 1.000.000.000.000.000.000.000.000.000,01", TextoVisible(resumen));

        // La confirmación queda bloqueada en pantalla y en el servidor.
        AssertNoSePuedeConfirmar(resumen, ValidadorConfirmacionPresupuesto.MensajeTotalesNoGuardables);
        await EnviarConfirmacionAsync(navegador, resumen);
        string vuelta = await LeerResumenAsync(navegador);
        Assert.DoesNotContain("error inesperado", vuelta);
        Assert.Contains(ValidadorConfirmacionPresupuesto.MensajeTotalesNoGuardables, TextoVisible(vuelta));
        Assert.Equal((null, false), await LeerConfirmacionAsync());

        // Se puede editar y guardar el borrador incluso mientras el total supera el límite de confirmación.
        await EditarImporteAsync(navegador, _cuadrillaId, "Cuadrilla ajustada", "0,02", "UYU");
        await GuardarAsync(navegador);
        Assert.Equal(0.02m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
        Assert.Contains("UYU 1.000.000.000.000.000.000.000.000.000,02", TextoVisible(await LeerResumenAsync(navegador)));

        // Al corregir la cantidad a un importe persistible, ya se puede confirmar.
        await EditarAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "1" });
        await ConfirmarAsync(navegador);
        Assert.Equal((1_000_000_000_000.02m, false), await LeerConfirmacionAsync());
    }

    // ----- Hallazgo 2: cotización 10^-28 mantiene deshabilitado el botón de confirmación -----

    [FactConSqlServer]
    public async Task CotizacionDiezALaMenosVeintiocho_DeshabilitaConfirmacionYExplicaElMotivo()
    {
        PublicarJsonCrudo("0.0000000000000000000000000001");
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await EditarImporteAsync(navegador, _cuadrillaId, "Cuadrilla", "1500", "UYU");

        string resumen = await LeerResumenAsync(navegador);
        AssertNoSePuedeConfirmar(resumen, ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable);
        Assert.Contains("Total en pesos uruguayos No disponible", TextoVisible(resumen));
        Assert.Contains("Total en dólares No disponible", TextoVisible(resumen));

        // El servidor también rechaza el envío directo con el motivo correspondiente.
        await EnviarConfirmacionAsync(navegador, resumen);
        string vuelta = await LeerResumenAsync(navegador);
        Assert.DoesNotContain("error inesperado", vuelta);
        Assert.Contains(ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable, TextoVisible(vuelta));
        Assert.Null((await LeerPresupuestoAsync()).CotizacionConfirmada);

        // El borrador sí se puede guardar.
        await GuardarAsync(navegador);
        Assert.Equal(1500m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
    }

    // ----- Hallazgo 3: lectura de cotización JSON con pérdida de precisión -----

    [FactConSqlServer]
    public async Task CotizacionJsonConPerdidaDePrecision_ImpideConfirmarPeroPermiteGuardarElBorrador()
    {
        PublicarJsonCrudo("40.00000000000000000000000000001");
        await using (var fabrica = CrearFabrica())
        {
            var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
            await EditarImporteAsync(navegador, _cuadrillaId, "Cuadrilla", "1500", "UYU");

            string elaboracion = await LeerPantallaAsync(navegador);
            string resumen = await LeerResumenAsync(navegador);
            Assert.Contains("40,00000000000000000000000000001", TextoVisible(elaboracion));
            Assert.Contains("40,00000000000000000000000000001", TextoVisible(resumen));
            AssertNoSePuedeConfirmar(resumen, ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable);

            // El servidor rechaza la confirmación sin persistir la cotización redondeada a 40.
            await EnviarConfirmacionAsync(navegador, resumen);
            string vuelta = await LeerResumenAsync(navegador);
            Assert.DoesNotContain("error inesperado", vuelta);
            Assert.Contains(ValidadorConfirmacionPresupuesto.MensajeCotizacionNoGuardable, TextoVisible(vuelta));
            Assert.Null((await LeerPresupuestoAsync()).CotizacionConfirmada);

            // El borrador se puede conservar.
            await GuardarAsync(navegador);
            Assert.Equal(1500m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
        }

        // Cuando luego se publica una cotización representable exacta, el presupuesto se puede confirmar.
        PublicarJsonCrudo("40.697");
        await using var otraFabrica = CrearFabrica();
        var supervisor = await IniciarSesionAsync(otraFabrica, RolUsuario.Supervisor);
        AssertSePuedeConfirmar(await LeerResumenAsync(supervisor));
        await ConfirmarAsync(supervisor);
        Assert.Equal(40.697m, (await LeerPresupuestoAsync()).CotizacionConfirmada);
    }

    [FactConSqlServer]
    public async Task CotizacionJsonExactaConCerosFinales_PermiteConfirmar()
    {
        PublicarJsonCrudo("40.00000000000000000000000000000");
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        AssertSePuedeConfirmar(await LeerResumenAsync(navegador));
        await ConfirmarAsync(navegador);
        Assert.Equal(40m, (await LeerPresupuestoAsync()).CotizacionConfirmada);
    }

    [FactConSqlServer]
    public async Task CotizacionJsonPositivaTruncadaACero_NoSustituyePorFechaAnteriorYPermiteGuardarBorrador()
    {
        string fechaReciente = _fechaPublicacion.ToString("yyyy-MM-dd");
        string fechaAnterior = _fechaPublicacion.AddDays(-1).ToString("yyyy-MM-dd");
        string json = $$$"""
            {"data":[{"date":"{{{fechaReciente}}}","series":"usd","value":0.00000000000000000000000000001},{"date":"{{{fechaAnterior}}}","series":"usd","value":40}],"meta":{"indicator":"usd","source":"BCU","unit":"UYU/USD","frequency":"daily","has_more":false}}
            """;
        _datosUruguay.Responder = (_, _) => Task.FromResult(ProveedorDatosUruguaySimulado.Json(json));

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await EditarImporteAsync(navegador, _cuadrillaId, "Cuadrilla", "1500", "UYU");

        string resumen = await LeerResumenAsync(navegador);
        AssertNoSePuedeConfirmar(resumen, ConfirmarDatosPresupuesto.MensajeSinCotizacion);
        Assert.Contains("Total en pesos uruguayos No disponible", TextoVisible(resumen));

        await EnviarConfirmacionAsync(navegador, resumen);
        Assert.Null((await LeerPresupuestoAsync()).CotizacionConfirmada);

        await GuardarAsync(navegador);
        Assert.Equal(1500m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
    }

    private void PublicarJsonCrudo(string valorJson)
    {
        string fecha = _fechaPublicacion.ToString("yyyy-MM-dd");
        string json = $$$"""
            {"data":[{"date":"{{{fecha}}}","series":"usd","value":{{{valorJson}}}}],"meta":{"indicator":"usd","source":"BCU","unit":"UYU/USD","frequency":"daily","has_more":false}}
            """;

        _datosUruguay.Responder = (_, _) => Task.FromResult(ProveedorDatosUruguaySimulado.Json(json));
    }
}
