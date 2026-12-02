using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// Regresión de los hallazgos técnicos de la auditoría independiente de S3-T37: sobrescritura entre pestañas
// después de un error de validación, y números que no entran en un decimal.
public partial class EdicionConceptosSqlServerTests
{
    private const decimal Billon = 1_000_000_000_000m;
    private const string CienMilBillones = "100000000000000000";

    // ----- Hallazgo 1: sobrescritura entre pestañas -----

    // El recorrido exacto de la auditoría: la otra pestaña guarda 600 en el borrador, esta manda un importe
    // inválido, lo corrige a 700 y guarda. Tiene que quedar 600.
    [TheoryConSqlServer]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImporteInvalidoDespuesDelCambioDeOtraPestana_NoPermitePisarlo(bool habiaCambiosPendientes)
    {
        await using var fabrica = CrearFabrica();
        var pestana1 = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        if (habiaCambiosPendientes)
        {
            await AgregarImporteAsync(pestana1, TipoConcepto.TrasladoId, "Flete", "500");
        }

        Dictionary<string, string> formularioPestana2 = await LeerFormularioAsync(pestana1);
        var pestana2 = pestana1.ClonarPestana();
        await EditarImporteAsync(pestana1, _cuadrillaId, "Cuadrilla", "600", "UYU");

        await AssertConflictoAsync(pestana2, RutaEditar, DatosDeCuadrilla(formularioPestana2, "no es un número"));
        await AssertConflictoAsync(pestana2, RutaEditar, DatosDeCuadrilla(formularioPestana2, "700"));

        await GuardarAsync(pestana2);
        Assert.Equal(600m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
    }

    // La variante en que el error ocurre antes: el formulario que vuelve conserva su versión original.
    [TheoryConSqlServer]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImporteInvalidoAntesDelCambioDeOtraPestana_NoPermitePisarlo(bool habiaCambiosPendientes)
    {
        await using var fabrica = CrearFabrica();
        var pestana1 = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        if (habiaCambiosPendientes)
        {
            await AgregarImporteAsync(pestana1, TipoConcepto.TrasladoId, "Flete", "500");
        }

        Dictionary<string, string> original = await LeerFormularioAsync(pestana1);
        var pestana2 = pestana1.ClonarPestana();

        HttpResponseMessage rechazo = await pestana2.PostAsync(RutaEditar, DatosDeCuadrilla(original, "abc"));
        Assert.Equal(HttpStatusCode.OK, rechazo.StatusCode);
        Dictionary<string, string> devuelto = CamposOcultosDe(
            WebUtility.HtmlDecode(await rechazo.Content.ReadAsStringAsync()), "formulario-editar-concepto");
        foreach (string campo in new[] { "borradorId", "versionBorrador", "huellaEstadoBase" })
        {
            Assert.Equal(original[campo], devuelto[campo]);
        }

        await EditarImporteAsync(pestana1, _cuadrillaId, "Cuadrilla", "600", "UYU");
        await AssertConflictoAsync(pestana2, RutaEditar, DatosDeCuadrilla(devuelto, "700"));

        await GuardarAsync(pestana2);
        Assert.Equal(600m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
    }

    [FactConSqlServer]
    public async Task ErrorDespuesDeQueOtroUsuarioGuardo_NoPermitePisarlo()
    {
        await using var fabrica = CrearFabrica();
        var supervisor = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        var administrador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        Dictionary<string, string> formulario = await LeerFormularioAsync(administrador);
        await EditarImporteAsync(supervisor, _cuadrillaId, "Cuadrilla", "600", "UYU");
        await GuardarAsync(supervisor);

        await AssertConflictoAsync(administrador, RutaEditar, DatosDeCuadrilla(formulario, "abc"),
            MensajesBorradorPresupuesto.PresupuestoModificadoSinPendientes);
        await AssertConflictoAsync(administrador, RutaEditar, DatosDeCuadrilla(formulario, "700"),
            MensajesBorradorPresupuesto.PresupuestoModificadoSinPendientes);
        Assert.Equal(600m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
    }

    [FactConSqlServer]
    public async Task DatosInvalidosDesdeUnaPestanaVieja_InformanElConflictoEnTodasLasOperaciones()
    {
        await using var fabrica = CrearFabrica();
        var pestana1 = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        Dictionary<string, string> viejo = await LeerFormularioAsync(pestana1);
        var pestana2 = pestana1.ClonarPestana();
        await EditarAsync(pestana1, _cableId, new() { ["Edicion.Cantidad"] = "20" });

        Task AssertAsync(string accion, Dictionary<string, string> datos) => AssertConflictoAsync(
            pestana2, $"/ConceptosPresupuesto/{accion}/{_presupuestoId}",
            viejo.Concat(datos).ToDictionary(campo => campo.Key, campo => campo.Value));

        await AssertAsync("EditarConcepto", new() { ["Edicion.ConceptoId"] = $"{_cableId}", ["Edicion.Cantidad"] = "0" });
        await AssertAsync("EditarConcepto", new() { ["Edicion.ConceptoId"] = $"{_margenId}", ["Edicion.PorcentajeMargen"] = "x" });
        await AssertAsync("EditarConcepto", new() { ["Edicion.ConceptoId"] = $"{_margenId}", ["Edicion.PorcentajeMargen"] = "5" });
        await AssertAsync("Agregar", new() { ["Entrada.TipoId"] = $"{TipoConcepto.TrasladoId}", ["Entrada.Importe"] = "x", ["Entrada.Moneda"] = "UYU" });
        await AssertAsync("Agregar", new() { ["Entrada.TipoId"] = $"{TipoConcepto.MaterialId}", ["Entrada.Cantidad"] = "1" });
        await AssertAsync("AsignarMaterial", new() { ["conceptoId"] = $"{_cableId}" });
        await AssertAsync("CambiarProveedor", new() { ["conceptoId"] = $"{_cableId}" });
        await AssertAsync("ActualizarReferencia", new() { ["conceptoId"] = $"{_cableId}" });

        await GuardarAsync(pestana1);
        Assert.Equal(20m, (await LeerFilaAsync(_cableId))!.Cantidad);
    }

    [FactConSqlServer]
    public async Task ErrorSinConflicto_SePuedeCorregirDesdeElMismoFormulario()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        HttpResponseMessage rechazo = await navegador.PostAsync(
            RutaEditar, DatosDeCuadrilla(await LeerFormularioAsync(navegador), "abc"));
        Dictionary<string, string> devuelto = CamposOcultosDe(
            WebUtility.HtmlDecode(await rechazo.Content.ReadAsStringAsync()), "formulario-editar-concepto");

        await navegador.PostAsync(RutaEditar, DatosDeCuadrilla(devuelto, "700"));
        await GuardarAsync(navegador);

        Assert.Equal(700m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
    }

    // ----- Hallazgo 2: números que no entran -----

    // El caso exacto de la auditoría: precio histórico 10^12 y cantidad 10^17.
    [FactConSqlServer]
    public async Task CantidadQueDesbordaElSubtotal_SeRechazaConservandoElBorradorYSePuedeSeguir()
    {
        await using (EopDbContext contexto = CrearContexto())
        {
            await contexto.ConceptosPresupuesto.Where(c => c.Id == _cableId)
                .ExecuteUpdateAsync(c => c.SetProperty(f => f.PrecioUnitario, Billon));
        }

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await EditarImporteAsync(navegador, _cuadrillaId, "Cambio anterior válido", "1500", "UYU");

        string rechazo = await EditarConErrorAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = CienMilBillones });
        Assert.Contains(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, rechazo);

        string pantalla = await LeerPantallaAsync(navegador);
        Assert.Contains("Cambio anterior válido", pantalla);
        Assert.Contains("data-cantidad=\"10\"", pantalla);
        Assert.Equal(1000m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);

        await EditarAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "5" });
        await GuardarAsync(navegador);
        Assert.Equal((5m, Billon), ((await LeerFilaAsync(_cableId))!.Cantidad, (await LeerFilaAsync(_cableId))!.PrecioUnitario));
        Assert.Equal("Cambio anterior válido", (await LeerFilaAsync(_cuadrillaId))!.Concepto);
    }

    [FactConSqlServer]
    public async Task AgregarUnMaterialQueDesborda_SeRechazaSinDejarCambiosPendientes()
    {
        await PonerPrecioDeCatalogoAsync(_referenciaBId, Billon, Moneda.USD);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        campos["Entrada.TipoId"] = $"{TipoConcepto.MaterialId}";
        campos["Entrada.ReferenciaId"] = $"{_referenciaBId}";
        campos["Entrada.Cantidad"] = CienMilBillones;

        HttpResponseMessage respuesta = await navegador.PostAsync($"/ConceptosPresupuesto/Agregar/{_presupuestoId}", campos);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
        Assert.Contains("data-cambios-pendientes=\"false\"", await LeerPantallaAsync(navegador));
        Assert.Equal(4, (await LeerFilasAsync()).Count);
    }

    [TheoryConSqlServer]
    [InlineData("AsignarMaterial")]
    [InlineData("CambiarProveedor")]
    [InlineData("ActualizarReferencia")]
    public async Task CambiarLaReferenciaPorUnPrecioQueDesborda_SeRechaza(string accion)
    {
        await using (EopDbContext contexto = CrearContexto())
        {
            await contexto.ConceptosPresupuesto.Where(c => c.Id == _cableId)
                .ExecuteUpdateAsync(c => c.SetProperty(f => f.Cantidad, 100_000_000_000_000_000m));
        }

        int referenciaId = accion == "ActualizarReferencia" ? _referenciaAId : _referenciaBId;
        await PonerPrecioDeCatalogoAsync(referenciaId, Billon, Moneda.UYU);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        campos["conceptoId"] = $"{_cableId}";
        campos["referenciaId"] = $"{referenciaId}";
        campos["confirmar"] = "true";

        HttpResponseMessage respuesta = await navegador.PostAsync($"/ConceptosPresupuesto/{accion}/{_presupuestoId}", campos);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
        Assert.Contains("data-cambios-pendientes=\"false\"", await LeerPantallaAsync(navegador));
    }

    // Cada subtotal entra por separado, pero no la suma del tipo, la conversión o el margen.
    [TheoryConSqlServer]
    [InlineData("suma del tipo")]
    [InlineData("conversión a pesos")]
    [InlineData("importe del margen")]
    public async Task ResultadoQueNoEntra_SeRechazaYElPresupuestoSigueAccesible(string caso)
    {
        Moneda moneda = caso == "conversión a pesos" ? Moneda.USD : Moneda.UYU;
        decimal precio = caso == "suma del tipo" ? 100_000_000_000_000_000m : 1_000_000_000_000m;
        await PonerPrecioDeCatalogoAsync(_referenciaBId, precio, moneda);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);

        if (caso == "suma del tipo")
        {
            // 5 × 10^28 ya guardado y otros 5 × 10^28: la suma supera 7,9 × 10^28.
            using EopDbContext contexto = CrearContexto();
            await contexto.ConceptosPresupuesto.Where(c => c.Id == _cableId).ExecuteUpdateAsync(c => c
                .SetProperty(f => f.PrecioUnitario, 100_000_000_000_000_000m)
                .SetProperty(f => f.Cantidad, 500_000_000_000m).SetProperty(f => f.Moneda, Moneda.UYU));
        }

        if (caso == "importe del margen")
        {
            // Base 10^27 y porcentaje 10 %: entra. Con 99999 % no.
            await AgregarAsync(navegador, DatosDeMaterial("1000000000000000"));
            string error = await EditarConErrorAsync(navegador, _margenId, new()
            {
                ["Edicion.PorcentajeMargen"] = "99999",
                ["Edicion.TiposBaseSeleccionados"] = $"{TipoConcepto.MaterialId}"
            });
            Assert.Contains(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, error);
            Assert.Contains("data-porcentaje=\"10\"", await LeerPantallaAsync(navegador));
            return;
        }

        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        string cantidad = caso == "suma del tipo" ? "500000000000" : "5000000000000000";
        HttpResponseMessage respuesta = await navegador.PostAsync(
            $"/ConceptosPresupuesto/Agregar/{_presupuestoId}",
            campos.Concat(DatosDeMaterial(cantidad)).ToDictionary(c => c.Key, c => c.Value));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
        Assert.Contains("data-cambios-pendientes=\"false\"", await LeerPantallaAsync(navegador));
        Assert.Equal(4, (await LeerFilasAsync()).Count);
    }

    // Un presupuesto guardado antes de este control: se puede abrir, se explica y se puede corregir.
    [TheoryConSqlServer]
    [InlineData("editar")]
    [InlineData("eliminar")]
    public async Task PresupuestoYaGuardadoConImporteQueDesborda_SePuedeAbrirYCorregir(string correccion)
    {
        await using (EopDbContext contexto = CrearContexto())
        {
            await contexto.ConceptosPresupuesto.Where(c => c.Id == _cableId).ExecuteUpdateAsync(c => c
                .SetProperty(f => f.PrecioUnitario, Billon).SetProperty(f => f.Cantidad, 100_000_000_000_000_000m));
        }

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        Assert.Contains(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, await LeerPantallaAsync(navegador));
        Assert.Contains("No disponible", TextoVisible(await LeerPantallaAsync(navegador)));
        Assert.Contains(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes,
            await LeerPaginaAsync(navegador, $"/ConceptosPresupuesto/Resumen/{_presupuestoId}"));

        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        await navegador.PostAsync($"/ConceptosPresupuesto/ConfirmarDatos/{_presupuestoId}", campos);
        Assert.Equal((null, false), await LeerConfirmacionAsync());

        // Otra cantidad que tampoco entra se rechaza; un cambio en otra fila no queda bloqueado.
        Assert.Contains(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes,
            await EditarConErrorAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "200000000000000000" }));
        await EditarImporteAsync(navegador, _cuadrillaId, "Cuadrilla", "1500", "UYU");

        if (correccion == "editar")
        {
            await EditarAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "1" });
        }
        else
        {
            await EditarMargenAsync(navegador, "10", TipoConcepto.ManoDeObraId);
            await EliminarAsync(navegador, _cableId);
        }

        Assert.DoesNotContain(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, await LeerPantallaAsync(navegador));
        await GuardarAsync(navegador);
        Assert.Equal(1500m, (await LeerFilaAsync(_cuadrillaId))!.PrecioUnitario);
    }

    [FactConSqlServer]
    public async Task SinCotizacion_LosImportesQueNoEntranTambienSeRechazanYLosNormalesNo()
    {
        _datosUruguay.Responder = (_, _) => Task.FromResult(
            ProveedorDatosUruguaySimulado.Json("{}", HttpStatusCode.ServiceUnavailable));
        await PonerPrecioDeCatalogoAsync(_referenciaBId, Billon, Moneda.USD);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        await EditarAsync(navegador, _cableId, new() { ["Edicion.Cantidad"] = "20" });
        Dictionary<string, string> campos = await LeerFormularioAsync(navegador);
        HttpResponseMessage respuesta = await navegador.PostAsync(
            $"/ConceptosPresupuesto/Agregar/{_presupuestoId}",
            campos.Concat(DatosDeMaterial(CienMilBillones)).ToDictionary(c => c.Key, c => c.Value));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(ValidadorImportesPresupuesto.MensajeDemasiadoGrandes, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
        await GuardarAsync(navegador);
        Assert.Equal(20m, (await LeerFilaAsync(_cableId))!.Cantidad);
    }

    // ----- Ayudas -----

    private Dictionary<string, string> DatosDeCuadrilla(Dictionary<string, string> formulario, string importe) => new(formulario)
    {
        ["Edicion.ConceptoId"] = $"{_cuadrillaId}",
        ["Edicion.Descripcion"] = "Cuadrilla",
        ["Edicion.Importe"] = importe,
        ["Edicion.Moneda"] = "UYU"
    };

    private Dictionary<string, string> DatosDeMaterial(string cantidad) => new()
    {
        ["Entrada.TipoId"] = $"{TipoConcepto.MaterialId}",
        ["Entrada.ReferenciaId"] = $"{_referenciaBId}",
        ["Entrada.Cantidad"] = cantidad
    };

    private async Task AssertConflictoAsync(
        FabricaConEntraSimulado.Navegador navegador, string ruta, Dictionary<string, string> campos,
        string mensaje = MensajesBorradorPresupuesto.BorradorModificadoEnOtraPestana)
    {
        HttpResponseMessage respuesta = await navegador.PostAsync(ruta, campos);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains(mensaje, await LeerPantallaAsync(navegador));
    }

    private static Dictionary<string, string> CamposOcultosDe(string pagina, string idFormulario)
    {
        string formulario = Regex.Match(
            pagina, $"<form[^>]*id=\"{idFormulario}\"[^>]*>(.*?)</form>", RegexOptions.Singleline).Groups[1].Value;

        return Regex.Matches(formulario, "<input[^>]*type=\"hidden\"[^>]*>").ToDictionary(
            campo => Regex.Match(campo.Value, "name=\"([^\"]+)\"").Groups[1].Value,
            campo => Regex.Match(campo.Value, "value=\"([^\"]*)\"").Groups[1].Value);
    }

    private async Task PonerPrecioDeCatalogoAsync(int referenciaId, decimal precio, Moneda moneda)
    {
        using EopDbContext contexto = CrearContexto();
        await contexto.MaterialProveedores.Where(r => r.Id == referenciaId)
            .ExecuteUpdateAsync(c => c.SetProperty(r => r.PrecioUnitario, precio).SetProperty(r => r.Moneda, moneda));
    }
}
