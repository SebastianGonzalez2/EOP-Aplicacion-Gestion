using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Integraciones.DatosUruguay;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S3-T21 (US-013, RF-27 a RF-31 y RF-73): resumen técnico y económico del presupuesto, probado de
// punta a punta con la aplicación real, SQL Server y datosUruguay simulado.
//
// Datos de base, con una cotización de 40 UYU/USD:
//   Material       10 x USD 2,5   = USD 25
//   Mano de obra                    UYU 1000
//   Alquiler                        USD 100
//   Margen 10% sobre Material y Mano de obra = (25 x 40 + 1000) x 10% = UYU 200
//   Total UYU = 1200 + 125 x 40 = 6200      Total USD = 125 + 1200 / 40 = 155
public class ResumenPresupuestoSqlServerTests : IAsyncLifetime
{
    private const string ProveedorElegido = "Proveedor Resumen";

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
            Nombre = "Cliente Resumen S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };
        var proveedor = DatosDePruebaProveedores.CrearProveedor(ProveedorElegido);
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
            NombreProyecto = "Proyecto Resumen",
            ClienteId = cliente.Id,
            TipoProyectoId = tipoProyecto.Id,
            ResponsableId = otroResponsable.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.Borrador,
            FechaCreacion = new DateTime(2026, 11, 30, 12, 0, 0)
        };

        var presupuesto = CrearPresupuesto("PRES-20261130-RESUMEN-0001", 1);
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

    [FactConSqlServer]
    public async Task Resumen_MuestraConceptosSubtotalesMargenTotalesYCotizacion()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        string pagina = await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId));
        string texto = TextoVisible(pagina);

        Assert.Contains("Resumen del presupuesto", texto);
        Assert.Contains("Cliente Resumen S.A.", texto);

        // Conceptos: tipo, concepto, proveedor, cantidad, unidad, precio y subtotal en su moneda.
        Assert.Contains($"Material Cable de cobre {ProveedorElegido} 10 Metro USD 2,5 USD 25", texto);
        Assert.Contains("Cuadrilla de instalación — Sin informar — Sin informar — Sin informar — No corresponde UYU 1000", texto);
        Assert.Contains("Andamio — Sin informar — Sin informar — Sin informar — No corresponde USD 100", texto);
        Assert.Contains("Margen comercial — Sin informar — Sin informar — Sin informar 10% UYU 200", texto);

        // Subtotales por tipo, cada moneda por separado.
        Assert.Contains("Material UYU 0 USD 25", texto);
        Assert.Contains("Mano de obra UYU 1000 USD 0", texto);
        Assert.Contains("Alquiler UYU 0 USD 100", texto);

        // Margen y totales finales.
        Assert.Contains("Porcentaje 10% Se calcula sobre Material Mano de obra Margen calculado UYU 200", texto);
        Assert.Contains("Total en pesos uruguayos UYU 6.200,00", texto);
        Assert.Contains("Total en dólares USD 155,00", texto);

        // RF-29: valor y fecha de publicación de la cotización utilizada.
        Assert.Contains("Cotización utilizada: 40 UYU/USD", texto);
        Assert.Contains($"Fecha de publicación: {_fechaPublicacion:dd/MM/yyyy}", texto);
        Assert.Contains("href=\"https://datosuruguay.com/dolar\"", pagina);

        // Etapas y acciones: el resumen es la etapa actual y desde acá se confirman los datos (S3-T23).
        Assert.Contains("Elaboración Completada", texto);
        Assert.Contains("Resumen Etapa actual", texto);
        Assert.Contains("Volver a editar", texto);
        Assert.Contains("Confirmar datos y continuar", texto);
        Assert.DoesNotContain("Valores confirmados", texto);
        Assert.DoesNotContain("formulario-guardar-borrador", pagina);
    }

    [FactConSqlServer]
    public async Task Resumen_ConservaLosValoresHistoricosAunqueCambieElCatalogo()
    {
        using (EopDbContext contexto = CrearContexto())
        {
            Material material = await contexto.Materiales.SingleAsync(m => m.Id == _materialId);
            material.Nombre = "Cable renombrado";
            material.Unidad = UnidadMedida.Litro;

            MaterialProveedor referencia = await contexto.MaterialProveedores.SingleAsync(r => r.Id == _referenciaId);
            referencia.PrecioUnitario = 999m;
            referencia.Moneda = Moneda.UYU;
            await contexto.SaveChangesAsync();
        }

        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        string texto = TextoVisible(await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId)));

        // DT-11: nombre, unidad, precio y moneda salen del presupuesto.
        Assert.Contains($"Material Cable de cobre {ProveedorElegido} 10 Metro USD 2,5 USD 25", texto);
        Assert.Contains("Total en pesos uruguayos UYU 6.200,00", texto);
        Assert.DoesNotContain("Cable renombrado", texto);
        Assert.DoesNotContain("Litro", texto);
        Assert.DoesNotContain("999", texto);
    }

    [TheoryConSqlServer]
    [InlineData("sin publicaciones")]
    [InlineData("servicio caído")]
    public async Task Resumen_SinCotizacionValida_AvisaYNoMuestraImportesConvertidos(string situacion)
    {
        if (situacion == "servicio caído")
        {
            _datosUruguay.Responder = (_, _) => Task.FromResult(
                ProveedorDatosUruguaySimulado.Json("{}", HttpStatusCode.ServiceUnavailable));
        }

        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);

        string pagina = await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId));
        string texto = TextoVisible(pagina);

        Assert.Contains("mensaje-advertencia", pagina);
        Assert.Contains("Total en pesos uruguayos No disponible", texto);
        Assert.Contains("Total en dólares No disponible", texto);

        // La base del margen tiene dólares: sin cotización tampoco se puede calcular.
        Assert.Contains("Margen calculado No disponible", texto);
        Assert.DoesNotContain("6.200,00", texto);
        Assert.DoesNotContain("Cotización utilizada", texto);

        // Los importes en su moneda original se siguen viendo.
        Assert.Contains("USD 2,5 USD 25", texto);
        Assert.Contains("Mano de obra UYU 1000 USD 0", texto);
    }

    [FactConSqlServer]
    public async Task Resumen_SinConceptos_MuestraElEstadoVacioSinTotalesNiConsultaDeCotizacion()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        string texto = TextoVisible(await LeerPaginaAsync(navegador, RutaResumen(_presupuestoSinConceptosId)));

        Assert.Contains("Todavía no hay conceptos registrados", texto);
        Assert.DoesNotContain("Totales del presupuesto", texto);
        Assert.DoesNotContain("Cotización utilizada", texto);
        Assert.Equal(0, _datosUruguay.CantidadDeSolicitudes);
    }

    [FactConSqlServer]
    public async Task Resumen_ConConceptoIncompleto_AvisaQueNoEstaEnLosTotales()
    {
        using (EopDbContext contexto = CrearContexto())
        {
            // Una fila como la que deja el análisis del relevamiento: sin material elegido.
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

        string texto = TextoVisible(await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId)));

        Assert.Contains("Sin material seleccionado Concepto detectado: caño de agua", texto);
        Assert.Contains("Hay 1 concepto sin importe completo.", texto);
        Assert.Contains("Total en pesos uruguayos UYU 6.200,00", texto);
    }

    [FactConSqlServer]
    public async Task Resumen_NoModificaElPresupuestoNiElCatalogo()
    {
        string antes = await FotoDeLaBaseAsync();
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        // Asignar al responsable es parte de la preparación: la foto se compara después de eso.
        string despuesDePreparar = await FotoDeLaBaseAsync();

        await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId));
        await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId));
        string elaboracion = await LeerPaginaAsync(navegador, RutaElaboracion(_presupuestoId));

        Assert.NotEqual(antes, despuesDePreparar);
        Assert.Equal(despuesDePreparar, await FotoDeLaBaseAsync());

        // Consultar tampoco deja un borrador temporal en la sesión.
        Assert.DoesNotContain("data-indicador-cambios-sin-guardar", elaboracion);
    }

    [FactConSqlServer]
    public async Task Resumen_ConCambiosPendientes_LosIncluyeYAvisaSinGuardarlos()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        string elaboracion = await LeerPaginaAsync(navegador, RutaElaboracion(_presupuestoId));

        var alta = new Dictionary<string, string>(CamposOcultos(elaboracion))
        {
            ["Entrada.TipoId"] = TipoConcepto.TrasladoId.ToString(),
            ["Entrada.Descripcion"] = "Flete pendiente",
            ["Entrada.Importe"] = "500",
            ["Entrada.Moneda"] = "UYU"
        };
        HttpResponseMessage respuesta = await navegador.PostAsync($"/ConceptosPresupuesto/Agregar/{_presupuestoId}", alta);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        string antes = await FotoDeLaBaseAsync();

        string pagina = await LeerPaginaAsync(
            navegador, RutaResumen(_presupuestoId) + "?esperabaCambiosPendientes=true");
        string texto = TextoVisible(pagina);

        Assert.Contains("Flete pendiente", texto);
        Assert.Contains("data-indicador-cambios-sin-guardar", pagina);
        Assert.Contains("data-cambios-pendientes=\"true\"", pagina);
        Assert.Contains("Total en pesos uruguayos UYU 6.700,00", texto);
        Assert.Contains("Total en dólares USD 167,50", texto);
        Assert.Equal(antes, await FotoDeLaBaseAsync());
    }

    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.Borrador)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    public async Task Resumen_VolverAEditar_ConservaCambiosPendientesYEstado(
    EstadoPresupuesto estado)
    {
        using (EopDbContext contexto = CrearContexto())
        {
            Presupuesto presupuesto = await contexto.Presupuestos
                .SingleAsync(p => p.Id == _presupuestoId);

            presupuesto.Estado = estado;
            await contexto.SaveChangesAsync();
        }

        PublicarCotizacion();

        await using var fabrica = CrearFabrica();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Operador, esResponsable: true);

        string elaboracion = await LeerPaginaAsync(
            navegador, RutaElaboracion(_presupuestoId));

        var alta = new Dictionary<string, string>(CamposOcultos(elaboracion))
        {
            ["Entrada.TipoId"] = TipoConcepto.TrasladoId.ToString(),
            ["Entrada.Descripcion"] = "Prueba retorno a edicion",
            ["Entrada.Importe"] = "500",
            ["Entrada.Moneda"] = "UYU"
        };

        HttpResponseMessage respuesta = await navegador.PostAsync(
            $"/ConceptosPresupuesto/Agregar/{_presupuestoId}", alta);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        string antes = await FotoDeLaBaseAsync();

        string resumen = await LeerPaginaAsync(
            navegador,
            RutaResumen(_presupuestoId) + "?esperabaCambiosPendientes=true");

        Assert.Contains("Volver a editar", TextoVisible(resumen));
        Assert.Contains("Prueba retorno a edicion", TextoVisible(resumen));

        // Obtenemos el destino real del botón Volver a editar.
        Match enlace = Regex.Match(
            resumen,
            "<a\\b[^>]*href=\"([^\"]+)\"[^>]*>(?:(?!</a>).)*Volver a editar\\s*</a>",
            RegexOptions.Singleline);

        Assert.True(enlace.Success);

        string regreso = await LeerPaginaAsync(
            navegador, enlace.Groups[1].Value);

        Assert.Contains("Prueba retorno a edicion", TextoVisible(regreso));
        Assert.Contains("Agregar concepto", TextoVisible(regreso));
        Assert.Contains("data-indicador-cambios-sin-guardar", regreso);

        Assert.Equal(antes, await FotoDeLaBaseAsync());

        using EopDbContext comprobacion = CrearContexto();

        Presupuesto presupuestoFinal = await comprobacion.Presupuestos
            .SingleAsync(p => p.Id == _presupuestoId);

        Assert.Equal(estado, presupuestoFinal.Estado);
    }


    [FactConSqlServer]
    public async Task Resumen_SiLosCambiosPendientesYaNoEstan_LoAvisa()
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);

        HttpResponseMessage respuesta = await navegador.GetAsync(
            RutaResumen(_presupuestoId) + "?esperabaCambiosPendientes=true");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        string destino = respuesta.Headers.Location!.ToString();
        Assert.Equal(RutaResumen(_presupuestoId), destino);

        string pagina = await LeerPaginaAsync(navegador, destino);
        Assert.Contains("mensaje-error", pagina);
        Assert.DoesNotContain("data-indicador-cambios-sin-guardar", pagina);
    }

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, false, false)]
    [InlineData(RolUsuario.Operador, true, true)]
    [InlineData(RolUsuario.Supervisor, false, true)]
    [InlineData(RolUsuario.Administrador, false, true)]
    public async Task Resumen_RespetaElRolYLaResponsabilidad(RolUsuario rol, bool esResponsable, bool permitido)
    {
        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, rol, esResponsable);

        string elaboracion = await LeerPaginaAsync(navegador, RutaElaboracion(_presupuestoId));
        HttpResponseMessage respuesta = await navegador.GetAsync(RutaResumen(_presupuestoId));

        if (permitido)
        {
            Assert.Contains("Continuar al resumen", elaboracion);
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        }
        else
        {
            Assert.DoesNotContain("Continuar al resumen", elaboracion);
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
        }
    }

    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public async Task Resumen_EnEstadoNoEditable_SeConsultaSinOfrecerEdicion(EstadoPresupuesto estado)
    {
        using (EopDbContext contexto = CrearContexto())
        {
            Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
            presupuesto.Estado = estado;
            await contexto.SaveChangesAsync();
        }

        PublicarCotizacion();
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);

        string texto = TextoVisible(await LeerPaginaAsync(navegador, RutaResumen(_presupuestoId)));

        Assert.Contains("no podés modificarlo", texto);
        Assert.Contains("Volver al presupuesto", texto);
        Assert.DoesNotContain("Volver a editar", texto);
        Assert.DoesNotContain("Confirmar datos y continuar", texto);

        using EopDbContext comprobacion = CrearContexto();
        Assert.Equal(estado, (await comprobacion.Presupuestos.SingleAsync(p => p.Id == _presupuestoId)).Estado);
    }

    [FactConSqlServer]
    public async Task Resumen_DeUnPresupuestoInexistente_DevuelveNoEncontrado()
    {
        await using var fabrica = CrearFabrica();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);

        HttpResponseMessage respuesta = await navegador.GetAsync(RutaResumen(999999));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    private FabricaConEntraSimulado CrearFabrica() =>
        new(_cadenaConexion, servicios =>
            servicios.AddHttpClient<ClienteDatosUruguay>().ConfigurePrimaryHttpMessageHandler(() => _datosUruguay));

    private void PublicarCotizacion() =>
        _datosUruguay.ConPublicacion(_fechaPublicacion.ToString("yyyy-MM-dd"), 40m);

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

    private static string RutaElaboracion(int presupuestoId) => $"/ConceptosPresupuesto/Index/{presupuestoId}";

    private static async Task<string> LeerPaginaAsync(FabricaConEntraSimulado.Navegador navegador, string ruta)
    {
        HttpResponseMessage respuesta = await navegador.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    // El texto del contenido principal, sin etiquetas y con los espacios unificados. Así cada
    // comprobación puede leer una fila de la tabla como la lee una persona.
    private static string TextoVisible(string pagina)
    {
        string contenido = Regex.Match(pagina, "<main[^>]*>(.*)</main>", RegexOptions.Singleline).Groups[1].Value;
        string sinEtiquetas = Regex.Replace(contenido, "<[^>]+>", " ");
        return Regex.Replace(sinEtiquetas, @"\s+", " ");
    }

    private static Dictionary<string, string> CamposOcultos(string pantalla)
    {
        string Valor(string nombre) => Regex.Match(pantalla, $"name=\"{nombre}\" value=\"([^\"]*)\"").Groups[1].Value;

        return new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] =
                Regex.Match(pantalla, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value,
            ["esperabaCambiosPendientes"] = Valor("esperabaCambiosPendientes"),
            ["borradorId"] = Valor("borradorId"),
            ["versionBorrador"] = Valor("versionBorrador"),
            ["huellaEstadoBase"] = Valor("huellaEstadoBase")
        };
    }

    // Todo lo que el resumen podría llegar a tocar, en un solo texto para poder compararlo.
    private async Task<string> FotoDeLaBaseAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return JsonSerializer.Serialize(new
        {
            Presupuestos = await contexto.Presupuestos.AsNoTracking().OrderBy(p => p.Id).ToListAsync(),
            Conceptos = await contexto.ConceptosPresupuesto.AsNoTracking().OrderBy(c => c.Id).ToListAsync(),
            BaseDelMargen = await contexto.MargenesBaseTipo.AsNoTracking()
                .OrderBy(b => b.ConceptoPresupuestoId).ThenBy(b => b.TipoConceptoId).ToListAsync(),
            Materiales = await contexto.Materiales.AsNoTracking().OrderBy(m => m.Id).ToListAsync(),
            Referencias = await contexto.MaterialProveedores.AsNoTracking().OrderBy(r => r.Id).ToListAsync()
        });
    }
}
