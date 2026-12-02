using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Integraciones.DatosUruguay;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EOP.Gestion.Tests.Integracion;

// S3-T23 (US-013, RF-29, RF-31, RF-73): «Confirmar datos y continuar» de punta a punta con la
// aplicación real, SQL Server y datosUruguay simulado.
//
// Datos de base, con una cotización de 40 UYU/USD:
//   Material       10 x USD 2,5   = USD 25
//   Mano de obra                    UYU 1000
//   Alquiler                        USD 100
//   Margen 10% sobre Material y Mano de obra = (25 x 40 + 1000) x 10% = UYU 200
//   Total UYU = 1200 + 125 x 40 = 6200      Total USD = 125 + 1200 / 40 = 155
// Con un traslado pendiente de UYU 500:   total UYU 6700 y total USD 167,50.
public partial class ConfirmarDatosSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private readonly ProveedorDatosUruguaySimulado _datosUruguay = new();
    private readonly DateOnly _fechaPublicacion =
        DateOnly.FromDateTime(ZonaHorariaUruguay.ConvertirUtcALocal(DateTime.UtcNow)).AddDays(-1);

    private int _presupuestoId;
    private int _presupuestoSinConceptosId;
    private int _materialId;
    private int _referenciaId;

    public async Task InitializeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync();

        var otroResponsable = new Usuario
        {
            NombreCompleto = "Otro responsable",
            CorreoCorporativo = "otro-responsable@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        var cliente = new Cliente
        {
            Nombre = "Cliente Confirmación S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };
        var proveedor = DatosDePruebaProveedores.CrearProveedor("Proveedor Confirmación");
        var material = new Material { Nombre = "Cable de cobre", Unidad = UnidadMedida.Metro };
        contexto.AddRange(otroResponsable, cliente, tipoProyecto, proveedor, material);
        await contexto.SaveChangesAsync();

        var referencia = new MaterialProveedor
        {
            MaterialId = material.Id,
            ProveedorId = proveedor.Id,
            PrecioUnitario = 2.5m,
            Moneda = Moneda.USD,
            FechaUltimaActualizacion = new DateTime(2026, 11, 1, 10, 0, 0)
        };
        contexto.MaterialProveedores.Add(referencia);

        Presupuesto CrearPresupuesto(string codigo, int correlativo) => new()
        {
            Codigo = codigo,
            NumeroCorrelativo = correlativo,
            NombreProyecto = "Proyecto Confirmación",
            ClienteId = cliente.Id,
            TipoProyectoId = tipoProyecto.Id,
            ResponsableId = otroResponsable.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.Borrador,
            FechaCreacion = new DateTime(2026, 11, 30, 12, 0, 0)
        };

        var presupuesto = CrearPresupuesto("PRES-20261130-CONFIRMA-0001", 1);
        var presupuestoSinConceptos = CrearPresupuesto("PRES-20261130-VACIO-0002", 2);
        contexto.Presupuestos.AddRange(presupuesto, presupuestoSinConceptos);
        await contexto.SaveChangesAsync();

        var filaMaterial = new ConceptoPresupuesto
        {
            PresupuestoId = presupuesto.Id,
            TipoConceptoId = TipoConcepto.MaterialId,
            Cantidad = 10m
        };
        filaMaterial.CopiarReferencia(material, referencia);
        var filaManoDeObra = new ConceptoPresupuesto
        {
            PresupuestoId = presupuesto.Id,
            TipoConceptoId = TipoConcepto.ManoDeObraId,
            Concepto = "Cuadrilla de instalación",
            PrecioUnitario = 1000m,
            Moneda = Moneda.UYU
        };
        var filaAlquiler = new ConceptoPresupuesto
        {
            PresupuestoId = presupuesto.Id,
            TipoConceptoId = TipoConcepto.AlquilerId,
            Concepto = "Andamio",
            PrecioUnitario = 100m,
            Moneda = Moneda.USD
        };
        var filaMargen = new ConceptoPresupuesto
        {
            PresupuestoId = presupuesto.Id,
            TipoConceptoId = TipoConcepto.MargenId,
            Concepto = "Margen comercial",
            PorcentajeMargen = 10m
        };
        contexto.ConceptosPresupuesto.AddRange(filaMaterial, filaManoDeObra, filaAlquiler, filaMargen);
        await contexto.SaveChangesAsync();

        contexto.MargenesBaseTipo.AddRange(
            new MargenBaseTipo { ConceptoPresupuestoId = filaMargen.Id, TipoConceptoId = TipoConcepto.MaterialId },
            new MargenBaseTipo { ConceptoPresupuestoId = filaMargen.Id, TipoConceptoId = TipoConcepto.ManoDeObraId });
        await contexto.SaveChangesAsync();

        _presupuestoId = presupuesto.Id;
        _presupuestoSinConceptosId = presupuestoSinConceptos.Id;
        _materialId = material.Id;
        _referenciaId = referencia.Id;
    }

    public async Task DisposeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.EnsureDeletedAsync();
    }

    // ----- Confirmaciones correctas -----

    [FactConSqlServer]
    public async Task SinCambiosPendientes_GuardaLosValoresHistoricosYPasaADocumentos()
    {
        // El catálogo cambia después de armar el presupuesto: no debe influir en la confirmación.
        using (EopDbContext contexto = CrearContexto())
        {
            MaterialProveedor referencia = await contexto.MaterialProveedores.SingleAsync(r => r.Id == _referenciaId);
            referencia.PrecioUnitario = 999m;
            referencia.Moneda = Moneda.UYU;
            Material material = await contexto.Materiales.SingleAsync(m => m.Id == _materialId);
            material.Nombre = "Cable renombrado";
            await contexto.SaveChangesAsync();
        }

        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);

        // RNF-10: aunque alguien agregue importes al formulario, el servidor los calcula solo.
        formulario["totalUYU"] = "1";
        formulario["totalUSD"] = "1";

        string conceptosAntes = await FotoDeLosConceptosAsync();
        string catalogoAntes = await FotoDelCatalogoAsync();
        DateTime antes = DateTime.UtcNow;

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaDocumentos(_presupuestoId), destino);
        string texto = TextoVisible(await LeerPaginaAsync(navegador, destino));
        Assert.Contains("Los datos del presupuesto se confirmaron.", texto);
        Assert.Contains("Documentos Etapa actual", texto);
        Assert.Contains("Total confirmado en pesos uruguayos UYU 6.200,00", texto);
        Assert.Contains("Total confirmado en dólares USD 155,00", texto);
        Assert.Contains("Cotización aplicada 40 UYU/USD", texto);
        Assert.Contains($"Publicación de la cotización {_fechaPublicacion:dd/MM/yyyy}", texto);
        Assert.Contains("Todavía no hay documentos disponibles", texto);

        Presupuesto confirmado = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(6200m, confirmado.TotalUYUConfirmado);
        Assert.Equal(155m, confirmado.TotalUSDConfirmado);
        Assert.Equal(40m, confirmado.CotizacionConfirmada);
        Assert.Equal(_fechaPublicacion, confirmado.FechaCotizacionConfirmada);
        Assert.InRange(confirmado.FechaConfirmacion!.Value, antes, DateTime.UtcNow);
        Assert.False(confirmado.ConfirmacionDesactualizada);
        Assert.Equal(EstadoPresupuesto.Borrador, confirmado.Estado);

        // Ni los conceptos ni el catálogo cambiaron, y no se creó ningún presupuesto.
        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
        Assert.Equal(catalogoAntes, await FotoDelCatalogoAsync());
        using EopDbContext lectura = CrearContexto();
        Assert.Equal(2, await lectura.Presupuestos.CountAsync());
        Assert.False((await LeerPresupuestoAsync(_presupuestoSinConceptosId)).TieneDatosConfirmados);
    }

    [FactConSqlServer]
    public async Task ConCambiosPendientes_LosGuardaUnaSolaVezAunqueSeEnvieDosVeces()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await AgregarTrasladoPendienteAsync(navegador);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId, true);
        Assert.NotEqual(string.Empty, formulario["borradorId"]);
        string catalogoAntes = await FotoDelCatalogoAsync();

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaDocumentos(_presupuestoId), destino);
        string documentos = await LeerPaginaAsync(navegador, destino);
        Assert.DoesNotContain("data-indicador-cambios-sin-guardar", documentos);
        Assert.Contains("data-cambios-pendientes=\"false\"", documentos);

        Presupuesto confirmado = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(6700m, confirmado.TotalUYUConfirmado);
        Assert.Equal(167.50m, confirmado.TotalUSDConfirmado);
        Assert.Equal(5, await ContarConceptosAsync());
        Assert.Equal(catalogoAntes, await FotoDelCatalogoAsync());

        // El mismo formulario otra vez (botón «atrás» o doble envío): no repite nada.
        string segundoDestino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaResumen(_presupuestoId), segundoDestino);
        string resumen = TextoVisible(await LeerPaginaAsync(navegador, segundoDestino));
        Assert.Contains(MensajesBorradorPresupuesto.BorradorModificadoEnOtraPestana, resumen);
        Assert.Equal(5, await ContarConceptosAsync());
        Assert.Equal(confirmado.FechaConfirmacion, (await LeerPresupuestoAsync(_presupuestoId)).FechaConfirmacion);
    }

    [FactConSqlServer]
    public async Task DosEnviosSimultaneos_ConfirmanUnaVezSinDuplicarConceptos()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var pestana1 = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await AgregarTrasladoPendienteAsync(pestana1);
        var pestana2 = pestana1.ClonarPestana();
        Dictionary<string, string> formulario1 = await LeerFormularioDeConfirmacionAsync(pestana1, _presupuestoId, true);
        Dictionary<string, string> formulario2 = await LeerFormularioDeConfirmacionAsync(pestana2, _presupuestoId, true);

        string[] destinos = await Task.WhenAll(
            ConfirmarAsync(pestana1, _presupuestoId, formulario1),
            ConfirmarAsync(pestana2, _presupuestoId, formulario2));

        Assert.Single(destinos, destino => destino == RutaDocumentos(_presupuestoId));
        Assert.Single(destinos, destino => destino == RutaResumen(_presupuestoId));
        Assert.Equal(5, await ContarConceptosAsync());
        Assert.Equal(6700m, (await LeerPresupuestoAsync(_presupuestoId)).TotalUYUConfirmado);
    }

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Supervisor, EstadoPresupuesto.Borrador)]
    [InlineData(RolUsuario.Administrador, EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(RolUsuario.Supervisor, EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    public async Task EnUnEstadoEditable_ConfirmaSinCambiarElEstado(RolUsuario rol, EstadoPresupuesto estado)
    {
        await CambiarEstadoAsync(estado);
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, rol);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaDocumentos(_presupuestoId), destino);
        Presupuesto confirmado = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(6200m, confirmado.TotalUYUConfirmado);
        Assert.Equal(estado, confirmado.Estado);
    }

    // ----- Cotización -----

    [TheoryConSqlServer]
    [InlineData("sin publicaciones")]
    [InlineData("servicio caído")]
    public async Task SinCotizacionValida_NoConfirmaPeroElBorradorSePuedeGuardar(string situacion)
    {
        if (situacion == "servicio caído")
        {
            _datosUruguay.Responder = (_, _) => Task.FromResult(
                ProveedorDatosUruguaySimulado.Json("{}", HttpStatusCode.ServiceUnavailable));
        }

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await AgregarTrasladoPendienteAsync(navegador);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId, true);
        Assert.False(formulario.ContainsKey("cotizacionValor"));

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaResumen(_presupuestoId), destino);
        string resumen = await LeerPaginaAsync(navegador, destino);
        Assert.Contains(ConfirmarDatosPresupuesto.MensajeSinCotizacion, TextoVisible(resumen));
        Assert.Contains("data-cambios-pendientes=\"true\"", resumen);
        Assert.Equal(4, await ContarConceptosAsync());
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).TieneDatosConfirmados);

        await GuardarBorradorAsync(navegador);

        Assert.Equal(5, await ContarConceptosAsync());
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).TieneDatosConfirmados);
    }

    [FactConSqlServer]
    public async Task SiLaCotizacionCambiaAntesDeConfirmar_PideRevisarLosValoresNuevos()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        Dictionary<string, string> formularioViejo = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);

        PublicarNuevaCotizacion(fabrica, 45m);
        string destino = await ConfirmarAsync(navegador, _presupuestoId, formularioViejo);

        Assert.Equal(RutaResumen(_presupuestoId), destino);
        string resumen = TextoVisible(await LeerPaginaAsync(navegador, destino));
        Assert.Contains(ConfirmarDatosPresupuesto.MensajeCotizacionModificada, resumen);
        Assert.Contains("Total en pesos uruguayos UYU 6.837,50", resumen);
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).TieneDatosConfirmados);

        // Ya con los valores nuevos a la vista, se puede confirmar.
        Dictionary<string, string> formularioNuevo = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);
        Assert.Equal(RutaDocumentos(_presupuestoId), await ConfirmarAsync(navegador, _presupuestoId, formularioNuevo));

        Presupuesto confirmado = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(6837.50m, confirmado.TotalUYUConfirmado);
        Assert.Equal(151.94m, confirmado.TotalUSDConfirmado);
        Assert.Equal(45m, confirmado.CotizacionConfirmada);
        Assert.Equal(_fechaPublicacion.AddDays(1), confirmado.FechaCotizacionConfirmada);
    }

    [FactConSqlServer]
    public async Task UnaCotizacionPosterior_NoCambiaLosValoresConfirmados()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await ConfirmarDesdeElResumenAsync(navegador);
        string antes = await FotoDelPresupuestoAsync();

        PublicarNuevaCotizacion(fabrica, 45m);
        string resumen = TextoVisible(await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId)));
        string documentos = TextoVisible(await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId)));

        // El resumen muestra el cálculo de hoy y, aparte, lo que se confirmó.
        Assert.Contains("Total en pesos uruguayos UYU 6.837,50", resumen);
        Assert.Contains("Total confirmado en pesos uruguayos UYU 6.200,00", resumen);
        Assert.Contains("no reemplazan a los valores confirmados", resumen);
        Assert.Contains("Total confirmado en pesos uruguayos UYU 6.200,00", documentos);
        Assert.Contains("Cotización aplicada 40 UYU/USD", documentos);
        Assert.DoesNotContain("6.837,50", documentos);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // ----- Datos que no se pueden confirmar -----

    [FactConSqlServer]
    public async Task SinConceptos_NoConfirma()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(
            navegador, _presupuestoSinConceptosId);

        string destino = await ConfirmarAsync(navegador, _presupuestoSinConceptosId, formulario);

        Assert.Equal(RutaResumen(_presupuestoSinConceptosId), destino);
        string resumen = TextoVisible(await LeerPaginaAsync(navegador, destino));
        Assert.Contains(ValidadorConfirmacionPresupuesto.MensajeSinConceptos, resumen);
        Assert.False((await LeerPresupuestoAsync(_presupuestoSinConceptosId)).TieneDatosConfirmados);
    }

    [FactConSqlServer]
    public async Task ConUnConceptoIncompleto_NoConfirma()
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
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaResumen(_presupuestoId), destino);
        string resumen = TextoVisible(await LeerPaginaAsync(navegador, destino));
        Assert.Contains("Hay 1 concepto sin importe completo. Completalo antes de confirmar.", resumen);
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).TieneDatosConfirmados);
    }

    // ----- Permisos y seguridad -----

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, false, EstadoPresupuesto.Borrador)]
    [InlineData(RolUsuario.Operador, true, EstadoPresupuesto.Cancelado)]
    [InlineData(RolUsuario.Supervisor, false, EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)]
    [InlineData(RolUsuario.Administrador, false, EstadoPresupuesto.Aprobado)]
    public async Task SinPermisoOEnEstadoNoEditable_RechazaElEnvioDirecto(
        RolUsuario rol, bool esResponsable, EstadoPresupuesto estado)
    {
        await CambiarEstadoAsync(estado);
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, rol, esResponsable);
        string antes = await FotoDelPresupuestoAsync();

        // No hay botón que apretar: se arma el pedido a mano, como lo haría alguien malintencionado.
        Dictionary<string, string> formulario = await ArmarFormularioAManoAsync(navegador);
        HttpResponseMessage respuesta = await navegador.PostAsync(RutaConfirmar(_presupuestoId), formulario);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task SiElUsuarioFueInactivadoConElResumenAbierto_NoConfirma()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);

        using (EopDbContext contexto = CrearContexto())
        {
            Usuario supervisor = await contexto.Usuarios.SingleAsync(u => u.Rol == RolUsuario.Supervisor);
            supervisor.Activo = false;
            await contexto.SaveChangesAsync();
        }

        HttpResponseMessage respuesta = await navegador.PostAsync(RutaConfirmar(_presupuestoId), formulario);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.DoesNotContain("Documentos", respuesta.Headers.Location!.ToString());
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).TieneDatosConfirmados);
    }

    [FactConSqlServer]
    public async Task SinTokenAntifalsificacion_SeRechaza()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);
        formulario.Remove("__RequestVerificationToken");

        HttpResponseMessage respuesta = await navegador.PostAsync(RutaConfirmar(_presupuestoId), formulario);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).TieneDatosConfirmados);
    }

    [FactConSqlServer]
    public async Task UnPresupuestoInexistente_DevuelveNoEncontrado()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        Dictionary<string, string> formulario = await ArmarFormularioAManoAsync(navegador);

        HttpResponseMessage confirmar = await navegador.PostAsync(RutaConfirmar(999999), formulario);
        HttpResponseMessage documentos = await navegador.GetAsync(RutaDocumentos(999999));

        Assert.Equal(HttpStatusCode.NotFound, confirmar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, documentos.StatusCode);
    }

    // ----- Concurrencia y atomicidad -----

    [TheoryConSqlServer]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SiOtroUsuarioModificaLosConceptos_NoConfirmaNiPisaSusCambios(bool conCambiosPendientes)
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        if (conCambiosPendientes)
        {
            await AgregarTrasladoPendienteAsync(navegador);
        }

        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(
            navegador, _presupuestoId, conCambiosPendientes);

        using (EopDbContext contexto = CrearContexto())
        {
            ConceptoPresupuesto alquiler = await contexto.ConceptosPresupuesto
                .SingleAsync(c => c.TipoConceptoId == TipoConcepto.AlquilerId);
            alquiler.PrecioUnitario = 300m;
            await contexto.SaveChangesAsync();
        }

        string conceptosDelOtro = await FotoDeLosConceptosAsync();

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaResumen(_presupuestoId), destino);
        string resumen = await LeerPaginaAsync(navegador, destino);

        if (conCambiosPendientes)
        {
            Assert.Contains(
                MensajesBorradorPresupuesto.PresupuestoModificadoConPendientesConservados, TextoVisible(resumen));
            Assert.Contains("data-cambios-pendientes=\"true\"", resumen);
        }
        else
        {
            Assert.Contains(MensajesBorradorPresupuesto.PresupuestoModificadoSinPendientes, TextoVisible(resumen));
        }

        Assert.Equal(conceptosDelOtro, await FotoDeLosConceptosAsync());
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).TieneDatosConfirmados);
    }

    [FactConSqlServer]
    public async Task SiSePerdieronLosCambiosPendientes_NoConfirmaLoGuardado()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await AgregarTrasladoPendienteAsync(navegador);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId, true);

        navegador.EliminarCookie(".EOP.Borrador");
        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaResumen(_presupuestoId), destino);
        string resumen = TextoVisible(await LeerPaginaAsync(navegador, destino));
        Assert.Contains(MensajesBorradorPresupuesto.CambiosPendientesPerdidos, resumen);
        Assert.Equal(4, await ContarConceptosAsync());
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).TieneDatosConfirmados);
    }

    [FactConSqlServer]
    public async Task SiFallaElUltimoPaso_NoQuedaNadaAMediasYSePuedeReintentar()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await AgregarTrasladoPendienteAsync(navegador);
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId, true);

        // La confirmación se escribe después de los conceptos. Con esta restricción SQL Server
        // rechaza ese último paso, cuando el concepto nuevo ya se había insertado en la transacción.
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.ExecuteSqlRawAsync(
                "ALTER TABLE Presupuestos ADD CONSTRAINT CK_Prueba_SinConfirmar CHECK (FechaConfirmacion IS NULL)");
        }

        string antes = await FotoDelPresupuestoAsync();

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaResumen(_presupuestoId), destino);
        string resumen = await LeerPaginaAsync(navegador, destino);
        Assert.Contains("No se pudieron confirmar los datos por un error inesperado.", TextoVisible(resumen));
        Assert.Contains("data-cambios-pendientes=\"true\"", resumen);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Contains(fabrica.Logs.Entradas, entrada => entrada.Nivel == LogLevel.Error
            && entrada.Mensaje.Contains("No se pudieron confirmar los datos del presupuesto"));

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.ExecuteSqlRawAsync(
                "ALTER TABLE Presupuestos DROP CONSTRAINT CK_Prueba_SinConfirmar");
        }

        Dictionary<string, string> reintento = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId, true);
        Assert.Equal(RutaDocumentos(_presupuestoId), await ConfirmarAsync(navegador, _presupuestoId, reintento));
        Assert.Equal(5, await ContarConceptosAsync());
        Assert.Equal(6700m, (await LeerPresupuestoAsync(_presupuestoId)).TotalUYUConfirmado);
    }

    // ----- Cambios posteriores a la confirmación -----

    [FactConSqlServer]
    public async Task GuardarCambiosDespuesDeConfirmar_LaMarcaDesactualizadaHastaVolverAConfirmar()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await ConfirmarDesdeElResumenAsync(navegador);
        Presupuesto primera = await LeerPresupuestoAsync(_presupuestoId);

        // Guardar sin haber cambiado nada no desactualiza la confirmación.
        await GuardarBorradorAsync(navegador);
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).ConfirmacionDesactualizada);

        await AgregarTrasladoPendienteAsync(navegador);
        await GuardarBorradorAsync(navegador);

        Presupuesto modificado = await LeerPresupuestoAsync(_presupuestoId);
        Assert.True(modificado.ConfirmacionDesactualizada);
        Assert.Equal(primera.TotalUYUConfirmado, modificado.TotalUYUConfirmado);
        Assert.Equal(primera.TotalUSDConfirmado, modificado.TotalUSDConfirmado);
        Assert.Equal(primera.CotizacionConfirmada, modificado.CotizacionConfirmada);
        Assert.Equal(primera.FechaCotizacionConfirmada, modificado.FechaCotizacionConfirmada);
        Assert.Equal(primera.FechaConfirmacion, modificado.FechaConfirmacion);
        Assert.Equal(EstadoPresupuesto.Borrador, modificado.Estado);

        string documentos = TextoVisible(await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId)));
        string resumen = TextoVisible(await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId)));
        Assert.Contains("La confirmación está desactualizada.", documentos);
        Assert.Contains("La confirmación está desactualizada.", resumen);

        await ConfirmarDesdeElResumenAsync(navegador);

        Presupuesto segunda = await LeerPresupuestoAsync(_presupuestoId);
        Assert.False(segunda.ConfirmacionDesactualizada);
        Assert.Equal(6700m, segunda.TotalUYUConfirmado);
        Assert.True(segunda.FechaConfirmacion > primera.FechaConfirmacion);
        Assert.Equal(5, await ContarConceptosAsync());
    }

    // ----- Sección Documentos -----

    [FactConSqlServer]
    public async Task Documentos_SinConfirmar_VuelveAlResumenConUnAviso()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        HttpResponseMessage respuesta = await navegador.GetAsync(RutaDocumentos(_presupuestoId));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(RutaResumen(_presupuestoId), respuesta.Headers.Location!.ToString());
        string resumen = TextoVisible(await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId)));
        Assert.Contains("primero tenés que confirmar los datos", resumen);
        Assert.DoesNotContain("Ver documentos", resumen);
    }

    [FactConSqlServer]
    public async Task Documentos_ConCambiosPendientes_AvisaQueTodaviaNoSeGuardaron()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await ConfirmarDesdeElResumenAsync(navegador);
        await AgregarTrasladoPendienteAsync(navegador);

        string documentos = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId) + "?esperabaCambiosPendientes=true");

        Assert.Contains("data-indicador-cambios-sin-guardar", documentos);
        Assert.Contains("data-cambios-pendientes=\"true\"", documentos);
        Assert.Contains("Total confirmado en pesos uruguayos UYU 6.200,00", TextoVisible(documentos));
    }

    [FactConSqlServer]
    public async Task Documentos_RespetaLaResponsabilidadYElEstado()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var supervisor = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        await ConfirmarDesdeElResumenAsync(supervisor);
        var operadorAjeno = await IniciarSesionAsync(fabrica, RolUsuario.Operador);

        HttpResponseMessage rechazo = await operadorAjeno.GetAsync(RutaDocumentos(_presupuestoId));

        Assert.Equal(HttpStatusCode.Redirect, rechazo.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", rechazo.Headers.Location!.ToString());

        await CambiarEstadoAsync(EstadoPresupuesto.Aprobado);
        string documentos = TextoVisible(await LeerPaginaAsync(supervisor, RutaDocumentos(_presupuestoId)));

        Assert.Contains("Total confirmado en pesos uruguayos UYU 6.200,00", documentos);
        Assert.Contains("Volver al resumen", documentos);
        Assert.DoesNotContain("Volver a editar", documentos);
    }

    // ----- Ayudas -----

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    private FabricaConEntraSimulado CrearFabrica() =>
        new(_cadenaConexion, servicios =>
            servicios.AddHttpClient<ClienteDatosUruguay>().ConfigurePrimaryHttpMessageHandler(() => _datosUruguay));

    private void PublicarCotizacion() =>
        _datosUruguay.ConPublicacion(_fechaPublicacion.ToString("yyyy-MM-dd"), 40m);

    // Una publicación más nueva (la de hoy). Vaciamos la caché para no esperar los 15 minutos.
    private void PublicarNuevaCotizacion(FabricaConEntraSimulado fabrica, decimal valor)
    {
        _datosUruguay.ConPublicacion(_fechaPublicacion.AddDays(1).ToString("yyyy-MM-dd"), valor);
        var cache = (MemoryCache)fabrica.Services.GetRequiredService<IMemoryCache>();
        cache.Clear();
    }

    private async Task<FabricaConEntraSimulado.Navegador> IniciarSesionAsync(
        FabricaConEntraSimulado fabrica, RolUsuario rol, bool esResponsable = false)
    {
        string objectId = Guid.NewGuid().ToString();
        string correo = $"{Guid.NewGuid():N}@eop.com.uy";
        int usuarioId = await fabrica.GuardarUsuarioAsync(correo, objectId, rol);

        if (esResponsable)
        {
            using EopDbContext contexto = CrearContexto();
            Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
            presupuesto.ResponsableId = usuarioId;
            await contexto.SaveChangesAsync();
        }

        var navegador = fabrica.CrearNavegador();
        await navegador.IniciarSesionAsync(new Dictionary<string, object>
        {
            ["sub"] = objectId,
            ["oid"] = objectId,
            ["name"] = "Usuario de prueba",
            ["preferred_username"] = correo
        });

        return navegador;
    }

    private static string RutaResumen(int presupuestoId) => $"/ConceptosPresupuesto/Resumen/{presupuestoId}";

    private static string RutaDocumentos(int presupuestoId) => $"/ConceptosPresupuesto/Documentos/{presupuestoId}";

    private static string RutaConfirmar(int presupuestoId) => $"/ConceptosPresupuesto/ConfirmarDatos/{presupuestoId}";

    private static async Task<string> LeerPaginaAsync(FabricaConEntraSimulado.Navegador navegador, string ruta)
    {
        HttpResponseMessage respuesta = await navegador.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static string TextoVisible(string pagina)
    {
        string contenido = Regex.Match(pagina, "<main[^>]*>(.*)</main>", RegexOptions.Singleline).Groups[1].Value;
        string sinEtiquetas = Regex.Replace(contenido, "<[^>]+>", " ");
        return Regex.Replace(sinEtiquetas, @"\s+", " ");
    }

    // Los campos que enviaría el navegador al apretar el botón de ese formulario.
    private static async Task<Dictionary<string, string>> LeerFormularioAsync(
        FabricaConEntraSimulado.Navegador navegador, string ruta, string idFormulario)
    {
        string pagina = await LeerPaginaAsync(navegador, ruta);
        Match formulario = Regex.Match(
            pagina, $"<form[^>]*id=\"{idFormulario}\"[^>]*>(.*?)</form>", RegexOptions.Singleline);
        Assert.True(formulario.Success, $"{ruta} no tiene el formulario {idFormulario}.");

        var campos = new Dictionary<string, string>();
        foreach (Match campo in Regex.Matches(formulario.Groups[1].Value, "<input[^>]*>"))
        {
            string nombre = Regex.Match(campo.Value, "name=\"([^\"]+)\"").Groups[1].Value;
            campos[nombre] = Regex.Match(campo.Value, "value=\"([^\"]*)\"").Groups[1].Value;
        }

        return campos;
    }

    private static Task<Dictionary<string, string>> LeerFormularioDeConfirmacionAsync(
        FabricaConEntraSimulado.Navegador navegador, int presupuestoId, bool conCambiosPendientes = false)
    {
        string ruta = RutaResumen(presupuestoId);
        if (conCambiosPendientes)
        {
            ruta += "?esperabaCambiosPendientes=true";
        }

        return LeerFormularioAsync(navegador, ruta, "formulario-confirmar-datos");
    }

    private async Task<Dictionary<string, string>> ArmarFormularioAManoAsync(
        FabricaConEntraSimulado.Navegador navegador)
    {
        using EopDbContext contexto = CrearContexto();
        var repositorio = new RepositorioConceptosPresupuesto(contexto);

        // Con la huella y la cotización correctas, para que el rechazo solo pueda deberse al permiso.
        return new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await navegador.ObtenerTokenAntifalsificacionAsync(),
            ["esperabaCambiosPendientes"] = "false",
            ["versionBorrador"] = "0",
            ["huellaEstadoBase"] =
                await repositorio.ObtenerHuellaPersistidaAsync(_presupuestoId, CancellationToken.None) ?? string.Empty,
            ["cotizacionValor"] = "40",
            ["cotizacionFecha"] = _fechaPublicacion.ToString("yyyy-MM-dd")
        };
    }

    // Devuelve la dirección a la que redirige la aplicación después de intentar confirmar.
    private static async Task<string> ConfirmarAsync(
        FabricaConEntraSimulado.Navegador navegador, int presupuestoId, Dictionary<string, string> formulario)
    {
        HttpResponseMessage respuesta = await navegador.PostAsync(RutaConfirmar(presupuestoId), formulario);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return respuesta.Headers.Location!.ToString();
    }

    private async Task ConfirmarDesdeElResumenAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        Dictionary<string, string> formulario = await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);
        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);
        Assert.Equal(RutaDocumentos(_presupuestoId), destino);
        await LeerPaginaAsync(navegador, destino);
    }

    private async Task AgregarTrasladoPendienteAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        Dictionary<string, string> campos = await LeerFormularioAsync(
            navegador, $"/ConceptosPresupuesto/Index/{_presupuestoId}", "formulario-guardar-borrador");
        campos["Entrada.TipoId"] = TipoConcepto.TrasladoId.ToString();
        campos["Entrada.Descripcion"] = "Flete pendiente";
        campos["Entrada.Importe"] = "500";
        campos["Entrada.Moneda"] = "UYU";

        HttpResponseMessage respuesta = await navegador.PostAsync(
            $"/ConceptosPresupuesto/Agregar/{_presupuestoId}", campos);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
    }

    private async Task GuardarBorradorAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        Dictionary<string, string> campos = await LeerFormularioAsync(
            navegador, $"/ConceptosPresupuesto/Index/{_presupuestoId}", "formulario-guardar-borrador");

        HttpResponseMessage respuesta = await navegador.PostAsync(
            $"/ConceptosPresupuesto/GuardarBorrador/{_presupuestoId}", campos);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        await LeerPaginaAsync(navegador, respuesta.Headers.Location!.ToString());
    }

    private async Task CambiarEstadoAsync(EstadoPresupuesto estado)
    {
        using EopDbContext contexto = CrearContexto();
        Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
        presupuesto.Estado = estado;
        await contexto.SaveChangesAsync();
    }

    private async Task<Presupuesto> LeerPresupuestoAsync(int presupuestoId)
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.Presupuestos.AsNoTracking().SingleAsync(p => p.Id == presupuestoId);
    }

    private async Task<int> ContarConceptosAsync()
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.ConceptosPresupuesto.CountAsync(c => c.PresupuestoId == _presupuestoId);
    }

    private async Task<string> FotoDeLosConceptosAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return JsonSerializer.Serialize(new
        {
            Conceptos = await contexto.ConceptosPresupuesto.AsNoTracking().OrderBy(c => c.Id).ToListAsync(),
            BaseDelMargen = await contexto.MargenesBaseTipo.AsNoTracking()
                .OrderBy(b => b.ConceptoPresupuestoId).ThenBy(b => b.TipoConceptoId).ToListAsync()
        });
    }

    private async Task<string> FotoDelCatalogoAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return JsonSerializer.Serialize(new
        {
            Materiales = await contexto.Materiales.AsNoTracking().OrderBy(m => m.Id).ToListAsync(),
            Referencias = await contexto.MaterialProveedores.AsNoTracking().OrderBy(r => r.Id).ToListAsync(),
            Proveedores = await contexto.Proveedores.AsNoTracking().OrderBy(p => p.Id).ToListAsync()
        });
    }

    // El presupuesto con sus conceptos: todo lo que una confirmación podría escribir.
    private async Task<string> FotoDelPresupuestoAsync()
    {
        Presupuesto presupuesto = await LeerPresupuestoAsync(_presupuestoId);
        return JsonSerializer.Serialize(presupuesto) + await FotoDeLosConceptosAsync();
    }
}
