using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Integracion;

// S3-T30 (QA del resumen y la confirmación; US-013, RF-20, RF-29, RF-30, RF-31, RF-44): recorridos
// que cruzan el resumen, la edición y la confirmación y que las pruebas de S3-T21 y S3-T23 no
// cubrían. Usan la misma base y los mismos helpers que el resto de ConfirmarDatosSqlServerTests.
public partial class ConfirmarDatosSqlServerTests
{
    // ----- Cotización y totales persistidos -----

    // Las cotizaciones reales tienen tres decimales. El valor viaja por un campo oculto con punto
    // decimal: si el servidor lo leyera mal, la confirmación quedaría trabada pidiendo "revisar".
    // 40,697 UYU/USD → margen (25 x 40,697 + 1000) x 10% = 201,7425
    //   Total UYU = 1000 + 201,7425 + 125 x 40,697 = 6288,8675 → 6288,87
    //   Total USD = 125 + (1000 + 201,7425) / 40,697 = 154,529 → 154,53
    [FactConSqlServer]
    public async Task CotizacionConDecimales_SeConfirmaSinRedondearYLosTotalesQuedanEnDosDecimales()
    {
        _datosUruguay.ConPublicacion(_fechaPublicacion.ToString("yyyy-MM-dd"), 40.697m);
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        string resumen = await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId));
        Assert.Contains("Total en pesos uruguayos UYU 6.288,87", TextoVisible(resumen));
        Assert.Contains("Total en dólares USD 154,53", TextoVisible(resumen));

        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);
        Assert.Equal("40.697", formulario["cotizacionValor"]);

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaDocumentos(_presupuestoId), destino);
        Presupuesto confirmado = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(6288.87m, confirmado.TotalUYUConfirmado);
        Assert.Equal(154.53m, confirmado.TotalUSDConfirmado);
        Assert.Equal(40.697m, confirmado.CotizacionConfirmada);
        Assert.Equal(_fechaPublicacion, confirmado.FechaCotizacionConfirmada);

        string documentos = TextoVisible(await LeerPaginaAsync(navegador, destino));
        Assert.Contains("Total confirmado en pesos uruguayos UYU 6.288,87", documentos);
        Assert.Contains("Total confirmado en dólares USD 154,53", documentos);
        Assert.Contains("Cotización aplicada 40,697 UYU/USD", documentos);
    }

    // US-013: los valores confirmados no cambian con nuevas publicaciones "hasta una nueva
    // confirmación". Acá se verifica esa segunda mitad: al volver a confirmar se reemplazan.
    [FactConSqlServer]
    public async Task VolverAConfirmarConUnaCotizacionNueva_ReemplazaLosValoresConfirmados()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await ConfirmarDesdeElResumenAsync(navegador);
        Presupuesto primera = await LeerPresupuestoAsync(_presupuestoId);
        string catalogoAntes = await FotoDelCatalogoAsync();

        PublicarNuevaCotizacion(fabrica, 45m);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);
        Assert.Equal("45", formulario["cotizacionValor"]);

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaDocumentos(_presupuestoId), destino);
        Presupuesto segunda = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(6837.50m, segunda.TotalUYUConfirmado);
        Assert.Equal(151.94m, segunda.TotalUSDConfirmado);
        Assert.Equal(45m, segunda.CotizacionConfirmada);
        Assert.Equal(_fechaPublicacion.AddDays(1), segunda.FechaCotizacionConfirmada);
        Assert.True(segunda.FechaConfirmacion > primera.FechaConfirmacion);
        Assert.False(segunda.ConfirmacionDesactualizada);
        Assert.Equal(EstadoPresupuesto.Borrador, segunda.Estado);
        Assert.Equal(4, await ContarConceptosAsync());
        Assert.Equal(catalogoAntes, await FotoDelCatalogoAsync());

        string documentos = TextoVisible(await LeerPaginaAsync(navegador, destino));
        Assert.Contains("Total confirmado en pesos uruguayos UYU 6.837,50", documentos);
        Assert.Contains("Cotización aplicada 45 UYU/USD", documentos);
        Assert.DoesNotContain("6.200,00", documentos);
    }

    // ----- Datos que no se pueden confirmar -----

    // "No se producen cambios parciales": aunque haya cambios pendientes válidos, si el presupuesto
    // no se puede confirmar no se guarda ninguno y el borrador sigue intacto para corregir.
    [FactConSqlServer]
    public async Task ConCambiosPendientesYUnConceptoIncompleto_NoGuardaNadaYConservaElBorrador()
    {
        using (EopDbContext contexto = CrearContexto())
        {
            contexto.ConceptosPresupuesto.Add(new ConceptoPresupuesto
            {
                PresupuestoId = _presupuestoId,
                TipoConceptoId = TipoConcepto.MaterialId,
                ConceptoDetectado = "caño de agua",
                Cantidad = 3m
            });
            await contexto.SaveChangesAsync();
        }

        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await AgregarTrasladoPendienteAsync(navegador);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId, true);
        string antes = await FotoDelPresupuestoAsync();

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaResumen(_presupuestoId), destino);
        string pagina = await LeerPaginaAsync(navegador, destino);
        Assert.Contains("Hay 1 concepto sin importe completo. Completalo antes de confirmar.", TextoVisible(pagina));
        Assert.Contains("Flete pendiente", TextoVisible(pagina));
        Assert.Contains("data-cambios-pendientes=\"true\"", pagina);

        Assert.Equal(5, await ContarConceptosAsync());
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).TieneDatosConfirmados);
    }

    // ----- Volver a editar y actualización del resumen -----

    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.Borrador)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    public async Task VolverAEditarSinCambiosPendientes_MuestraLoGuardadoSinCambiarEstadoNiDatos(EstadoPresupuesto estado)
    {
        await CambiarEstadoAsync(estado);
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        string antes = await FotoDelPresupuestoAsync();

        string resumen = await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId));
        string edicion = await LeerPaginaAsync(navegador, EnlaceDe(resumen, "Volver a editar"));

        string textoEdicion = TextoVisible(edicion);
        Assert.Contains("Cuadrilla de instalación", textoEdicion);
        Assert.Contains("Andamio", textoEdicion);
        Assert.Contains("Margen comercial", textoEdicion);
        Assert.DoesNotContain("data-indicador-cambios-sin-guardar", edicion);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(estado, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    // El resumen refleja lo que se modificó en la edición y, si esos cambios se descartan, vuelve
    // a mostrar los totales guardados. Todo el recorrido sin tocar la base.
    [FactConSqlServer]
    public async Task ElResumenSeActualizaAlModificarYVuelveALoGuardadoAlDescartar()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        string antes = await FotoDelPresupuestoAsync();

        await AgregarTrasladoPendienteAsync(navegador);
        string conPendientes = await LeerPaginaAsync(
            navegador, RutaResumen(_presupuestoId) + "?esperabaCambiosPendientes=true");
        Assert.Contains("Total en pesos uruguayos UYU 6.700,00", TextoVisible(conPendientes));

        string rutaEdicion = EnlaceDe(conPendientes, "Volver a editar");
        Dictionary<string, string> descartar = await LeerFormularioAsync(
            navegador, rutaEdicion, "formulario-descartar-cambios");
        HttpResponseMessage respuesta = await navegador.PostAsync(
            $"/ConceptosPresupuesto/DescartarCambios/{_presupuestoId}", descartar);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        string resumen = await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId));
        Assert.Contains("Total en pesos uruguayos UYU 6.200,00", TextoVisible(resumen));
        Assert.Contains("Total en dólares USD 155,00", TextoVisible(resumen));
        Assert.DoesNotContain("Flete pendiente", resumen);
        Assert.DoesNotContain("data-indicador-cambios-sin-guardar", resumen);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // ----- Continuidad hacia Documentos -----

    [FactConSqlServer]
    public async Task ConLosDatosConfirmados_ElResumenOfreceVerDocumentosYMuestraLosValoresConfirmados()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await ConfirmarDesdeElResumenAsync(navegador);

        string resumen = await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId));

        Assert.Contains("Valores confirmados", TextoVisible(resumen));
        Assert.Contains("Total confirmado en pesos uruguayos UYU 6.200,00", TextoVisible(resumen));
        string documentos = await LeerPaginaAsync(navegador, EnlaceDe(resumen, "Ver documentos"));
        Assert.Contains("Documentos Etapa actual", TextoVisible(documentos));
    }

    // ----- Permisos y estados -----

    // El responsable puede consultar el resumen en cualquier estado, pero solo confirma si el
    // estado es editable. Se prueban dos estados que las otras pruebas no usan.
    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.Vencido)]
    public async Task OperadorResponsableEnEstadoNoEditable_ConsultaElResumenPeroNoConfirma(EstadoPresupuesto estado)
    {
        await CambiarEstadoAsync(estado);
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        string antes = await FotoDelPresupuestoAsync();

        string resumen = TextoVisible(await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId)));

        Assert.Contains("no podés modificarlo", resumen);
        Assert.Contains("Total en pesos uruguayos UYU 6.200,00", resumen);
        Assert.DoesNotContain("Confirmar datos y continuar", resumen);
        Assert.DoesNotContain("Volver a editar", resumen);

        Dictionary<string, string> formulario = await ArmarFormularioAManoAsync(navegador);
        HttpResponseMessage rechazo = await navegador.PostAsync(RutaConfirmar(_presupuestoId), formulario);

        Assert.Equal(HttpStatusCode.Redirect, rechazo.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", rechazo.Headers.Location!.ToString());
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // ----- Ayudas -----

    // La dirección a la que lleva un enlace de la pantalla, tal como la seguiría una persona.
    private static string EnlaceDe(string pagina, string textoDelEnlace)
    {
        Match enlace = Regex.Match(
            pagina,
            $"<a\\b[^>]*href=\"([^\"]+)\"[^>]*>(?:(?!</a>).)*{Regex.Escape(textoDelEnlace)}\\s*</a>",
            RegexOptions.Singleline);

        Assert.True(enlace.Success, $"La pantalla no tiene el enlace «{textoDelEnlace}».");
        return enlace.Groups[1].Value;
    }
}
