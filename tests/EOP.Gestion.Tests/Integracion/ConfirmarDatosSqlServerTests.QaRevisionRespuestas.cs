using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Infrastructure.Integraciones.DatosUruguay;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EOP.Gestion.Tests.Integracion;

// S4-T33 (QA de US-017, US-018 y US-019; RF-32 a RF-36, RF-44, RF-73; RNF-1, RNF-4, RNF-5, RNF-10):
// registro del envío y respuestas del cliente por HTTP, con la aplicación real y SQL Server, en los
// escenarios que las pruebas de S4-T16 a S4-T24 cubrían solo con el caso de uso o el repositorio.
// Azure Blob Storage se reemplaza por AlmacenamientoPdfDePrueba.
public partial class ConfirmarDatosSqlServerTests
{
    private const string MensajeEnvioRegistrado =
        "La revisión interna quedó confirmada y el envío comercial se registró correctamente.";

    private const string MensajeFallaDelRegistro =
        "No se pudo confirmar el resultado del registro. Volvé a consultar el presupuesto.";

    private static string RutaRegistrarEnvio(int presupuestoId) => $"/ConceptosPresupuesto/RegistrarEnvio/{presupuestoId}";

    private static string RutaConfirmarEnvio(int presupuestoId) => $"/ConceptosPresupuesto/ConfirmarEnvio/{presupuestoId}";

    private static string RutaConfirmarRespuesta(int presupuestoId) => $"/ConceptosPresupuesto/ConfirmarRespuesta/{presupuestoId}";

    private static DateOnly HoyEnUruguay() =>
        DateOnly.FromDateTime(ZonaHorariaUruguay.ConvertirUtcALocal(DateTime.UtcNow));

    // ----- Registro del envío (US-018, RF-33, RF-34, RF-36) -----

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Supervisor, MedioEnvioPresupuesto.CorreoElectronico)]
    [InlineData(RolUsuario.Supervisor, MedioEnvioPresupuesto.WhatsApp)]
    [InlineData(RolUsuario.Administrador, MedioEnvioPresupuesto.CorreoElectronico)]
    [InlineData(RolUsuario.Administrador, MedioEnvioPresupuesto.WhatsApp)]
    public async Task RegistrarEnvio_DesdeLaPantalla_PasaAEnviadoSinTocarLoConfirmadoNiElPdf(
        RolUsuario rol, MedioEnvioPresupuesto medio)
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await LlevarARevisionInternaAsync(fabrica, rol);
        Presupuesto antes = await LeerPresupuestoAsync(_presupuestoId);
        string conceptosAntes = await FotoDeLosConceptosAsync();
        DateOnly hoy = HoyEnUruguay();

        var formulario = await LeerFormularioEnvioAsync(navegador);

        // Abrir el registro no confirma la revisión ni cambia el estado, y propone la fecha de hoy.
        Assert.Equal(EstadoPresupuesto.ParaRevisionInterna, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
        Assert.Contains($"value=\"{hoy:yyyy-MM-dd}\"", EtiquetaDelCampo(formulario.Pagina, "FechaEnvio"));

        formulario.Campos["MedioEnvio"] = medio.ToString();
        formulario.Campos["FechaEnvio"] = hoy.ToString("yyyy-MM-dd");
        formulario.Campos["EnvioConfirmado"] = "true";
        HttpResponseMessage respuesta = await navegador.PostAsync(formulario.Ruta, formulario.Campos);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(RutaDocumentos(_presupuestoId), respuesta.Headers.Location!.ToString());
        Assert.Contains(MensajeEnvioRegistrado, await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId)));

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, despues.Estado);
        Assert.Equal<MedioEnvioPresupuesto?>(medio, despues.MedioEnvio);
        Assert.Equal<DateOnly?>(hoy, despues.FechaEnvio);
        Assert.Equal<DateOnly?>(hoy.AddDays(antes.PlazoVigenciaDias), despues.FechaVencimiento);

        // Importes, cotización y PDF vigente quedan como estaban (RF-29, RF-44).
        Assert.Equal(antes.TotalUYUConfirmado, despues.TotalUYUConfirmado);
        Assert.Equal(antes.TotalUSDConfirmado, despues.TotalUSDConfirmado);
        Assert.Equal(antes.CotizacionConfirmada, despues.CotizacionConfirmada);
        Assert.Equal(antes.FechaCotizacionConfirmada, despues.FechaCotizacionConfirmada);
        Assert.Equal(antes.FechaConfirmacion, despues.FechaConfirmacion);
        Assert.False(despues.ConfirmacionDesactualizada);
        Assert.Equal(antes.ReferenciaPdfComercial, despues.ReferenciaPdfComercial);
        Assert.Equal(antes.NombrePdfComercial, despues.NombrePdfComercial);
        Assert.Equal(antes.FechaCargaPdfComercial, despues.FechaCargaPdfComercial);
        Assert.True(despues.PdfComercialVigente);
        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());

        // La aplicación no lee ni manda el PDF: el envío se hizo por fuera.
        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
        Assert.Equal(0, _almacenamientoPdf.CantidadLecturas);
    }

    // US-018, «abrir WhatsApp mediante Click to Chat», «abrir chat no confirma envío» y «cancelar
    // registro»; consideraciones 7.4: el mensaje lleva el nombre del proyecto y ningún enlace.
    [FactConSqlServer]
    public async Task RegistrarEnvio_AbrirWhatsAppYCancelar_NoRegistraNadaYElMensajeNoTieneEnlaces()
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await LlevarARevisionInternaAsync(fabrica);
        string antes = await FotoDelPresupuestoAsync();
        string referenciaPdf = (await LeerPresupuestoAsync(_presupuestoId)).ReferenciaPdfComercial!;

        string pagina = await LeerPaginaAsync(navegador, RutaRegistrarEnvio(_presupuestoId));

        Match enlace = Regex.Match(pagina, "href=\"(https://wa\\.me/[^\"]+)\"");
        Assert.True(enlace.Success, "La pantalla no ofrece abrir WhatsApp.");
        var direccion = new Uri(enlace.Groups[1].Value);
        Assert.Equal("/59899123456", direccion.AbsolutePath);
        Assert.StartsWith("?text=", direccion.Query);
        Assert.DoesNotContain("&", direccion.Query);

        string mensaje = Uri.UnescapeDataString(direccion.Query["?text=".Length..]);
        Assert.Equal(
            "Hola, te enviamos la propuesta comercial del proyecto Proyecto Confirmación. Quedamos a disposición.",
            mensaje);
        Assert.DoesNotMatch("(?i)https?://|www\\.|\\.pdf|ConsultarPdfComercial|propuestas-comerciales", mensaje);
        Assert.DoesNotContain(referenciaPdf, pagina);

        // Cancelar vuelve a Documentos: nada se registró.
        await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId));
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(0, _almacenamientoPdf.CantidadLecturas);
    }

    // RF-34 y US-018, «fecha de envío inválida»: solicitudes armadas a mano, salteando las
    // validaciones del navegador.
    [TheoryConSqlServer]
    [InlineData("CorreoElectronico", 0, false, "Confirmá que enviaste la propuesta comercial al cliente.")]
    [InlineData(null, 0, true, "Seleccioná un medio de envío válido.")]
    [InlineData("Fax", 0, true, "Revisá los datos ingresados para registrar el envío.")]
    [InlineData("99", 0, true, "Revisá los datos ingresados para registrar el envío.")]
    [InlineData("WhatsApp", null, true, "Ingresá la fecha del envío.")]
    [InlineData("WhatsApp", 1, true, "La fecha de envío no puede ser posterior a la fecha actual.")]
    [InlineData("WhatsApp", -1, true, "La fecha de envío no puede ser anterior a la carga del PDF comercial.")]
    public async Task ConfirmarEnvio_DatosInvalidos_NoRegistraNadaEInformaElMotivo(
        string? medio, int? diasDesdeHoy, bool confirmado, string mensajeEsperado)
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await LlevarARevisionInternaAsync(fabrica);
        string antes = await FotoDelPresupuestoAsync();
        string? fecha = diasDesdeHoy.HasValue ? HoyEnUruguay().AddDays(diasDesdeHoy.Value).ToString("yyyy-MM-dd") : null;

        HttpResponseMessage respuesta = await ConfirmarEnvioAManoAsync(navegador, medio, fecha, confirmado);

        // Vuelve a la pantalla del registro con el motivo y sin la confirmación marcada.
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        string pagina = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.Contains(mensajeEsperado, pagina);
        Assert.DoesNotContain("checked", EtiquetaDelCampo(pagina, "EnvioConfirmado", "checkbox"));
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // US-018, «sin PDF vigente o fuera de revisión interna»: ni la pantalla ni una solicitud directa
    // registran el envío de un presupuesto que no está en Para revisión interna.
    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.Borrador)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public async Task ConfirmarEnvio_FueraDeRevisionInterna_NoModificaElPresupuesto(EstadoPresupuesto estado)
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await LlevarARevisionInternaAsync(fabrica);
        await CambiarEstadoAsync(estado);
        string antes = await FotoDelPresupuestoAsync();

        HttpResponseMessage pantalla = await navegador.GetAsync(RutaRegistrarEnvio(_presupuestoId));
        Assert.Equal(HttpStatusCode.Redirect, pantalla.StatusCode);
        Assert.Equal(RutaDocumentos(_presupuestoId), pantalla.Headers.Location!.ToString());

        HttpResponseMessage respuesta = await ConfirmarEnvioAManoAsync(
            navegador, "WhatsApp", HoyEnUruguay().ToString("yyyy-MM-dd"), confirmado: true);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains(
            "El presupuesto debe estar en revisión interna.",
            await LeerPaginaAsync(navegador, respuesta.Headers.Location!.ToString()));
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // Reenviar el mismo formulario (doble clic o volver atrás) no pisa el primer registro.
    [FactConSqlServer]
    public async Task ConfirmarEnvio_ReenvioDelFormulario_ConservaElPrimerRegistro()
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await LlevarARevisionInternaAsync(fabrica);
        DateOnly hoy = HoyEnUruguay();
        var formulario = await LeerFormularioEnvioAsync(navegador);
        formulario.Campos["MedioEnvio"] = "WhatsApp";
        formulario.Campos["FechaEnvio"] = hoy.ToString("yyyy-MM-dd");
        formulario.Campos["EnvioConfirmado"] = "true";

        HttpResponseMessage primera = await navegador.PostAsync(formulario.Ruta, formulario.Campos);
        Assert.Contains(MensajeEnvioRegistrado, await LeerPaginaAsync(navegador, primera.Headers.Location!.ToString()));
        string registrado = await FotoDelPresupuestoAsync();

        formulario.Campos["MedioEnvio"] = "CorreoElectronico";
        HttpResponseMessage segunda = await navegador.PostAsync(formulario.Ruta, formulario.Campos);

        Assert.Equal(HttpStatusCode.Redirect, segunda.StatusCode);
        string pagina = await LeerPaginaAsync(navegador, segunda.Headers.Location!.ToString());
        Assert.Contains("El presupuesto debe estar en revisión interna.", pagina);
        Assert.DoesNotContain(MensajeEnvioRegistrado, pagina);
        Assert.Equal(registrado, await FotoDelPresupuestoAsync());
        Assert.Equal<MedioEnvioPresupuesto?>(
            MedioEnvioPresupuesto.WhatsApp, (await LeerPresupuestoAsync(_presupuestoId)).MedioEnvio);
    }

    // RF-73 y RNF-4: el Operador no registra envíos aunque sea Responsable, y un usuario inactivado
    // con la pantalla abierta tampoco.
    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, true, false)]
    [InlineData(RolUsuario.Operador, false, false)]
    [InlineData(RolUsuario.Supervisor, false, true)]
    [InlineData(RolUsuario.Administrador, false, true)]
    public async Task ConfirmarEnvio_SinPermisoOInactivado_NoRegistra(
        RolUsuario rol, bool esResponsable, bool inactivarConLaPantallaAbierta)
    {
        await using var fabrica = CrearFabricaPdf();
        await LlevarARevisionInternaAsync(fabrica, RolUsuario.Administrador);
        var navegador = await IniciarSesionAsync(fabrica, rol, esResponsable);
        string antes = await FotoDelPresupuestoAsync();
        string fecha = HoyEnUruguay().ToString("yyyy-MM-dd");
        HttpResponseMessage respuesta;

        if (inactivarConLaPantallaAbierta)
        {
            var formulario = await LeerFormularioEnvioAsync(navegador);
            Usuario usuario = await LeerUsuarioDeLaSesionAsync(rol);
            await fabrica.ModificarUsuarioAsync(usuario.Id, u => u.Activo = false);

            formulario.Campos["MedioEnvio"] = "CorreoElectronico";
            formulario.Campos["FechaEnvio"] = fecha;
            formulario.Campos["EnvioConfirmado"] = "true";
            respuesta = await navegador.PostAsync(formulario.Ruta, formulario.Campos);
        }
        else
        {
            HttpResponseMessage pantalla = await navegador.GetAsync(RutaRegistrarEnvio(_presupuestoId));
            Assert.Contains("/Cuenta/AccesoDenegado", pantalla.Headers.Location!.ToString());

            respuesta = await ConfirmarEnvioAManoAsync(navegador, "CorreoElectronico", fecha, confirmado: true);
            Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
        }

        Assert.NotEqual(RutaDocumentos(_presupuestoId), respuesta.Headers.Location?.ToString());
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(EstadoPresupuesto.ParaRevisionInterna, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    // Con la pantalla abierta, el Operador responsable guarda un cambio: el PDF deja de estar vigente
    // y el registro se rechaza con las condiciones que hay en la base en ese momento.
    [FactConSqlServer]
    public async Task ConfirmarEnvio_SiElPdfSeDesactualizaConLaPantallaAbierta_NoRegistraNada()
    {
        await using var fabrica = CrearFabricaPdf();
        var supervisor = await LlevarARevisionInternaAsync(fabrica);
        var formulario = await LeerFormularioEnvioAsync(supervisor);

        var operador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, esResponsable: true);
        await GuardarModificacionTecnicaAsync(operador);
        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).PdfComercialVigente);
        string antes = await FotoDelPresupuestoAsync();

        formulario.Campos["MedioEnvio"] = "WhatsApp";
        formulario.Campos["FechaEnvio"] = HoyEnUruguay().ToString("yyyy-MM-dd");
        formulario.Campos["EnvioConfirmado"] = "true";
        HttpResponseMessage respuesta = await supervisor.PostAsync(formulario.Ruta, formulario.Campos);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains(
            "El presupuesto debe tener un PDF comercial vigente.",
            await LeerPaginaAsync(supervisor, respuesta.Headers.Location!.ToString()));
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Null((await LeerPresupuestoAsync(_presupuestoId)).FechaEnvio);
    }

    [FactConSqlServer]
    public async Task ConfirmarEnvio_CuandoFallaSqlServer_NoQuedaNadaAMediasYSePuedeReintentar()
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await LlevarARevisionInternaAsync(fabrica);
        string antes = await FotoDelPresupuestoAsync();
        string fecha = HoyEnUruguay().ToString("yyyy-MM-dd");

        // Cualquier paso a Enviado va a fallar en la base.
        await EjecutarEnLaBaseAsync("ALTER TABLE Presupuestos ADD CONSTRAINT CK_Prueba_SinEnvio CHECK (Estado <> 3)");

        HttpResponseMessage respuesta = await ConfirmarEnvioDesdeLaPantallaAsync(navegador, "WhatsApp", fecha);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        string pagina = await LeerPaginaAsync(navegador, respuesta.Headers.Location!.ToString());
        Assert.Contains(MensajeFallaDelRegistro, pagina);
        Assert.DoesNotContain("CK_Prueba_SinEnvio", pagina);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());

        await EjecutarEnLaBaseAsync("ALTER TABLE Presupuestos DROP CONSTRAINT CK_Prueba_SinEnvio");

        respuesta = await ConfirmarEnvioDesdeLaPantallaAsync(navegador, "WhatsApp", fecha);

        Assert.Contains(MensajeEnvioRegistrado, await LeerPaginaAsync(navegador, respuesta.Headers.Location!.ToString()));
        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    // DT-11 (tope técnico resuelto en S4-T18): el plazo más largo que todavía da una fecha
    // representable se registra y SQL Server la guarda; uno más se rechaza sin error interno.
    [TheoryConSqlServer]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmarEnvio_PlazoEnElTopeTecnico_RegistraOInformaSinError(bool excedeElTope)
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await LlevarARevisionInternaAsync(fabrica);
        DateOnly hoy = HoyEnUruguay();
        int plazo = DateOnly.MaxValue.DayNumber - hoy.DayNumber + (excedeElTope ? 1 : 0);

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Presupuestos.Where(p => p.Id == _presupuestoId)
                .ExecuteUpdateAsync(c => c.SetProperty(p => p.PlazoVigenciaDias, plazo));
        }

        string antes = await FotoDelPresupuestoAsync();

        HttpResponseMessage respuesta = await ConfirmarEnvioDesdeLaPantallaAsync(
            navegador, "CorreoElectronico", hoy.ToString("yyyy-MM-dd"));

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);

        if (excedeElTope)
        {
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains(
                "El plazo de vigencia no permite calcular una fecha de vencimiento válida.",
                WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
            Assert.Equal(antes, await FotoDelPresupuestoAsync());
        }
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, despues.Estado);
            Assert.Equal<DateOnly?>(DateOnly.MaxValue, despues.FechaVencimiento);
        }
    }

    // RF-34 y AGENTS.md: «hoy» y el día de carga del PDF se toman en hora de Uruguay, no en UTC.
    // Son las 22:30 del 9/3 en Uruguay (ya 10/3 en UTC) y el PDF se cargó a las 23:00 del 1/3
    // en Uruguay (2/3 en UTC).
    [FactConSqlServer]
    public async Task ConfirmarEnvio_ComparaLasFechasEnElDiaDeUruguay()
    {
        await PrepararRevisionInternaAsync(new DateTime(2027, 3, 2, 2, 0, 0, DateTimeKind.Utc));

        await using var fabrica = CrearFabricaConReloj(new DateTimeOffset(2027, 3, 10, 1, 30, 0, TimeSpan.Zero));
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        string antes = await FotoDelPresupuestoAsync();

        var formulario = await LeerFormularioEnvioAsync(navegador);
        string campoFecha = EtiquetaDelCampo(formulario.Pagina, "FechaEnvio");
        Assert.Contains("value=\"2027-03-09\"", campoFecha);
        Assert.Contains("max=\"2027-03-09\"", campoFecha);

        HttpResponseMessage futura = await ConfirmarEnvioAManoAsync(navegador, "WhatsApp", "2027-03-10", confirmado: true);
        Assert.Contains(
            "La fecha de envío no puede ser posterior a la fecha actual.",
            WebUtility.HtmlDecode(await futura.Content.ReadAsStringAsync()));

        HttpResponseMessage anterior = await ConfirmarEnvioAManoAsync(navegador, "WhatsApp", "2027-02-28", confirmado: true);
        Assert.Contains(
            "La fecha de envío no puede ser anterior a la carga del PDF comercial.",
            WebUtility.HtmlDecode(await anterior.Content.ReadAsStringAsync()));
        Assert.Equal(antes, await FotoDelPresupuestoAsync());

        HttpResponseMessage valida = await ConfirmarEnvioAManoAsync(navegador, "WhatsApp", "2027-03-01", confirmado: true);

        Assert.Equal(HttpStatusCode.Redirect, valida.StatusCode);
        Presupuesto presupuesto = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, presupuesto.Estado);
        Assert.Equal<DateOnly?>(new DateOnly(2027, 3, 1), presupuesto.FechaEnvio);
        Assert.Equal<DateOnly?>(new DateOnly(2027, 3, 31), presupuesto.FechaVencimiento);
    }

    // ----- Respuestas del cliente (US-019, RF-35, RF-36) -----

    // «Confirmar rechazo con Motivo»: el motivo se consulta después y el Rechazado es final. Ni el
    // mismo formulario reenviado ni las otras acciones pedidas directamente lo cambian.
    [FactConSqlServer]
    public async Task Rechazar_EsEstadoFinalYElMotivoQuedaConsultable()
    {
        await PrepararRespuestaComercialAsync();
        await AsociarProyectoAlPresupuestoAsync();
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        var formulario = await LeerFormularioRespuestaAsync(navegador, RespuestaClientePresupuesto.Rechazar);
        formulario.Campos["MotivoRechazo"] = "PrecioElevado";
        formulario.Campos["respuestaConfirmada"] = "true";
        Assert.Equal(HttpStatusCode.Redirect, (await navegador.PostAsync(formulario.Ruta, formulario.Campos)).StatusCode);

        Presupuesto rechazado = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(EstadoPresupuesto.Rechazado, rechazado.Estado);
        Assert.Equal<MotivoRechazoPresupuesto?>(MotivoRechazoPresupuesto.PrecioElevado, rechazado.MotivoRechazo);
        Assert.Contains(
            "Motivo de rechazo Precio elevado",
            TextoVisible(await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId))));

        string foto = await FotoDelPresupuestoAsync();

        formulario.Campos["MotivoRechazo"] = "Otro";
        await navegador.PostAsync(formulario.Ruta, formulario.Campos);
        await ResponderAManoAsync(navegador, "Aprobar");
        await ResponderAManoAsync(navegador, "SolicitudDeModificacion");
        await EnviarARevisionInternaAsync(navegador);
        await ConfirmarEnvioAManoAsync(navegador, "WhatsApp", HoyEnUruguay().ToString("yyyy-MM-dd"), confirmado: true);

        Assert.Equal(foto, await FotoDelPresupuestoAsync());
        Assert.Equal(1, await ContarProyectosAsync());
        Assert.DoesNotContain("RegistrarRespuesta", await LeerPaginaAsync(navegador, "/Presupuestos"));
    }

    // Si la base falla, ni el estado ni el motivo ni la marca del PDF quedan a medias, y se puede
    // volver a intentar.
    [TheoryConSqlServer]
    [InlineData(RespuestaClientePresupuesto.Rechazar, EstadoPresupuesto.Rechazado)]
    [InlineData(RespuestaClientePresupuesto.SolicitudDeModificacion, EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    public async Task Responder_CuandoFallaSqlServer_NoQuedaNadaAMediasYSePuedeReintentar(
        RespuestaClientePresupuesto accion, EstadoPresupuesto estadoEsperado)
    {
        await PrepararRespuestaComercialAsync();
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        string antes = await FotoDelPresupuestoAsync();

        await EjecutarEnLaBaseAsync(
            $"ALTER TABLE Presupuestos ADD CONSTRAINT CK_Prueba_SinRespuesta CHECK (Estado <> {(int)estadoEsperado})");

        HttpResponseMessage respuesta = await ConfirmarRespuestaDesdeLaPantallaAsync(navegador, accion);

        Assert.Equal("/Presupuestos", respuesta.Headers.Location!.ToString());
        string pagina = await LeerPaginaAsync(navegador, "/Presupuestos");
        Assert.Contains(MensajeFallaDelRegistro, pagina);
        Assert.DoesNotContain("CK_Prueba_SinRespuesta", pagina);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());

        await EjecutarEnLaBaseAsync("ALTER TABLE Presupuestos DROP CONSTRAINT CK_Prueba_SinRespuesta");

        await ConfirmarRespuestaDesdeLaPantallaAsync(navegador, accion);

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(estadoEsperado, despues.Estado);
        Assert.Equal(accion == RespuestaClientePresupuesto.SolicitudDeModificacion, despues.PdfComercialDesactualizado);
    }

    [FactConSqlServer]
    public async Task SolicitudDeModificacion_SinConfirmacionExplicita_NoCambiaNada()
    {
        await PrepararRespuestaComercialAsync();
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        var formulario = await LeerFormularioRespuestaAsync(navegador, RespuestaClientePresupuesto.SolicitudDeModificacion);
        string antes = await FotoDelPresupuestoAsync();

        formulario.Campos.Remove("respuestaConfirmada");
        HttpResponseMessage respuesta = await navegador.PostAsync(formulario.Ruta, formulario.Campos);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains(
            "Debés confirmar la respuesta seleccionada.",
            await LeerPaginaAsync(navegador, respuesta.Headers.Location!.ToString()));
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.True((await LeerPresupuestoAsync(_presupuestoId)).PdfComercialVigente);
    }

    // US-019, «modificación», «reenviar después de modificar» y «reenviar sin modificaciones
    // económicas» (consideraciones 7.2), todo por la aplicación: del envío a la solicitud, la
    // edición, el PDF nuevo, la revisión y un nuevo envío.
    [TheoryConSqlServer]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SolicitudDeModificacion_RecorridoHastaUnNuevoEnvio(bool conCambiosEconomicos)
    {
        await using var fabrica = CrearFabricaPdf();
        var navegador = await LlevarARevisionInternaAsync(fabrica);
        string hoy = HoyEnUruguay().ToString("yyyy-MM-dd");
        await ConfirmarEnvioDesdeLaPantallaAsync(navegador, "WhatsApp", hoy);
        Assert.DoesNotContain(
            "id=\"formulario-guardar-borrador\"",
            await LeerPaginaAsync(navegador, $"/ConceptosPresupuesto/Index/{_presupuestoId}"));
        Presupuesto enviado = await LeerPresupuestoAsync(_presupuestoId);

        await ConfirmarRespuestaDesdeLaPantallaAsync(navegador, RespuestaClientePresupuesto.SolicitudDeModificacion);

        Presupuesto solicitado = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(EstadoPresupuesto.SolicitudDeModificacionDelCliente, solicitado.Estado);
        Assert.Equal(enviado.ReferenciaPdfComercial, solicitado.ReferenciaPdfComercial);
        Assert.False(solicitado.PdfComercialVigente);
        Assert.False(solicitado.ConfirmacionDesactualizada);

        // Vuelve a ser editable, pero no puede volver a revisión con el PDF que rechazó el cliente.
        Assert.Contains(
            "id=\"formulario-guardar-borrador\"",
            await LeerPaginaAsync(navegador, $"/ConceptosPresupuesto/Index/{_presupuestoId}"));
        Assert.False(BotonDeRevisionHabilitado(await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId))));
        Assert.Contains("tiene que haber una propuesta comercial PDF vigente", await EnviarARevisionYLeerPaginaAsync(navegador));

        if (conCambiosEconomicos)
        {
            await GuardarModificacionTecnicaAsync(navegador);

            // Sin reconfirmar no se acepta un PDF nuevo ni se puede volver a revisión.
            using (await EnviarPdfAsync(navegador, "Actualizada.pdf", PdfDePrueba.Crear()))
            {
            }

            Assert.Equal(enviado.ReferenciaPdfComercial, (await LeerPresupuestoAsync(_presupuestoId)).ReferenciaPdfComercial);
            Assert.Contains(
                "Confirmá nuevamente los datos del presupuesto antes de enviarlo a revisión interna.",
                await EnviarARevisionYLeerPaginaAsync(navegador));

            await ConfirmarNuevamenteAsync(navegador);
        }

        await LeerDestinoDelEnvioAsync(navegador, "Actualizada.pdf", PdfDePrueba.Crear());
        Assert.Contains("El presupuesto pasó a revisión interna.", await EnviarARevisionYLeerPaginaAsync(navegador));

        HttpResponseMessage nuevoEnvio = await ConfirmarEnvioDesdeLaPantallaAsync(navegador, "CorreoElectronico", hoy);
        Assert.Contains(MensajeEnvioRegistrado, await LeerPaginaAsync(navegador, nuevoEnvio.Headers.Location!.ToString()));

        Presupuesto reenviado = await LeerPresupuestoAsync(_presupuestoId);
        Assert.Equal(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, reenviado.Estado);
        Assert.Equal<MedioEnvioPresupuesto?>(MedioEnvioPresupuesto.CorreoElectronico, reenviado.MedioEnvio);
        Assert.NotEqual(enviado.ReferenciaPdfComercial, reenviado.ReferenciaPdfComercial);
        Assert.True(reenviado.PdfComercialVigente);

        if (conCambiosEconomicos)
        {
            Assert.Equal<decimal?>(6700m, reenviado.TotalUYUConfirmado);
            Assert.Equal<decimal?>(167.5m, reenviado.TotalUSDConfirmado);
        }
        else
        {
            // No se pidió reconfirmar: sigue la confirmación original.
            Assert.Equal(enviado.FechaConfirmacion, reenviado.FechaConfirmacion);
            Assert.Equal(enviado.TotalUYUConfirmado, reenviado.TotalUYUConfirmado);
        }
    }

    // RF-73 y RNF-4: el Operador no registra respuestas, sea o no Responsable; un Supervisor o
    // Administrador inactivado con la confirmación abierta, tampoco.
    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, true, false, RespuestaClientePresupuesto.Aprobar)]
    [InlineData(RolUsuario.Operador, true, false, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(RolUsuario.Operador, true, false, RespuestaClientePresupuesto.SolicitudDeModificacion)]
    [InlineData(RolUsuario.Operador, false, false, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(RolUsuario.Supervisor, false, true, RespuestaClientePresupuesto.Aprobar)]
    [InlineData(RolUsuario.Supervisor, false, true, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(RolUsuario.Administrador, false, true, RespuestaClientePresupuesto.SolicitudDeModificacion)]
    public async Task Responder_SinPermisoOInactivado_NoModificaElPresupuesto(
        RolUsuario rol, bool esResponsable, bool inactivarConLaConfirmacionAbierta, RespuestaClientePresupuesto accion)
    {
        await PrepararRespuestaComercialAsync();

        // Con proyecto asociado, una aprobación permitida pasaría directo a Aprobado.
        await AsociarProyectoAlPresupuestoAsync();
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarSesionAsync(fabrica, rol, esResponsable);
        string antes = await FotoDelPresupuestoAsync();

        if (inactivarConLaConfirmacionAbierta)
        {
            var formulario = await LeerFormularioRespuestaAsync(navegador, accion);
            Usuario usuario = await LeerUsuarioDeLaSesionAsync(rol);
            await fabrica.ModificarUsuarioAsync(usuario.Id, u => u.Activo = false);

            formulario.Campos["MotivoRechazo"] = accion == RespuestaClientePresupuesto.Rechazar ? "Otro" : "";
            formulario.Campos["respuestaConfirmada"] = "true";
            await navegador.PostAsync(formulario.Ruta, formulario.Campos);
        }
        else
        {
            HttpResponseMessage pantalla = await navegador.GetAsync(
                $"/ConceptosPresupuesto/RegistrarRespuesta/{_presupuestoId}?respuesta={accion}");
            Assert.Contains("/Cuenta/AccesoDenegado", pantalla.Headers.Location!.ToString());

            HttpResponseMessage respuesta = await ResponderAManoAsync(
                navegador, accion.ToString(), accion == RespuestaClientePresupuesto.Rechazar ? "Otro" : null);
            Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
        }

        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    // RF-35: las respuestas solo se registran desde Enviado / pendiente de respuesta del cliente.
    // Aprobar desde Vencido, Rechazado y Aprobado ya lo cubre S4-T23.
    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.Borrador, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(EstadoPresupuesto.Aprobado, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(EstadoPresupuesto.Rechazado, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(EstadoPresupuesto.Vencido, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(EstadoPresupuesto.Cancelado, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(EstadoPresupuesto.Borrador, RespuestaClientePresupuesto.SolicitudDeModificacion)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna, RespuestaClientePresupuesto.SolicitudDeModificacion)]
    [InlineData(EstadoPresupuesto.Aprobado, RespuestaClientePresupuesto.SolicitudDeModificacion)]
    [InlineData(EstadoPresupuesto.Rechazado, RespuestaClientePresupuesto.SolicitudDeModificacion)]
    [InlineData(EstadoPresupuesto.Vencido, RespuestaClientePresupuesto.SolicitudDeModificacion)]
    [InlineData(EstadoPresupuesto.Cancelado, RespuestaClientePresupuesto.SolicitudDeModificacion)]
    [InlineData(EstadoPresupuesto.Borrador, RespuestaClientePresupuesto.Aprobar)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna, RespuestaClientePresupuesto.Aprobar)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente, RespuestaClientePresupuesto.Aprobar)]
    [InlineData(EstadoPresupuesto.Cancelado, RespuestaClientePresupuesto.Aprobar)]
    public async Task Responder_EnUnEstadoNoPermitido_NoModificaElPresupuesto(
        EstadoPresupuesto estado, RespuestaClientePresupuesto accion)
    {
        await PrepararRespuestaComercialAsync();
        await AsociarProyectoAlPresupuestoAsync();
        await CambiarEstadoAsync(estado);
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        string antes = await FotoDelPresupuestoAsync();

        HttpResponseMessage pantalla = await navegador.GetAsync(
            $"/ConceptosPresupuesto/RegistrarRespuesta/{_presupuestoId}?respuesta={accion}");
        Assert.Equal("/Presupuestos", pantalla.Headers.Location!.ToString());

        HttpResponseMessage respuesta = await ResponderAManoAsync(
            navegador, accion.ToString(), accion == RespuestaClientePresupuesto.Rechazar ? "Otro" : null);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(1, await ContarProyectosAsync());
    }

    // Respuesta ya resuelta: con la confirmación abierta, otro usuario registra una respuesta antes.
    // La segunda no pisa la primera (estado, motivo y marca del PDF quedan como los dejó la primera).
    [TheoryConSqlServer]
    [InlineData(RespuestaClientePresupuesto.SolicitudDeModificacion, RespuestaClientePresupuesto.Rechazar)]
    [InlineData(RespuestaClientePresupuesto.Rechazar, RespuestaClientePresupuesto.SolicitudDeModificacion)]
    [InlineData(RespuestaClientePresupuesto.Rechazar, RespuestaClientePresupuesto.Aprobar)]
    [InlineData(RespuestaClientePresupuesto.Aprobar, RespuestaClientePresupuesto.Rechazar)]
    public async Task Responder_SiOtroUsuarioYaRespondio_NoPisaLaPrimeraRespuesta(
        RespuestaClientePresupuesto primera, RespuestaClientePresupuesto segunda)
    {
        await PrepararRespuestaComercialAsync();
        await AsociarProyectoAlPresupuestoAsync();
        await using var fabrica = CrearFabricaPdf();
        var demorado = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        var formularioDemorado = await LeerFormularioRespuestaAsync(demorado, segunda);

        var otro = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);
        await ConfirmarRespuestaDesdeLaPantallaAsync(otro, primera);
        string primeraRegistrada = await FotoDelPresupuestoAsync();
        Assert.NotEqual(
            EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, (await LeerPresupuestoAsync(_presupuestoId)).Estado);

        formularioDemorado.Campos["MotivoRechazo"] = segunda == RespuestaClientePresupuesto.Rechazar ? "Otro" : "";
        formularioDemorado.Campos["respuestaConfirmada"] = "true";
        HttpResponseMessage respuesta = await demorado.PostAsync(formularioDemorado.Ruta, formularioDemorado.Campos);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(primeraRegistrada, await FotoDelPresupuestoAsync());
    }

    // RNF-10: solicitudes armadas a mano que no podrían salir de la pantalla.
    [TheoryConSqlServer]
    [InlineData("99", null, true)]
    [InlineData("Cancelar", null, true)]
    [InlineData("Rechazar", "99", true)]
    [InlineData("Rechazar", "Inexistente", true)]
    [InlineData("SolicitudDeModificacion", "Otro", true)]
    [InlineData("Aprobar", "PrecioElevado", true)]
    [InlineData("Rechazar", "Otro", false)]
    public async Task Responder_SolicitudesDirectasInvalidas_NoModificanElPresupuesto(
        string respuesta, string? motivo, bool conTokenAntifalsificacion)
    {
        await PrepararRespuestaComercialAsync();
        await AsociarProyectoAlPresupuestoAsync();
        await using var fabrica = CrearFabricaPdf();
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);
        string antes = await FotoDelPresupuestoAsync();

        HttpResponseMessage resultado = await ResponderAManoAsync(navegador, respuesta, motivo, conTokenAntifalsificacion);

        Assert.Equal(conTokenAntifalsificacion ? HttpStatusCode.Redirect : HttpStatusCode.BadRequest, resultado.StatusCode);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // Consideraciones 7.3, complemento de ConfirmarRespuestaVencida_BloqueaOperacionYActualizaEstado
    // (medianoche del día del vencimiento): un segundo antes, en Uruguay todavía es el día anterior.
    [FactConSqlServer]
    public async Task Responder_UnSegundoAntesDeLaMedianocheDeUruguay_TodaviaNoEstaVencido()
    {
        await PrepararRespuestaComercialAsync();
        DateOnly vencimiento = (await LeerPresupuestoAsync(_presupuestoId)).FechaVencimiento!.Value;

        await using var fabrica = CrearFabricaConReloj(
            new DateTimeOffset(vencimiento.Year, vencimiento.Month, vencimiento.Day, 2, 59, 59, TimeSpan.Zero));
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        await ConfirmarRespuestaDesdeLaPantallaAsync(navegador, RespuestaClientePresupuesto.SolicitudDeModificacion);

        Assert.Equal(
            EstadoPresupuesto.SolicitudDeModificacionDelCliente, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    // ----- Ayudas -----

    private async Task<FabricaConEntraSimulado.Navegador> LlevarARevisionInternaAsync(
        FabricaConEntraSimulado fabrica, RolUsuario rol = RolUsuario.Supervisor)
    {
        var navegador = await IniciarConPdfVigenteAsync(fabrica, rol);
        await EnviarARevisionYLeerPaginaAsync(navegador);
        Assert.Equal(EstadoPresupuesto.ParaRevisionInterna, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
        return navegador;
    }

    // Deja el presupuesto en Para revisión interna con datos confirmados y un PDF cargado en ese momento.
    private async Task PrepararRevisionInternaAsync(DateTime cargaPdfUtc)
    {
        using EopDbContext contexto = CrearContexto();
        Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
        presupuesto.Estado = EstadoPresupuesto.ParaRevisionInterna;
        presupuesto.ConfirmarDatosEconomicos(
            6200m, 155m, 40m, DateOnly.FromDateTime(cargaPdfUtc).AddDays(-1), cargaPdfUtc.AddHours(-1));
        presupuesto.AsociarPdfComercial("propuestas-comerciales/revision-prueba.pdf", "Propuesta comercial.pdf", cargaPdfUtc);
        await contexto.SaveChangesAsync();
    }

    private FabricaConEntraSimulado CrearFabricaConReloj(DateTimeOffset instante) =>
        new(_cadenaConexion, servicios =>
        {
            servicios.AddSingleton<TimeProvider>(new RelojFijo(instante));
            servicios.AddHttpClient<ClienteDatosUruguay>().ConfigurePrimaryHttpMessageHandler(() => _datosUruguay);
            servicios.RemoveAll<IServicioAlmacenamiento>();
            servicios.AddSingleton<IServicioAlmacenamiento>(_almacenamientoPdf);
        });

    private async Task EjecutarEnLaBaseAsync(string sql)
    {
        using EopDbContext contexto = CrearContexto();
        await contexto.Database.ExecuteSqlRawAsync(sql);
    }

    // El formulario real de la pantalla de registro, con su token antifalsificación.
    private async Task<(string Ruta, Dictionary<string, string> Campos, string Pagina)> LeerFormularioEnvioAsync(
        FabricaConEntraSimulado.Navegador navegador)
    {
        string pagina = await LeerPaginaAsync(navegador, RutaRegistrarEnvio(_presupuestoId));
        Match formulario = Regex.Match(
            pagina, "<form\\b[^>]*\\baction=\"([^\"]*ConfirmarEnvio[^\"]*)\"[^>]*>(.*?)</form>", RegexOptions.Singleline);
        Assert.True(formulario.Success, "La pantalla no tiene el formulario de registro del envío.");

        string token = Regex.Match(
            EtiquetaDelCampo(formulario.Groups[2].Value, "__RequestVerificationToken"), "value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);

        return (formulario.Groups[1].Value, new Dictionary<string, string> { ["__RequestVerificationToken"] = token }, pagina);
    }

    private async Task<HttpResponseMessage> ConfirmarEnvioDesdeLaPantallaAsync(
        FabricaConEntraSimulado.Navegador navegador, string medio, string fecha)
    {
        var formulario = await LeerFormularioEnvioAsync(navegador);
        formulario.Campos["MedioEnvio"] = medio;
        formulario.Campos["FechaEnvio"] = fecha;
        formulario.Campos["EnvioConfirmado"] = "true";
        return await navegador.PostAsync(formulario.Ruta, formulario.Campos);
    }

    // Solicitud directa, sin pasar por la pantalla.
    private async Task<HttpResponseMessage> ConfirmarEnvioAManoAsync(
        FabricaConEntraSimulado.Navegador navegador, string? medio, string? fecha, bool confirmado)
    {
        var campos = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await navegador.ObtenerTokenAntifalsificacionAsync(),
            ["EnvioConfirmado"] = confirmado ? "true" : "false"
        };

        if (medio != null)
        {
            campos["MedioEnvio"] = medio;
        }

        if (fecha != null)
        {
            campos["FechaEnvio"] = fecha;
        }

        return await navegador.PostAsync(RutaConfirmarEnvio(_presupuestoId), campos);
    }

    private async Task<HttpResponseMessage> ConfirmarRespuestaDesdeLaPantallaAsync(
        FabricaConEntraSimulado.Navegador navegador, RespuestaClientePresupuesto accion)
    {
        var formulario = await LeerFormularioRespuestaAsync(navegador, accion);
        formulario.Campos["MotivoRechazo"] = accion == RespuestaClientePresupuesto.Rechazar ? "Otro" : "";
        formulario.Campos["respuestaConfirmada"] = "true";

        HttpResponseMessage respuesta = await navegador.PostAsync(formulario.Ruta, formulario.Campos);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return respuesta;
    }

    private async Task<HttpResponseMessage> ResponderAManoAsync(
        FabricaConEntraSimulado.Navegador navegador,
        string respuesta,
        string? motivo = null,
        bool conTokenAntifalsificacion = true)
    {
        var campos = new Dictionary<string, string>
        {
            ["Respuesta"] = respuesta,
            ["respuestaConfirmada"] = "true"
        };

        if (conTokenAntifalsificacion)
        {
            campos["__RequestVerificationToken"] = await navegador.ObtenerTokenAntifalsificacionAsync();
        }

        if (motivo != null)
        {
            campos["MotivoRechazo"] = motivo;
        }

        return await navegador.PostAsync(RutaConfirmarRespuesta(_presupuestoId), campos);
    }

    // La etiqueta <input> (o la primera de ese tipo) con ese name.
    private static string EtiquetaDelCampo(string html, string nombre, string? tipo = null) =>
        Regex.Matches(html, "<input\\b[^>]*>")
            .Select(etiqueta => etiqueta.Value)
            .First(etiqueta => etiqueta.Contains($"name=\"{nombre}\"")
                && (tipo == null || etiqueta.Contains($"type=\"{tipo}\"")));
}
