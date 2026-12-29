using System.Globalization;
using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.DTOs.Materiales;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.Interfaces.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Consultas.Materiales;
using EOP.Gestion.Infrastructure.Consultas.Presupuestos;
using EOP.Gestion.WebApp.ViewModels.Presupuestos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web;
using EOP.Gestion.Core.Comun;


namespace EOP.Gestion.WebApp.Controllers;

public class ConceptosPresupuestoController : Controller
{
    // Cuántos materiales muestra cada página del selector de materiales.
    private const int MaterialesPorPagina = 10;

    // Con este tipo de contenido el navegador sabe que lo que llega es una planilla .xlsx.
    private const string TipoContenidoExcel =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly IRepositorioUsuarios _usuarios;
    private readonly IRepositorioConceptosPresupuesto _repositorio;
    private readonly IAlmacenBorradorPresupuesto _almacenBorrador;
    private readonly ISincronizadorBorradorPresupuesto _sincronizador;
    private readonly ConsultarConceptosPresupuesto _consultarConceptos;
    private readonly ConsultarMateriales _consultarMateriales;
    private readonly ConsultarPresupuestoDetalle _consultarDetalle;
    private readonly AgregarConceptoManual _agregarConcepto;
    private readonly SeleccionarMaterialDeConcepto _seleccionarMaterial;
    private readonly CambiarProveedorDeConcepto _cambiarProveedor;
    private readonly ActualizarReferenciaDeConcepto _actualizarReferencia;
    private readonly RegistrarMargen _registrarMargen;
    private readonly EditarConcepto _editarConcepto;
    private readonly EditarMargen _editarMargen;
    private readonly EliminarConcepto _eliminarConcepto;
    private readonly ActualizarRelevamiento _actualizarRelevamiento;
    private readonly CalcularTotalesPresupuesto _calcularTotales;
    private readonly GuardarBorradorPresupuesto _guardarBorrador;
    private readonly DescartarCambiosPresupuesto _descartarCambios;
    private readonly ConfirmarDatosPresupuesto _confirmarDatos;
    private readonly GenerarExcelPresupuesto _generarExcel;
    private readonly GuardarPdfComercialPresupuesto _guardarPdfComercial;
    private readonly EnviarARevisionInternaPresupuesto _enviarARevisionInterna;
    private readonly ILogger<ConceptosPresupuestoController> _logger;

    public ConceptosPresupuestoController(
        IRepositorioUsuarios usuarios,
        IRepositorioConceptosPresupuesto repositorio,
        IAlmacenBorradorPresupuesto almacenBorrador,
        ISincronizadorBorradorPresupuesto sincronizador,
        ConsultarConceptosPresupuesto consultarConceptos,
        ConsultarMateriales consultarMateriales,
        ConsultarPresupuestoDetalle consultarDetalle,
        AgregarConceptoManual agregarConcepto,
        SeleccionarMaterialDeConcepto seleccionarMaterial,
        CambiarProveedorDeConcepto cambiarProveedor,
        ActualizarReferenciaDeConcepto actualizarReferencia,
        RegistrarMargen registrarMargen,
        EditarConcepto editarConcepto,
        EditarMargen editarMargen,
        EliminarConcepto eliminarConcepto,
        ActualizarRelevamiento actualizarRelevamiento,
        GuardarBorradorPresupuesto guardarBorrador,
        DescartarCambiosPresupuesto descartarCambios,
        CalcularTotalesPresupuesto calcularTotales,
        ConfirmarDatosPresupuesto confirmarDatos,
        GenerarExcelPresupuesto generarExcel,
        GuardarPdfComercialPresupuesto guardarPdfComercial,
        EnviarARevisionInternaPresupuesto enviarARevisionInterna,
        ILogger<ConceptosPresupuestoController> logger)
    {
        _usuarios = usuarios;
        _repositorio = repositorio;
        _almacenBorrador = almacenBorrador;
        _sincronizador = sincronizador;
        _consultarConceptos = consultarConceptos;
        _consultarMateriales = consultarMateriales;
        _consultarDetalle = consultarDetalle;
        _agregarConcepto = agregarConcepto;
        _seleccionarMaterial = seleccionarMaterial;
        _cambiarProveedor = cambiarProveedor;
        _actualizarReferencia = actualizarReferencia;
        _registrarMargen = registrarMargen;
        _editarConcepto = editarConcepto;
        _editarMargen = editarMargen;
        _eliminarConcepto = eliminarConcepto;
        _actualizarRelevamiento = actualizarRelevamiento;
        _guardarBorrador = guardarBorrador;
        _descartarCambios = descartarCambios;
        _calcularTotales = calcularTotales;
        _confirmarDatos = confirmarDatos;
        _generarExcel = generarExcel;
        _guardarPdfComercial = guardarPdfComercial;
        _enviarARevisionInterna = enviarARevisionInterna;
        _logger = logger;
    }

    // UI-presupuestos: esta es la pantalla única del presupuesto. Desde el listado se entra
    // directo acá (ya no hay un paso intermedio de «Ver conceptos»): arriba se ve la información
    // general y abajo la tabla de conceptos. Los tres roles pueden consultarla; solo quien puede
    // editar ve las acciones de edición (US-001, US-003).
    [HttpGet]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> Index(
        int id,
        bool esperabaCambiosPendientes,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        bool puedeEditar = PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario);

        if (puedeEditar)
        {
            string? mensajePerdidaOConflicto = await ObtenerAvisoDeCambiosPendientesAsync(
                presupuesto.Id, usuario.Id, esperabaCambiosPendientes, cancellationToken);

            if (mensajePerdidaOConflicto != null)
            {
                TempData["MensajeError"] = mensajePerdidaOConflicto;
                return RedirectToAction(nameof(Index), new { id });
            }
        }

        return View(await PrepararPantallaAsync(
            presupuesto, usuario, new ConceptoManualViewModel(), cancellationToken));
    }

    // S3-T21 (US-013, RF-31): resumen técnico y económico del presupuesto, para revisarlo antes
    // de confirmar los datos. Es solamente una consulta: no guarda conceptos, no cambia el estado
    // del presupuesto y no modifica el catálogo.
    [HttpGet]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> Resumen(
        int id,
        bool esperabaCambiosPendientes,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        // El rol no alcanza: un Operador además tiene que ser el responsable (RNF-4, RF-73).
        if (!PermisosConceptosPresupuesto.PuedeConsultarResumen(presupuesto, usuario))
        {
            return Forbid();
        }

        bool puedeEditar = PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario);

        // Si el usuario venía con cambios sin guardar y ya no están, hay que avisarle antes de
        // mostrarle un resumen que no los incluye.
        if (puedeEditar)
        {
            string? mensajePerdidaOConflicto = await ObtenerAvisoDeCambiosPendientesAsync(
                presupuesto.Id, usuario.Id, esperabaCambiosPendientes, cancellationToken);

            if (mensajePerdidaOConflicto != null)
            {
                TempData["MensajeError"] = mensajePerdidaOConflicto;
                return RedirectToAction(nameof(Resumen), new { id });
            }
        }

        return View(await PrepararResumenAsync(
            presupuesto, usuario, puedeEditar, cancellationToken));
    }

    // S3-T23 (US-013, RF-31): «Confirmar datos y continuar». Guarda los cambios pendientes y
    // conserva los totales con su cotización, sin cambiar el estado del presupuesto.
    //
    // Del formulario solo llega qué estaba viendo el usuario (versión del borrador y cotización).
    // Los importes no viajan: el servidor los vuelve a calcular (RNF-10).
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> ConfirmarDatos(
        int id,
        bool esperabaCambiosPendientes,
        int versionBorrador,
        string? huellaEstadoBase,
        string? borradorId,
        string? cotizacionValor,
        string? cotizacionFecha,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        // Confirmar modifica el presupuesto: exige poder editarlo (rol, responsable y estado).
        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        var contextoEdicion = new ContextoEdicionBorrador(
            esperabaCambiosPendientes, versionBorrador, huellaEstadoBase, borradorId);

        CotizacionVistaDto? cotizacionVista = InterpretarCotizacionVista(cotizacionValor, cotizacionFecha);

        try
        {
            ResultadoAccionConfirmarDatos resultado = await _confirmarDatos.EjecutarAsync(
                id, contextoEdicion, cotizacionVista, usuario, cancellationToken);

            if (resultado.Estado == ResultadoConfirmarDatos.EdicionNoPermitida)
            {
                return Forbid();
            }

            if (resultado.Estado == ResultadoConfirmarDatos.Confirmado)
            {
                TempData["MensajeExito"] = "Los datos del presupuesto se confirmaron.";
                return RedirectToAction(nameof(Documentos), new { id });
            }

            TempData["MensajeError"] = resultado.MensajeError;
            return RedirectToAction(nameof(Resumen), new { id });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            // RNF-12: igual que al guardar el borrador, registramos solo el tipo de error.
            // La transacción se deshizo entera y los cambios pendientes siguen en la sesión.
            _logger.LogError(
                "No se pudieron confirmar los datos del presupuesto {PresupuestoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                id,
                excepcion.GetType().Name,
                HttpContext.TraceIdentifier);

            TempData["MensajeError"] =
                "No se pudieron confirmar los datos por un error inesperado. Tus cambios pendientes se conservaron para que puedas reintentar.";

            return RedirectToAction(nameof(Resumen), new { id });
        }
    }


    // S3-T23 (US-013): sección Documentos del presupuesto, a la que se llega al confirmar.
    // Es solamente una consulta. La ven los mismos usuarios que pueden consultar el resumen.
    // S4-T14: también muestra el nombre de la propuesta comercial asociada.
    [HttpGet]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> Documentos(
    int id,
    bool esperabaCambiosPendientes,
    CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);

        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(
            id, cancellationToken);

        if (presupuesto == null)
        {
            return NotFound();
        }

        if (!PermisosConceptosPresupuesto.PuedeConsultarResumen(
            presupuesto, usuario))
        {
            return Forbid();
        }

        // RNF-19: no se puede saltar la confirmación escribiendo la dirección a mano.
        DatosConfirmadosViewModel? datosConfirmados =
            DatosConfirmadosViewModel.Crear(presupuesto);

        if (datosConfirmados == null)
        {
            TempData["MensajeAdvertencia"] =
                "Para pasar a Documentos primero tenés que confirmar los datos del presupuesto.";

            return RedirectToAction(nameof(Resumen), new { id });
        }

        bool puedeEditar =
            PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario);

        bool tieneCambiosPendientes = false;

        if (puedeEditar)
        {
            string? mensajePerdidaOConflicto =
                await ObtenerAvisoDeCambiosPendientesAsync(
                    presupuesto.Id,
                    usuario.Id,
                    esperabaCambiosPendientes,
                    cancellationToken);

            if (mensajePerdidaOConflicto != null)
            {
                TempData["MensajeError"] = mensajePerdidaOConflicto;

                return RedirectToAction(nameof(Documentos), new { id });
            }

            (_, BorradorPresupuestoDto? borradorPendiente) =
                await ObtenerFilasActualesAsync(
                    presupuesto.Id,
                    usuario.Id,
                    puedeEditar,
                    cancellationToken);

            tieneCambiosPendientes = borradorPendiente != null;
        }

        // S4-T16 (US-017): el botón «Enviar a revisión interna» se muestra a quien tiene permiso
        // y se habilita solo si se cumplen las condiciones. El servidor vuelve a comprobar todo
        // al enviar, así que esto es solo para informar bien en pantalla.
        bool puedeEnviarARevision =
            PermisosConceptosPresupuesto.PuedeEnviarARevisionInterna(
                presupuesto, usuario);

        string? motivoRevisionNoDisponible = null;

        EstadoEnviarARevisionInterna? motivoDeRechazo =
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto);

        if (motivoDeRechazo != null)
        {
            motivoRevisionNoDisponible =
                EnviarARevisionInternaPresupuesto.ObtenerMensaje(
                    motivoDeRechazo.Value);
        }

        // S4-T17 (US-018): comprobamos si el usuario tiene permiso
        // para acceder al registro del envío comercial.
        bool puedeRegistrarEnvio =
            PermisosConceptosPresupuesto.PuedeRegistrarEnvio(usuario);

        // Comprobamos que el presupuesto esté en revisión interna
        // y que tenga un PDF comercial vigente.
        string? motivoEnvioNoDisponible =
            ReglasEnvioPresupuesto.ObtenerMotivoDeRechazo(presupuesto);

        return View(new DocumentosPresupuestoViewModel
        {
            PuedeRegistrarEnvio = puedeRegistrarEnvio,
            MotivoEnvioNoDisponible = motivoEnvioNoDisponible,
            PuedeEnviarARevisionInterna = puedeEnviarARevision,
            MotivoRevisionInternaNoDisponible = motivoRevisionNoDisponible,
            PresupuestoId = presupuesto.Id,

            Informacion = await ObtenerInformacionGeneralAsync(
                presupuesto.Id, cancellationToken),

            DatosConfirmados = datosConfirmados,
            PuedeEditar = puedeEditar,
            TieneCambiosPendientes = tieneCambiosPendientes,

            // Enviamos únicamente el nombre visible del PDF.
            // La referencia privada permanece en el servidor.
            NombrePdfComercial = presupuesto.NombrePdfComercial,
            PdfComercialDesactualizado = presupuesto.PdfComercialDesactualizado
        });
    }

    // S4-T17 (US-018, RF-33 y RF-34):
    // Permite acceder al registro del envío comercial.
    // Esta acción solo consulta información, no modifica
    // el estado del presupuesto ni registra el envío.
    // S4-T18: propone la fecha actual de Uruguay.
    [HttpGet]
    [Authorize(Roles = "Supervisor,Administrador")]
    public async Task<IActionResult> RegistrarEnvio(
        int id,
        [FromServices] TimeProvider reloj,
        CancellationToken cancellationToken)
    {
        DateOnly fechaActual = DateOnly.FromDateTime(
            ZonaHorariaUruguay.ConvertirUtcALocal(
                reloj.GetUtcNow().UtcDateTime));

        return await PrepararRegistroEnvioAsync(
            id,
            null,
            fechaActual,
            fechaActual,
            cancellationToken);
    }

    // S4-T18: preparamos la pantalla tanto al ingresar
    // por primera vez como cuando el registro se rechaza.
    private async Task<IActionResult> PrepararRegistroEnvioAsync(
        int id,
        MedioEnvioPresupuesto? medioEnvio,
        DateOnly? fechaEnvio,
        DateOnly fechaActual,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);

        if (usuario == null)
        {
            return Forbid();
        }

        if (!PermisosConceptosPresupuesto.PuedeRegistrarEnvio(usuario))
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(
            id, cancellationToken);

        if (presupuesto == null)
        {
            return NotFound();
        }

        // Comprobamos las condiciones en el servidor,
        // incluso si el usuario escribe la dirección a mano.
        string? motivoDeRechazo =
            ReglasEnvioPresupuesto.ObtenerMotivoDeRechazo(presupuesto);

        if (motivoDeRechazo != null)
        {
            TempData["MensajeAdvertencia"] = motivoDeRechazo;

            return RedirectToAction(nameof(Documentos), new { id });
        }

        PresupuestoDetalleDto informacion =
            await ObtenerInformacionGeneralAsync(
                presupuesto.Id, cancellationToken);

        // Generamos el enlace utilizando los datos guardados
        // del cliente y el nombre del proyecto del presupuesto.
        string? enlaceWhatsApp =
            GeneradorEnlaceWhatsAppPresupuesto.Generar(
                informacion.NumeroWhatsApp,
                informacion.NombreProyecto);

        // El usuario debe volver a confirmar expresamente
        // el envío después de corregir los datos.
        ModelState.Remove(
            nameof(RegistrarEnvioPresupuestoViewModel.EnvioConfirmado));

        return View(nameof(RegistrarEnvio),
            new RegistrarEnvioPresupuestoViewModel
            {
                PresupuestoId = presupuesto.Id,
                Informacion = informacion,
                NombrePdfComercial = presupuesto.NombrePdfComercial!,
                EnlaceWhatsApp = enlaceWhatsApp,
                FechaActual = fechaActual,
                FechaEnvio = fechaEnvio,
                MedioEnvio = medioEnvio,
                EnvioConfirmado = false
            });
    }

    // S4-T18 (US-018, RF-33, RF-34 y RF-36):
    // Registra el envío externo y confirma la revisión interna.
    // Solo se ejecuta cuando el usuario confirma el formulario.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Supervisor,Administrador")]
    public async Task<IActionResult> ConfirmarEnvio(
        int id,
        MedioEnvioPresupuesto? medioEnvio,
        DateOnly? fechaEnvio,
        bool envioConfirmado,
        [FromServices] RegistrarEnvioPresupuesto registrarEnvio,
        [FromServices] TimeProvider reloj,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);

        if (usuario == null
            || !PermisosConceptosPresupuesto.PuedeRegistrarEnvio(usuario))
        {
            return Forbid();
        }

        // Obtenemos la fecha actual en Uruguay,
        // independientemente de la zona horaria del servidor.
        DateOnly fechaActual = DateOnly.FromDateTime(
            ZonaHorariaUruguay.ConvertirUtcALocal(
                reloj.GetUtcNow().UtcDateTime));

        // Si los datos recibidos no tienen un formato válido,
        // no intentamos registrar el envío.
        if (!ModelState.IsValid)
        {
            TempData["MensajeError"] =
                "Revisá los datos ingresados para registrar el envío.";

            return await PrepararRegistroEnvioAsync(
                id,
                medioEnvio,
                fechaEnvio,
                fechaActual,
                cancellationToken);
        }

        try
        {
            ResultadoRegistroEnvioPresupuesto resultado =
                await registrarEnvio.EjecutarAsync(
                    id,
                    usuario,
                    medioEnvio,
                    fechaEnvio,
                    envioConfirmado,
                    cancellationToken);

            if (resultado.Estado ==
                EstadoRegistroEnvioPresupuesto.PresupuestoNoEncontrado)
            {
                return NotFound();
            }

            if (resultado.Estado ==
                EstadoRegistroEnvioPresupuesto.AccesoNoPermitido)
            {
                return Forbid();
            }

            if (resultado.Estado ==
                EstadoRegistroEnvioPresupuesto.Registrado)
            {
                TempData["MensajeExito"] =
                    "La revisión interna quedó confirmada y el envío comercial se registró correctamente.";

                return RedirectToAction(nameof(Documentos), new { id });
            }

            TempData["MensajeError"] = resultado.MensajeError;

            // Conservamos el medio y la fecha ingresados
            // para que el usuario pueda corregirlos.
            return await PrepararRegistroEnvioAsync(
                id,
                medioEnvio,
                fechaEnvio,
                fechaActual,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            // RNF-12: registramos únicamente información técnica,
            // sin exponer datos sensibles ni detalles internos.
            _logger.LogError(
                "No se pudo registrar el envío del presupuesto {PresupuestoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                id,
                excepcion.GetType().Name,
                HttpContext.TraceIdentifier);

            TempData["MensajeError"] =
                "No se pudo confirmar el resultado del registro. Volvé a consultar el presupuesto.";

            return RedirectToAction(nameof(Documentos), new { id });
        }
    }

    // S4-T20 (US-019, RF-35 y RF-73):
    // Abre la confirmación de la respuesta comercial
    // seleccionada por el usuario.
    // Esta acción solo consulta información.
    // No modifica el estado del presupuesto.
    [HttpGet]
    [Authorize(Roles = "Supervisor,Administrador")]
    public async Task<IActionResult> RegistrarRespuesta(
        int id,
        RespuestaClientePresupuesto? respuesta,
        CancellationToken cancellationToken)
    {
        Usuario? usuario =
            await ObtenerUsuarioAsync(cancellationToken);

        if (usuario == null)
        {
            return Forbid();
        }

        if (!PermisosConceptosPresupuesto.PuedeRegistrarRespuesta(usuario))
        {
            return Forbid();
        }

        if (!ModelState.IsValid
            || !respuesta.HasValue
            || !ReglasRespuestaPresupuesto.RespuestaEsValida(respuesta.Value))
        {
            return BadRequest("La respuesta seleccionada no es válida.");
        }

        Presupuesto? presupuesto =
            await _repositorio.ObtenerPresupuestoAsync(
                id,
                cancellationToken);

        if (presupuesto == null)
        {
            return NotFound();
        }

        if (!ReglasRespuestaPresupuesto.EstadoPermiteRegistrarRespuesta(
            presupuesto.Estado))
        {
            TempData["MensajeAdvertencia"] =
                "Solo se puede registrar una respuesta de un presupuesto enviado y pendiente de respuesta del cliente.";

            return RedirectToAction(
                "Index",
                "Presupuestos");
        }

        PresupuestoDetalleDto informacion =
            await ObtenerInformacionGeneralAsync(
                presupuesto.Id,
                cancellationToken);

        return View(new RegistrarRespuestaPresupuestoViewModel
        {
            PresupuestoId = presupuesto.Id,
            Informacion = informacion,
            Respuesta = respuesta.Value
        });
    }

    // S4-T20 (US-019, RF-35 y RF-73):
    // Registra la respuesta comercial después
    // de la confirmación explícita del usuario.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Supervisor,Administrador")]
    public async Task<IActionResult> ConfirmarRespuesta(
        int id,
        RespuestaClientePresupuesto? respuesta,
        MotivoRechazoPresupuesto? motivoRechazo,
        bool respuestaConfirmada,
        [FromServices] RegistrarRespuestaPresupuesto registrarRespuesta,
        CancellationToken cancellationToken)
    {
        Usuario? usuario =
            await ObtenerUsuarioAsync(cancellationToken);

        if (usuario == null
            || !PermisosConceptosPresupuesto.PuedeRegistrarRespuesta(usuario))
        {
            return Forbid();
        }

        // Si los parámetros recibidos son inválidos,
        // no intentamos modificar el presupuesto.
        if (!ModelState.IsValid)
        {
            TempData["MensajeError"] =
                "Revisá los datos ingresados para registrar la respuesta.";

            return RedirectToAction("Index", "Presupuestos");
        }

        try
        {
            ResultadoRegistroRespuestaPresupuesto resultado =
                await registrarRespuesta.EjecutarAsync(
                    id,
                    usuario,
                    respuesta,
                    motivoRechazo,
                    respuestaConfirmada,
                    cancellationToken);

            if (resultado.Estado ==
                EstadoRegistroRespuestaPresupuesto.PresupuestoNoEncontrado)
            {
                return NotFound();
            }

            if (resultado.Estado ==
                EstadoRegistroRespuestaPresupuesto.AccesoNoPermitido)
            {
                return Forbid();
            }

            // S4-T24 (RF-35 y RF-36):
            // Si detectamos que el presupuesto venció,
            // volvemos al listado sin permitir otra respuesta.
            if (resultado.Estado ==
                EstadoRegistroRespuestaPresupuesto.PresupuestoVencido)
            {
                TempData["MensajeAdvertencia"] =
                    "El presupuesto está vencido. No se puede registrar la respuesta del cliente.";

                return RedirectToAction("Index", "Presupuestos");
            }

            // Si la aprobación requiere crear un proyecto,
            // abrimos el formulario correspondiente.
            // Todavía no se modifica el presupuesto.
            if (resultado.Estado ==
                EstadoRegistroRespuestaPresupuesto.RequiereCrearProyecto)
            {
                return RedirectToAction(
                    "CrearDesdePresupuesto",
                    "Proyectos",
                    new { id });
            }

            if (resultado.Estado ==
                EstadoRegistroRespuestaPresupuesto.Registrada)
            {
                switch (respuesta)
                {
                    case RespuestaClientePresupuesto.Aprobar:

                        TempData["MensajeExito"] =
                            "El presupuesto fue aprobado correctamente.";

                        break;

                    case RespuestaClientePresupuesto.Rechazar:

                        TempData["MensajeExito"] =
                            "El rechazo del presupuesto se registró correctamente.";

                        break;

                    case RespuestaClientePresupuesto.SolicitudDeModificacion:

                        TempData["MensajeExito"] =
                            "La solicitud de modificación se registró correctamente.";

                        break;
                }

                return RedirectToAction("Index", "Presupuestos");
            }

            TempData["MensajeError"] =
                resultado.MensajeError
                ?? "No se pudo registrar la respuesta del cliente.";

            if (resultado.Estado ==
                    EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas
                && respuesta.HasValue
                && ReglasRespuestaPresupuesto.RespuestaEsValida(respuesta.Value))
            {
                return RedirectToAction(
                    nameof(RegistrarRespuesta),
                    new { id, respuesta = respuesta.Value });
            }

            return RedirectToAction("Index", "Presupuestos");
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            // RNF-12: registramos información técnica
            // sin exponer datos sensibles al usuario.
            _logger.LogError(
                "No se pudo registrar la respuesta del presupuesto {PresupuestoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                id,
                excepcion.GetType().Name,
                HttpContext.TraceIdentifier);

            TempData["MensajeError"] =
                "No se pudo confirmar el resultado del registro. Volvé a consultar el presupuesto.";

            return RedirectToAction("Index", "Presupuestos");
        }
    }

    // S4-T17 (US-018, RF-34, RNF-5):
    // Permite consultar o descargar el PDF comercial vigente
    // sin exponer la referencia privada del almacenamiento.
    [HttpGet]
    [Authorize(Roles = "Supervisor,Administrador")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ConsultarPdfComercial(
        int id,
        bool descargar,
        [FromServices] ConsultarPdfComercialPresupuesto consultarPdf,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);

        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        try
        {
            ResultadoConsultarPdfComercial resultado =
                await consultarPdf.EjecutarAsync(
                    id, usuario, cancellationToken);

            if (resultado.Estado ==
                EstadoConsultarPdfComercial.AccesoNoPermitido)
            {
                return Forbid();
            }

            if (resultado.Estado ==
                EstadoConsultarPdfComercial.PresupuestoNoEncontrado)
            {
                return NotFound();
            }

            if (resultado.Estado ==
                EstadoConsultarPdfComercial.ArchivoNoEncontrado)
            {
                return NotFound(resultado.MensajeError);
            }

            if (resultado.Estado !=
                EstadoConsultarPdfComercial.Disponible)
            {
                return Conflict(resultado.MensajeError);
            }

            Response.Headers["X-Content-Type-Options"] = "nosniff";

            // Si el usuario eligió descargar, devolvemos el PDF
            // con el nombre comercial que tiene guardado.
            if (descargar)
            {
                return File(
                    resultado.Archivo!.Contenido,
                    "application/pdf",
                    resultado.NombreArchivo);
            }

            // Si solamente quiere consultarlo, dejamos que
            // el navegador muestre el PDF.
            return File(
                resultado.Archivo!.Contenido,
                "application/pdf");
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            _logger.LogError(
                "No se pudo consultar el PDF comercial del presupuesto {PresupuestoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                id,
                excepcion.GetType().Name,
                HttpContext.TraceIdentifier);

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                "No se pudo recuperar la propuesta comercial. Intentá nuevamente.");
        }
    }




    // S4-T13, S4-T14 y S4-T15 (US-016, RF-44): recibimos la propuesta comercial,
    // comprobamos los permisos y el formato del archivo, lo guardamos
    // en el almacenamiento privado y lo asociamos al presupuesto.
    // Si el presupuesto ya tenía un PDF, el nuevo lo sustituye.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> ValidarPdf(
        int id,
        IFormFile? archivoPdf,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);

        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        try
        {
            // Abrimos el contenido del archivo y lo cerramos
            // automáticamente al finalizar la operación.
            using Stream? contenido = archivoPdf?.OpenReadStream();

            // No alcanza con ocultar el formulario.
            // El caso de uso comprueba los permisos y las validaciones
            // del archivo en el servidor antes de guardarlo.
            ResultadoGuardarPdfComercial resultado =
                await _guardarPdfComercial.EjecutarAsync(
                    id,
                    usuario,
                    archivoPdf?.FileName,
                    contenido,
                    cancellationToken);

            if (resultado.Estado ==
                EstadoGuardarPdfComercial.PresupuestoNoEncontrado)
            {
                return NotFound();
            }

            if (resultado.Estado ==
                EstadoGuardarPdfComercial.AccesoNoPermitido)
            {
                return Forbid();
            }

            if (resultado.Estado ==
                EstadoGuardarPdfComercial.SinDatosConfirmados)
            {
                TempData["MensajeAdvertencia"] = resultado.MensajeError;

                return RedirectToAction(nameof(Resumen), new { id });
            }

            // Solo mostramos un mensaje de éxito cuando el PDF
            // quedó almacenado y asociado correctamente.
            if (resultado.Estado == EstadoGuardarPdfComercial.Guardado)
            {
                TempData["MensajeExito"] =
                    "La propuesta comercial se guardó correctamente.";

                return RedirectToAction(nameof(Documentos), new { id });
            }

            // Si el archivo se guardó pero no pudimos confirmar su asociación,
            // registramos la referencia privada para su revisión técnica.
            // No mostramos esta información al usuario.
            if (resultado.Estado ==
                EstadoGuardarPdfComercial.AsociacionNoCompletada)
            {
                LogLevel nivel = LogLevel.Warning;

                if (resultado.TipoErrorAsociacion != null)
                {
                    nivel = LogLevel.Error;
                }

                _logger.Log(
                    nivel,
                    "No se pudo confirmar la asociación del PDF comercial del presupuesto {PresupuestoId}. Referencia: {Referencia}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                    id,
                    resultado.ReferenciaAsociacionNoConfirmada,
                    resultado.TipoErrorAsociacion ?? "CondicionesModificadas",
                    HttpContext.TraceIdentifier);

                // Si la solicitud fue cancelada, respetamos la cancelación
                // después de registrar la referencia para su revisión.
                cancellationToken.ThrowIfCancellationRequested();
            }

            TempData["MensajeError"] = resultado.MensajeError;

            return RedirectToAction(nameof(Documentos), new { id });
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            // RNF-12: registramos solamente el tipo de error,
            // sin exponer el contenido del archivo ni datos sensibles.
            _logger.LogError(
                "No se pudo guardar el PDF comercial del presupuesto {PresupuestoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                id,
                excepcion.GetType().Name,
                HttpContext.TraceIdentifier);

            TempData["MensajeError"] =
                "No se pudo guardar la propuesta comercial. Intentá nuevamente.";

            return RedirectToAction(nameof(Documentos), new { id });
        }
    }




    // S4-T16 (US-017, RF-32): «Enviar a revisión interna» desde Documentos. Solo cambia el estado a
    // Para revisión interna: no confirma la revisión ni envía nada al cliente (eso es US-018).
    //
    // No alcanza con ocultar el botón: el caso de uso comprueba en el servidor el rol, la
    // responsabilidad, el estado, los datos confirmados y el PDF vigente (RNF-4, RNF-10).
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> EnviarARevisionInterna(
        int id,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);

        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        try
        {
            ResultadoEnviarARevisionInterna resultado =
                await _enviarARevisionInterna.EjecutarAsync(id, usuario, cancellationToken);

            if (resultado.Estado == EstadoEnviarARevisionInterna.PresupuestoNoEncontrado)
            {
                return NotFound();
            }

            if (resultado.Estado == EstadoEnviarARevisionInterna.AccesoNoPermitido)
            {
                return Forbid();
            }

            if (resultado.Estado == EstadoEnviarARevisionInterna.Enviado)
            {
                TempData["MensajeExito"] =
                    "El presupuesto pasó a revisión interna. Todavía no se envió nada al cliente.";

                return RedirectToAction(nameof(Documentos), new { id });
            }

            if (resultado.Estado == EstadoEnviarARevisionInterna.SinDatosConfirmados)
            {
                TempData["MensajeAdvertencia"] = resultado.MensajeError;

                return RedirectToAction(nameof(Resumen), new { id });
            }

            if (resultado.Estado == EstadoEnviarARevisionInterna.ConfirmacionDesactualizada)
            {
                TempData["MensajeAdvertencia"] = resultado.MensajeError;

                return RedirectToAction(nameof(Resumen), new { id });
            }

            // Estado no permitido, PDF ausente o desactualizado, o el presupuesto cambió mientras tanto.
            TempData["MensajeError"] = resultado.MensajeError;

            return RedirectToAction(nameof(Documentos), new { id });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            // RNF-12: registramos solo el tipo de error. La transacción se deshizo entera,
            // así que el presupuesto conserva el estado que tenía.
            _logger.LogError(
                "No se pudo enviar a revisión interna el presupuesto {PresupuestoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                id,
                excepcion.GetType().Name,
                HttpContext.TraceIdentifier);

            TempData["MensajeError"] =
                "No se pudo enviar el presupuesto a revisión interna por un error inesperado. El estado no cambió; intentá nuevamente.";

            return RedirectToAction(nameof(Documentos), new { id });
        }
    }

    // S4-T11 (US-014, RF-38): «Generar Excel» desde Documentos. Es un GET porque solo consulta: no
    // cambia el presupuesto. El archivo se arma en memoria, se manda y no queda guardado en ningún lado.
    //
    // Los permisos y la confirmación actualizada los revisa el caso de uso, así que escribir la
    // dirección a mano no saltea nada. Si no se puede generar, respondemos con un código de error y
    // el motivo en texto, que descargar-excel.js muestra en la misma pantalla.
    // NoStore le pide al navegador que no se quede con una copia del archivo.
    [HttpGet]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DescargarExcel(int id, CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        try
        {
            ResultadoAccionGenerarExcel resultado = await _generarExcel.EjecutarAsync(
                id, usuario, cancellationToken);

            if (resultado.Estado == ResultadoGenerarExcel.Generado)
            {
                return File(resultado.Archivo!, TipoContenidoExcel, resultado.NombreArchivo);
            }

            if (resultado.Estado == ResultadoGenerarExcel.PresupuestoNoEncontrado)
            {
                return NotFound();
            }

            if (resultado.Estado == ResultadoGenerarExcel.AccesoNoPermitido)
            {
                return Forbid();
            }

            // Falta confirmar, la confirmación quedó vieja o los importes no se pueden exportar.
            return Conflict(resultado.MensajeError);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            // RNF-12: registramos solo el tipo de error, sin datos del presupuesto.
            _logger.LogError(
                "No se pudo generar el Excel del presupuesto {PresupuestoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                id,
                excepcion.GetType().Name,
                HttpContext.TraceIdentifier);

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                "No se pudo generar el Excel por un error inesperado. Intentá nuevamente.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> Agregar(
        int id,
        ConceptoManualViewModel entrada,
        bool esperabaCambiosPendientes,
        int versionBorrador,
        string? huellaEstadoBase,
        string? borradorId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);

        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(
            id, cancellationToken);

        if (presupuesto == null)
        {
            return NotFound();
        }

        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        decimal? cantidad = null;
        decimal? importe = null;
        decimal? porcentajeMargen = null;

        if (entrada.TipoId == TipoConcepto.MaterialId)
        {
            if (!ConceptoManualViewModel.InterpretarDecimal(
                entrada.Cantidad, out cantidad))
            {
                ModelState.AddModelError(
                    "Entrada.Cantidad",
                    "Ingresá una cantidad válida con hasta 10 decimales.");
            }
        }
        else if (entrada.TipoId == TipoConcepto.MargenId)
        {
            // S3-T07: el porcentaje se interpreta en el servidor.
            // Las reglas del porcentaje y de los tipos seleccionados
            // se comprueban después en el caso de uso RegistrarMargen.
            if (!ConceptoManualViewModel.InterpretarDecimal(
                entrada.PorcentajeMargen, out porcentajeMargen))
            {
                ModelState.AddModelError(
                    "Entrada.PorcentajeMargen",
                    "Ingresá un porcentaje válido.");
            }
        }
        else if (TipoConcepto.AdmiteImporteDirecto(entrada.TipoId))
        {
            if (!ConceptoManualViewModel.InterpretarDecimal(
                entrada.Importe, out importe))
            {
                ModelState.AddModelError(
                    "Entrada.Importe",
                    "Ingresá un importe válido con hasta 10 decimales.");
            }
        }

        var contextoEdicion = new ContextoEdicionBorrador(
            esperabaCambiosPendientes, versionBorrador, huellaEstadoBase, borradorId);

        if (ModelState.IsValid)
        {
            string? error;

            if (entrada.TipoId == TipoConcepto.MargenId)
            {
                // RF-27 + RF-05: el margen y su base se incorporan al borrador pendiente y se
                // persisten recién cuando el usuario presiona «Guardar borrador».
                error = await _registrarMargen.EjecutarAsync(
                    id,
                    porcentajeMargen,
                    entrada.TiposBaseSeleccionados,
                    usuario,
                    cancellationToken,
                    contextoEdicion);
            }
            else
            {
                // RF-05: el concepto se incorpora al borrador pendiente hasta guardar explícitamente.
                error = await _agregarConcepto.EjecutarAsync(
                    id,
                    entrada.TipoId,
                    entrada.Descripcion,
                    importe,
                    entrada.Moneda,
                    entrada.ReferenciaId,
                    cantidad,
                    usuario,
                    cancellationToken,
                    contextoEdicion);
            }

            if (error == null)
            {
                if (entrada.TipoId == TipoConcepto.MargenId)
                {
                    TempData["MensajeExito"] =
                        "El margen se agregó al borrador. Presioná Guardar borrador para confirmar los cambios.";
                }
                else
                {
                    TempData["MensajeExito"] =
                        "El concepto se agregó al borrador. Presioná Guardar borrador para confirmar los cambios.";
                }

                return RedirectToAction(nameof(Index), new { id });
            }

            // Si el borrador se perdió o quedó desactualizado por otra pestaña/usuario, redirigimos
            // a Index para mostrar el estado real vigente junto con el aviso claro al usuario.
            if (EsErrorDeEstadoBorrador(error))
            {
                TempData["MensajeError"] = error;
                return RedirectToAction(nameof(Index), new { id });
            }

            ModelState.AddModelError(string.Empty, error);
        }

        string? conflicto = await ObtenerConflictoDeEdicionAsync(
            id, usuario.Id, contextoEdicion, cancellationToken);

        if (conflicto != null)
        {
            TempData["MensajeError"] = conflicto;
            return RedirectToAction(nameof(Index), new { id });
        }

        // Volvemos a mostrar la pantalla con el modal «Agregar concepto» abierto y con lo que el
        // usuario escribió, así corrige el error sin tener que cargar todo de nuevo.
        return View(
            nameof(Index),
            await PrepararPantallaAsync(
                presupuesto,
                usuario,
                entrada,
                cancellationToken,
                contextoOriginal: contextoEdicion));
    }

    // S3-T37 (RF-30, US-012): edita una fila que ya está en el presupuesto. El cambio queda pendiente
    // en el borrador hasta «Guardar borrador». Los importes no viajan: cuando la pantalla se vuelve a
    // cargar, los subtotales, el margen y los totales se calculan con las filas actuales.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> EditarConcepto(
        int id,
        EdicionConceptoViewModel edicion,
        bool esperabaCambiosPendientes,
        int versionBorrador,
        string? huellaEstadoBase,
        string? borradorId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        // Leemos la fila solo para saber qué campos interpretar según su tipo. Si no está, seguimos
        // igual: el caso de uso informa el motivo (por ejemplo, que otra pestaña cambió el borrador).
        (FilaConceptoDto? fila, _) = await ObtenerFilaYEstadoAsync(
            id, edicion.ConceptoId, usuario.Id, cancellationToken);

        bool esMargen = fila != null && fila.TipoId == TipoConcepto.MargenId;

        decimal? cantidad = null;
        decimal? importe = null;
        decimal? porcentajeMargen = null;

        if (esMargen)
        {
            if (!ConceptoManualViewModel.InterpretarDecimal(edicion.PorcentajeMargen, out porcentajeMargen))
            {
                ModelState.AddModelError("Edicion.PorcentajeMargen", "Ingresá un porcentaje válido.");
            }
        }
        else if (fila != null && fila.TipoId == TipoConcepto.MaterialId)
        {
            if (!ConceptoManualViewModel.InterpretarDecimal(edicion.Cantidad, out cantidad))
            {
                ModelState.AddModelError(
                    "Edicion.Cantidad", "Ingresá una cantidad válida con hasta 10 decimales.");
            }
        }
        else if (fila != null)
        {
            if (!ConceptoManualViewModel.InterpretarDecimal(edicion.Importe, out importe))
            {
                ModelState.AddModelError(
                    "Edicion.Importe", "Ingresá un importe válido con hasta 10 decimales.");
            }
        }

        var contextoEdicion = new ContextoEdicionBorrador(
            esperabaCambiosPendientes, versionBorrador, huellaEstadoBase, borradorId);

        if (ModelState.IsValid)
        {
            string? error;

            if (esMargen)
            {
                error = await _editarMargen.EjecutarAsync(
                    id, edicion.ConceptoId, porcentajeMargen, edicion.TiposBaseSeleccionados,
                    usuario, cancellationToken, contextoEdicion);
            }
            else
            {
                var datos = new DatosEdicionConceptoDto(
                    cantidad, edicion.Descripcion, importe, edicion.Moneda);

                error = await _editarConcepto.EjecutarAsync(
                    id, edicion.ConceptoId, datos, usuario, cancellationToken, contextoEdicion);
            }

            if (error == null)
            {
                if (esMargen)
                {
                    TempData["MensajeExito"] =
                        "El margen se modificó en el borrador. Presioná Guardar borrador para confirmar los cambios.";
                }
                else
                {
                    TempData["MensajeExito"] =
                        "El concepto se modificó en el borrador. Presioná Guardar borrador para confirmar los cambios.";
                }

                return RedirectToAction(nameof(Index), new { id });
            }

            // Sin la fila no hay nada para volver a editar: mostramos el estado real y el motivo.
            if (fila == null || EsErrorDeEstadoBorrador(error))
            {
                TempData["MensajeError"] = error;
                return RedirectToAction(nameof(Index), new { id });
            }

            ModelState.AddModelError(string.Empty, error);
        }

        string? conflicto = await ObtenerConflictoDeEdicionAsync(
            id, usuario.Id, contextoEdicion, cancellationToken);

        if (conflicto != null)
        {
            TempData["MensajeError"] = conflicto;
            return RedirectToAction(nameof(Index), new { id });
        }

        // Volvemos a mostrar la pantalla con el modal «Editar concepto» abierto y con lo que el
        // usuario escribió, así corrige sin cargar todo de nuevo.
        return View(
            nameof(Index),
            await PrepararPantallaAsync(
                presupuesto, usuario, new ConceptoManualViewModel(), cancellationToken, edicion, contextoEdicion));
    }

    // S6-T01 (US-004, RF-06): anota en el borrador las observaciones escritas del relevamiento.
    // Igual que con los conceptos, recién «Guardar borrador» las lleva a la base.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> ActualizarRelevamiento(
        int id,
        string? textoRelevamiento,
        bool esperabaCambiosPendientes,
        int versionBorrador,
        string? huellaEstadoBase,
        string? borradorId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        var contextoEdicion = new ContextoEdicionBorrador(
            esperabaCambiosPendientes, versionBorrador, huellaEstadoBase, borradorId);

        string? error = await _actualizarRelevamiento.EjecutarAsync(
            id, textoRelevamiento, usuario, cancellationToken, contextoEdicion);

        if (error == null)
        {
            TempData["MensajeExito"] =
                "El relevamiento se modificó en el borrador. Presioná Guardar borrador para confirmar los cambios.";
            return RedirectToAction(nameof(Index), new { id });
        }

        ModelState.AddModelError(string.Empty, error);

        string textoEscrito = "";
        if (textoRelevamiento != null)
        {
            textoEscrito = textoRelevamiento;
        }

        // Ante cualquier error volvemos a abrir el diálogo en vez de redirigir: el relevamiento puede
        // ser largo y no queremos que el usuario pierda lo que escribió. El formulario conserva el
        // contexto original, así un reintento nunca pisa lo que se haya cambiado en otra pestaña.
        return View(
            nameof(Index),
            await PrepararPantallaAsync(
                presupuesto,
                usuario,
                new ConceptoManualViewModel(),
                cancellationToken,
                contextoOriginal: contextoEdicion,
                relevamientoRechazado: textoEscrito));
    }

    // S3-T37: quita una fila del presupuesto. Se llega desde el diálogo de confirmación, que manda
    // confirmar = true. Tampoco toca SQL Server hasta «Guardar borrador», ni el catálogo nunca.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> EliminarConcepto(
        int id,
        int conceptoId,
        bool confirmar,
        bool esperabaCambiosPendientes,
        int versionBorrador,
        string? huellaEstadoBase,
        string? borradorId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        var contextoEdicion = new ContextoEdicionBorrador(
            esperabaCambiosPendientes, versionBorrador, huellaEstadoBase, borradorId);

        string? error = await _eliminarConcepto.EjecutarAsync(
            id, conceptoId, confirmar, usuario, cancellationToken, contextoEdicion);

        if (error != null)
        {
            TempData["MensajeError"] = error;
        }
        else if (conceptoId < 0)
        {
            // La fila todavía no estaba guardada, así que su eliminación no necesita guardarse.
            TempData["MensajeExito"] = "El concepto se eliminó del borrador.";
        }
        else
        {
            TempData["MensajeExito"] =
                "El concepto se eliminó del borrador. Presioná Guardar borrador para confirmar los cambios.";
        }

        return RedirectToAction(nameof(Index), new { id });
    }

    // US-003 (RF-05): guardado explícito de los cambios pendientes del borrador.
    // Solo esta acción persiste definitivamente los conceptos y el margen en SQL Server.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> GuardarBorrador(
        int id,
        bool esperabaCambiosPendientes,
        int versionBorrador,
        string? huellaEstadoBase,
        string? borradorId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        var contextoEdicion = new ContextoEdicionBorrador(
            esperabaCambiosPendientes, versionBorrador, huellaEstadoBase, borradorId);

        try
        {
            ResultadoAccionGuardarBorrador resultado = await _guardarBorrador.EjecutarAsync(
                id, contextoEdicion, usuario, cancellationToken);

            if (resultado.Estado == ResultadoGuardarBorrador.EdicionNoPermitida)
            {
                return Forbid();
            }

            if (resultado.GuardadoCorrectamente)
            {
                if (resultado.HuboCambiosGuardados)
                {
                    TempData["MensajeExito"] = "El borrador se guardó correctamente.";
                }
                else
                {
                    TempData["MensajeExito"] = "El borrador ya estaba guardado sin cambios pendientes.";
                }

                return RedirectToAction(nameof(Index), new { id });
            }

            TempData["MensajeError"] = resultado.MensajeError;
            return RedirectToAction(nameof(Index), new { id });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            // RNF-12: registramos solo el tipo de error y el identificador de solicitud,
            // sin datos personales ni mensajes crudos de SQL Server. Los cambios pendientes
            // quedan intactos en la sesión para que el usuario pueda reintentar.
            _logger.LogError(
                "No se pudo guardar el borrador del presupuesto {PresupuestoId}. Tipo de error: {TipoError}. Id de solicitud: {IdSolicitud}",
                id,
                excepcion.GetType().Name,
                HttpContext.TraceIdentifier);

            TempData["MensajeError"] =
                "No se pudo guardar el borrador por un error inesperado. Tus cambios pendientes se conservaron para que puedas reintentar.";

            return RedirectToAction(nameof(Index), new { id });
        }
    }

    // S3-T15 (US-003, RF-05): descarte voluntario de los cambios sin guardar del presupuesto.
    // Se llega acá desde el diálogo de confirmación de la pantalla (RNF-1). Solo borra el
    // borrador temporal de este usuario: los datos guardados en SQL Server no se tocan.
    //
    // versionBorrador y borradorId identifican el borrador que estaba viendo la pantalla. Si otra
    // pestaña lo cambió mientras tanto, el caso de uso no descarta nada y avisamos al usuario.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> DescartarCambios(
        int id,
        int versionBorrador,
        string? borradorId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        // No pedimos permiso de edición: descartar no modifica el presupuesto, solo limpia datos
        // temporales que pertenecen al propio usuario (ver DescartarCambiosPresupuesto).
        ResultadoAccionDescartarCambios resultado = await _descartarCambios.EjecutarAsync(
            id, borradorId, versionBorrador, usuario, cancellationToken);

        if (resultado.Estado == ResultadoDescartarCambios.Descartado)
        {
            TempData["MensajeExito"] = resultado.Mensaje;
        }
        else if (resultado.Estado == ResultadoDescartarCambios.SinCambiosPendientes)
        {
            TempData["MensajeAdvertencia"] = resultado.Mensaje;
        }
        else
        {
            TempData["MensajeError"] = resultado.Mensaje;
        }

        return RedirectToAction(nameof(Index), new { id });
    }

    // US-007: pantalla para buscar y elegir a mano el material de una fila de tipo Material.
    // Buscar solo lee el catálogo; no crea ni modifica nada (RF-12).
    // UI-presupuestos: la búsqueda ya no recarga esta pantalla. El selector de materiales trae el
    // listado y las referencias con CatalogoMateriales y ReferenciasMaterial (más abajo), igual
    // que el modal «Agregar concepto».
    [HttpGet]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> SeleccionarMaterial(
        int id,
        int conceptoId,
        bool esperabaCambiosPendientes,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        // Entrar a la pantalla también exige poder editar: Operador solo si es el responsable
        // y el presupuesto en un estado editable. Ocultar el botón en la tabla no alcanza (RNF-4).
        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        // Si se llegó con indicador de cambios pendientes o con un Id temporal negativo (< 0),
        // verificamos que el borrador siga presente antes de intentar mostrar la fila.
        if (esperabaCambiosPendientes || conceptoId < 0)
        {
            string? mensajePerdidaOConflicto = await _sincronizador.EjecutarConBloqueoAsync(
                usuario.Id,
                async () =>
                {
                    await _almacenBorrador.CargarAsync(cancellationToken);
                    return await ControladorEstadoBorrador.VerificarNavegacionConCambiosPendientesAsync(
                        id, usuario.Id, _repositorio, _almacenBorrador, cancellationToken);
                },
                cancellationToken);

            if (mensajePerdidaOConflicto != null)
            {
                TempData["MensajeError"] = mensajePerdidaOConflicto;
                return RedirectToAction(nameof(Index), new { id });
            }
        }

        (FilaConceptoDto? fila, BorradorPresupuestoDto? borrador) = await ObtenerFilaYEstadoAsync(
            id, conceptoId, usuario.Id, cancellationToken);

        if (fila == null)
        {
            return NotFound();
        }

        if (fila.TipoId != TipoConcepto.MaterialId)
        {
            TempData["MensajeError"] = "Solo se puede seleccionar un material en las filas de tipo Material.";
            return RedirectToAction(nameof(Index), new { id });
        }

        return View(await PrepararSeleccionAsync(presupuesto, borrador, fila, null, null, cancellationToken));
    }

    // US-007 + RF-05: aplica al borrador pendiente la referencia que el usuario eligió para la fila.
    // Sirve para vincular una fila sin material y para sustituir el material de una fila que ya lo tenía (RF-13).
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> AsignarMaterial(
        int id,
        int conceptoId,
        int? referenciaId,
        int? materialId,
        bool esperabaCambiosPendientes,
        int versionBorrador,
        string? huellaEstadoBase,
        string? borradorId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        var contextoEdicion = new ContextoEdicionBorrador(
            esperabaCambiosPendientes, versionBorrador, huellaEstadoBase, borradorId);

        string? error = await _seleccionarMaterial.EjecutarAsync(
            id, conceptoId, referenciaId, usuario, cancellationToken, contextoEdicion);
        if (error == null)
        {
            TempData["MensajeExito"] =
                "El material se asoció a la fila en el borrador. Presioná Guardar borrador para confirmar los cambios.";
            return RedirectToAction(nameof(Index), new { id });
        }

        if (EsErrorDeEstadoBorrador(error))
        {
            TempData["MensajeError"] = error;
            return RedirectToAction(nameof(Index), new { id });
        }

        (FilaConceptoDto? fila, BorradorPresupuestoDto? borrador) = await ObtenerFilaYEstadoAsync(
            id, conceptoId, usuario.Id, cancellationToken);
        if (fila == null)
        {
            TempData["MensajeError"] = error;
            return RedirectToAction(nameof(Index), new { id });
        }

        string? conflicto = await ObtenerConflictoDeEdicionAsync(
            id, usuario.Id, contextoEdicion, cancellationToken);

        if (conflicto != null)
        {
            TempData["MensajeError"] = conflicto;
            return RedirectToAction(nameof(Index), new { id });
        }

        // materialId y referenciaId solo sirven para que el selector vuelva a mostrar lo que el
        // usuario había elegido. No deciden nada: el caso de uso ya rechazó esa selección.
        ModelState.AddModelError(string.Empty, error);
        return View(nameof(SeleccionarMaterial), await PrepararSeleccionAsync(
            presupuesto, borrador, fila, materialId, referenciaId, cancellationToken, contextoEdicion));
    }

    // S3-T12 (US-010A, RF-20) + RF-05: el usuario eligió otra referencia de proveedor del material
    // que la fila ya tiene, desde el panel de referencias de S3-T11. El cambio queda pendiente en el
    // borrador hasta que el usuario presione «Guardar borrador».
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> CambiarProveedor(
        int id,
        int conceptoId,
        int? referenciaId,
        bool esperabaCambiosPendientes,
        int versionBorrador,
        string? huellaEstadoBase,
        string? borradorId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        // Mismo control que al abrir la pantalla: Operador solo si es el responsable y el
        // presupuesto está en un estado editable (RNF-4).
        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        var contextoEdicion = new ContextoEdicionBorrador(
            esperabaCambiosPendientes, versionBorrador, huellaEstadoBase, borradorId);

        string? error = await _cambiarProveedor.EjecutarAsync(
            id, conceptoId, referenciaId, usuario, cancellationToken, contextoEdicion);
        if (error == null)
        {
            TempData["MensajeExito"] =
                "El proveedor de la fila se actualizó en el borrador. Presioná Guardar borrador para confirmar los cambios.";
            return RedirectToAction(nameof(Index), new { id });
        }

        if (EsErrorDeEstadoBorrador(error))
        {
            TempData["MensajeError"] = error;
            return RedirectToAction(nameof(Index), new { id });
        }

        (FilaConceptoDto? fila, BorradorPresupuestoDto? borrador) = await ObtenerFilaYEstadoAsync(
            id, conceptoId, usuario.Id, cancellationToken);
        if (fila == null)
        {
            TempData["MensajeError"] = error;
            return RedirectToAction(nameof(Index), new { id });
        }

        string? conflicto = await ObtenerConflictoDeEdicionAsync(
            id, usuario.Id, contextoEdicion, cancellationToken);

        if (conflicto != null)
        {
            TempData["MensajeError"] = conflicto;
            return RedirectToAction(nameof(Index), new { id });
        }

        ModelState.AddModelError(string.Empty, error);
        return View(nameof(SeleccionarMaterial), await PrepararSeleccionAsync(
            presupuesto, borrador, fila, null, null, cancellationToken, contextoEdicion));
    }

    // S3-T12 (RF-020) + RF-05: el usuario pidió, y confirmó en el diálogo, que la fila vuelva a copiar
    // los valores vigentes de la referencia que ya tiene. El cambio queda pendiente en el borrador
    // hasta que el usuario presione «Guardar borrador».
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> ActualizarReferencia(
        int id,
        int conceptoId,
        bool confirmar,
        bool esperabaCambiosPendientes,
        int versionBorrador,
        string? huellaEstadoBase,
        string? borradorId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        // Un presupuesto aprobado o en cualquier estado no editable nunca se modifica (RNF-4).
        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        var contextoEdicion = new ContextoEdicionBorrador(
            esperabaCambiosPendientes, versionBorrador, huellaEstadoBase, borradorId);

        string? error = await _actualizarReferencia.EjecutarAsync(
            id, conceptoId, confirmar, usuario, cancellationToken, contextoEdicion);
        if (error == null)
        {
            TempData["MensajeExito"] =
                "Los valores de la fila se actualizaron en el borrador. Presioná Guardar borrador para confirmar los cambios.";
            return RedirectToAction(nameof(Index), new { id });
        }

        if (EsErrorDeEstadoBorrador(error))
        {
            TempData["MensajeError"] = error;
            return RedirectToAction(nameof(Index), new { id });
        }

        (FilaConceptoDto? fila, BorradorPresupuestoDto? borrador) = await ObtenerFilaYEstadoAsync(
            id, conceptoId, usuario.Id, cancellationToken);
        if (fila == null)
        {
            TempData["MensajeError"] = error;
            return RedirectToAction(nameof(Index), new { id });
        }

        string? conflicto = await ObtenerConflictoDeEdicionAsync(
            id, usuario.Id, contextoEdicion, cancellationToken);

        if (conflicto != null)
        {
            TempData["MensajeError"] = conflicto;
            return RedirectToAction(nameof(Index), new { id });
        }

        ModelState.AddModelError(string.Empty, error);
        return View(nameof(SeleccionarMaterial), await PrepararSeleccionAsync(
            presupuesto, borrador, fila, null, null, cancellationToken, contextoEdicion));
    }

    // UI-presupuestos (US-007, US-011): primer paso del selector de materiales. Devuelve un pedazo
    // de HTML (vista parcial) con una página del catálogo, que el selector inserta sin recargar la
    // pantalla. Sin texto de búsqueda muestra todos los materiales, ordenados por nombre.
    //
    // Reutiliza la misma consulta del Catálogo de Materiales (ConsultarMateriales). Solo lee: no
    // crea materiales ni toca precios ni proveedores (RF-12). Lo usan tanto el modal «Agregar
    // concepto» como la pantalla «Seleccionar material» de una fila.
    [HttpGet]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> CatalogoMateriales(
        int id,
        string? busqueda,
        int pagina,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        // El selector es parte de la edición: solo lo usa quien puede modificar el presupuesto (RNF-4).
        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        List<MaterialListadoDto> materiales = await _consultarMateriales.EjecutarAsync(
            busqueda, null, null, cancellationToken);

        // Paginamos en memoria sobre el resultado de la consulta del catálogo. El catálogo de EOP
        // es chico, así que alcanza y nos evita escribir otra consulta distinta a la del catálogo.
        int cantidadTotal = materiales.Count;
        int cantidadPaginas = (cantidadTotal + MaterialesPorPagina - 1) / MaterialesPorPagina;

        int paginaActual = pagina;
        if (paginaActual < 1)
        {
            paginaActual = 1;
        }
        else if (cantidadPaginas > 0 && paginaActual > cantidadPaginas)
        {
            paginaActual = cantidadPaginas;
        }

        List<MaterialListadoDto> materialesDeLaPagina = materiales
            .Skip((paginaActual - 1) * MaterialesPorPagina)
            .Take(MaterialesPorPagina)
            .ToList();

        var listado = new ListadoMaterialesSelectorViewModel
        {
            Busqueda = busqueda,
            Materiales = materialesDeLaPagina,
            PaginaActual = paginaActual,
            CantidadPaginas = cantidadPaginas,
            CantidadTotal = cantidadTotal,
            MaterialesPorPagina = MaterialesPorPagina
        };

        return PartialView("_ListadoMaterialesSelector", listado);
    }

    // UI-presupuestos (US-010A): segundo paso del selector. Muestra las referencias (proveedor,
    // precio, moneda y fecha de actualización) del material que el usuario eligió, para que elija
    // una expresamente. Ninguna viene marcada de antemano, aunque haya una sola (RF-19).
    //
    // - paraFila: true cuando el selector está en la pantalla «Seleccionar material» de una fila;
    //   cambia solo el nombre del campo que se envía (referenciaId en vez de Entrada.ReferenciaId).
    // - referenciaSeleccionadaId: lo que el usuario ya había elegido antes de que el servidor
    //   rechazara el envío, para no hacerlo elegir de nuevo.
    // - referenciaActualId: la referencia que la fila ya tiene; se muestra pero no se puede elegir.
    // Los tres son solo de presentación: las reglas las vuelve a comprobar el caso de uso al enviar.
    [HttpGet]
    [Authorize(Roles = "Operador,Supervisor,Administrador")]
    public async Task<IActionResult> ReferenciasMaterial(
        int id,
        int materialId,
        bool paraFila,
        int? referenciaSeleccionadaId,
        int? referenciaActualId,
        CancellationToken cancellationToken)
    {
        Usuario? usuario = await ObtenerUsuarioAsync(cancellationToken);
        if (usuario == null || !usuario.Activo)
        {
            return Forbid();
        }

        Presupuesto? presupuesto = await _repositorio.ObtenerPresupuestoAsync(id, cancellationToken);
        if (presupuesto == null)
        {
            return NotFound();
        }

        if (!PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario))
        {
            return Forbid();
        }

        // Es la misma consulta que usa el panel de referencias de S3-T11. Solo lee el catálogo.
        MaterialListadoDto? material = await _consultarMateriales.ObtenerConReferenciasAsync(
            materialId, cancellationToken);

        if (material == null)
        {
            return NotFound();
        }

        string nombreCampo = "Entrada.ReferenciaId";
        if (paraFila)
        {
            nombreCampo = "referenciaId";
        }

        var referencias = new ReferenciasMaterialSelectorViewModel
        {
            Material = material,
            NombreCampoReferencia = nombreCampo,
            ReferenciaSeleccionadaId = referenciaSeleccionadaId,
            ReferenciaActualId = referenciaActualId
        };

        return PartialView("_ReferenciasMaterialSelector", referencias);
    }

    // S3-T37: se llama antes de volver a mostrar un formulario que tenía datos inválidos.
    //
    // Un dato inválido se rechaza antes de mirar el borrador. Si en el medio otra pestaña u otro
    // usuario lo cambió, volver a mostrar el formulario como si nada dejaría que, al corregir el dato,
    // se pisara ese cambio sin avisar. Devuelve el aviso, o null si la pantalla sigue al día.
    private async Task<string?> ObtenerConflictoDeEdicionAsync(
        int presupuestoId, int usuarioId, ContextoEdicionBorrador contextoEdicion,
        CancellationToken cancellationToken)
    {
        return await _sincronizador.EjecutarConBloqueoAsync(
            usuarioId,
            async () =>
            {
                await _almacenBorrador.CargarAsync(cancellationToken);

                ResultadoVerificacionBorrador verificacion = await ControladorEstadoBorrador.PrepararParaEdicionAsync(
                    presupuestoId, usuarioId, contextoEdicion, _repositorio, _almacenBorrador, cancellationToken);

                return verificacion.MensajeError;
            },
            cancellationToken);
    }

    private static bool EsErrorDeEstadoBorrador(string error)
    {
        return string.Equals(error, MensajesBorradorPresupuesto.CambiosPendientesPerdidos, StringComparison.Ordinal)
            || string.Equals(error, MensajesBorradorPresupuesto.BorradorModificadoEnOtraPestana, StringComparison.Ordinal)
            || string.Equals(error, MensajesBorradorPresupuesto.PresupuestoModificadoSinPendientes, StringComparison.Ordinal)
            || string.Equals(error, MensajesBorradorPresupuesto.CambiosDescartadosEnOtraPestana, StringComparison.Ordinal);
    }

    // S3-T23: lee la cotización que la pantalla devuelve en los campos ocultos. Se escribe con
    // punto decimal y fecha ISO para no depender del idioma del servidor. Si falta o está mal
    // escrita devuelve null, y el caso de uso no confirma.
    private static CotizacionVistaDto? InterpretarCotizacionVista(string? valor, string? fecha)
    {
        if (!decimal.TryParse(
            valor, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal cotizacion))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(
            fecha, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly fechaPublicacion))
        {
            return null;
        }

        return new CotizacionVistaDto(cotizacion, fechaPublicacion);
    }

    private async Task<Usuario?> ObtenerUsuarioAsync(CancellationToken cancellationToken)
    {
        string? identidad = User.GetObjectId();
        if (string.IsNullOrWhiteSpace(identidad))
        {
            return null;
        }

        return await _usuarios.ObtenerPorIdentidadExternaAsync(identidad, cancellationToken);
    }

    // Lee el borrador y la fila bajo el sincronizador para asegurar una lectura consistente con
    // cualquier escritura o guardado concurrente de la misma sesión.
    private Task<(FilaConceptoDto? Fila, BorradorPresupuestoDto? Borrador)> ObtenerFilaYEstadoAsync(
        int presupuestoId, int conceptoId, int usuarioId, CancellationToken cancellationToken)
    {
        return _sincronizador.EjecutarConBloqueoAsync(
            usuarioId,
            async () =>
            {
                await _almacenBorrador.CargarAsync(cancellationToken);
                BorradorPresupuestoDto? borrador = _almacenBorrador.Obtener(presupuestoId, usuarioId);

                if (borrador != null)
                {
                    foreach (ConceptoBorradorDto concepto in borrador.Conceptos)
                    {
                        if (concepto.Id == conceptoId)
                        {
                            return (concepto.AFilaDto(), (BorradorPresupuestoDto?)borrador);
                        }
                    }

                    return ((FilaConceptoDto?)null, (BorradorPresupuestoDto?)borrador);
                }

                FilaConceptoDto? filaPersistida = await _consultarConceptos.ObtenerFilaAsync(
                    presupuestoId, conceptoId, cancellationToken);

                return (filaPersistida, (BorradorPresupuestoDto?)null);
            },
            cancellationToken);
    }

    private async Task<SeleccionarMaterialViewModel> PrepararSeleccionAsync(
        Presupuesto presupuesto,
        BorradorPresupuestoDto? borrador,
        FilaConceptoDto fila,
        int? materialElegidoId,
        int? referenciaElegidaId,
        CancellationToken cancellationToken,
        ContextoEdicionBorrador? contextoOriginal = null)
    {
        // UI-presupuestos: la búsqueda de materiales ya no se hace acá. La pantalla trae el
        // selector de materiales, que pide el listado y las referencias por su cuenta (ver
        // CatalogoMateriales y ReferenciasMaterial). Nada se preselecciona a partir del Concepto
        // detectado (RF-12): el usuario siempre elige expresamente.

        // S3-T11 (US-010A): si la fila ya tiene material, se traen sus referencias de precio para
        // mostrarlas sin que el usuario tenga que buscarlo de nuevo. Solo se lee el catálogo.
        MaterialListadoDto? materialActual = null;
        if (fila.MaterialId != null)
        {
            materialActual = await _consultarMateriales.ObtenerConReferenciasAsync(
                fila.MaterialId.Value, cancellationToken);
        }

        bool tieneCambiosPendientes = borrador != null && borrador.TieneCambiosPendientes;
        string? borradorId = tieneCambiosPendientes ? borrador!.BorradorId : null;
        int versionBorrador = tieneCambiosPendientes ? borrador!.Version : 0;
        string? huellaEstadoBase = tieneCambiosPendientes
            ? borrador!.HuellaEstadoBase
            : await _repositorio.ObtenerHuellaPersistidaAsync(presupuesto.Id, cancellationToken);

        // S3-T37: si volvemos por un error, el formulario sigue siendo el que el usuario abrió.
        if (contextoOriginal != null)
        {
            borradorId = contextoOriginal.BorradorIdEsperado;
            versionBorrador = contextoOriginal.VersionBorradorEsperada;
            huellaEstadoBase = contextoOriginal.HuellaEstadoBaseEsperada;
        }

        return new SeleccionarMaterialViewModel
        {
            PresupuestoId = presupuesto.Id,
            Codigo = presupuesto.Codigo,
            TieneCambiosPendientes = tieneCambiosPendientes,
            BorradorId = borradorId,
            VersionBorrador = versionBorrador,
            HuellaEstadoBase = huellaEstadoBase,
            Fila = fila,
            MaterialActual = materialActual,
            MaterialElegidoId = materialElegidoId,
            ReferenciaElegidaId = referenciaElegidaId
        };
    }

    // S3-T21: comprueba que los cambios sin guardar que el usuario esperaba ver sigan
    // disponibles. Devuelve el aviso que hay que mostrarle, o null si no hay nada que avisar.
    // La usan la pantalla de elaboración y el resumen.
    private async Task<string?> ObtenerAvisoDeCambiosPendientesAsync(
        int presupuestoId, int usuarioId, bool esperabaCambiosPendientes,
        CancellationToken cancellationToken)
    {
        // S3-T27-01: no alcanza con lo que diga la dirección. Al volver desde el listado o recargar
        // no viaja ningún parámetro, así que también miramos la marca de cambios pendientes.
        bool habiaCambiosPendientes = esperabaCambiosPendientes
            || _almacenBorrador.QuedoMarcaDeCambiosPendientes(presupuestoId, usuarioId);

        if (!habiaCambiosPendientes)
        {
            return null;
        }

        return await _sincronizador.EjecutarConBloqueoAsync(
            usuarioId,
            async () =>
            {
                await _almacenBorrador.CargarAsync(cancellationToken);
                return await ControladorEstadoBorrador.VerificarNavegacionConCambiosPendientesAsync(
                    presupuestoId, usuarioId, _repositorio, _almacenBorrador, cancellationToken);
            },
            cancellationToken);
    }

    private async Task<PresupuestoDetalleDto> ObtenerInformacionGeneralAsync(
        int presupuestoId, CancellationToken cancellationToken)
    {
        // UI-presupuestos: la información general (cliente, tipo de proyecto, responsable, fechas
        // y estado) se muestra arriba de la tabla. Es la misma consulta que usaba la pantalla de
        // detalle que se eliminó, así no duplicamos lógica.
        PresupuestoDetalleDto? informacion = await _consultarDetalle.EjecutarAsync(
            presupuestoId, cancellationToken);

        if (informacion == null)
        {
            // No debería pasar: el presupuesto existe porque lo acabamos de leer. Si igual pasa
            // (por ejemplo, se borró en el medio), preferimos cortar acá con un error claro.
            throw new InvalidOperationException(
                $"No se encontró la información general del presupuesto {presupuestoId}.");
        }

        return informacion;
    }

    // S3-T21: devuelve las filas con las que el usuario está trabajando. Si tiene cambios sin
    // guardar son las del borrador temporal; si no, las guardadas en la base. La pantalla de
    // elaboración y el resumen usan este mismo método para mostrar exactamente lo mismo.
    // BorradorPendiente queda en null cuando las filas salen de la base.
    private async Task<(List<FilaConceptoDto> Filas, BorradorPresupuestoDto? BorradorPendiente)>
        ObtenerFilasActualesAsync(
            int presupuestoId, int usuarioId, bool puedeEditar,
            CancellationToken cancellationToken)
    {
        // Solo mostramos cambios pendientes cuando el usuario sigue autorizado a editar el
        // presupuesto. En modo solo lectura siempre mostramos los datos efectivamente guardados.
        BorradorPresupuestoDto? borrador = null;
        if (puedeEditar)
        {
            borrador = await _sincronizador.EjecutarConBloqueoAsync(
                usuarioId,
                async () =>
                {
                    await _almacenBorrador.CargarAsync(cancellationToken);
                    return _almacenBorrador.Obtener(presupuestoId, usuarioId);
                },
                cancellationToken);
        }

        if (borrador != null && borrador.TieneCambiosPendientes)
        {
            var filasDelBorrador = new List<FilaConceptoDto>();
            foreach (ConceptoBorradorDto concepto in borrador.Conceptos)
            {
                filasDelBorrador.Add(concepto.AFilaDto());
            }

            return (filasDelBorrador, borrador);
        }

        List<FilaConceptoDto> filasGuardadas = await _consultarConceptos.ObtenerFilasAsync(
            presupuestoId, cancellationToken);

        return (filasGuardadas, null);
    }

    private async Task<ResumenPresupuestoViewModel> PrepararResumenAsync(
        Presupuesto presupuesto, Usuario usuario, bool puedeEditar,
        CancellationToken cancellationToken)
    {
        PresupuestoDetalleDto informacion = await ObtenerInformacionGeneralAsync(
            presupuesto.Id, cancellationToken);

        // S3-T23: la huella se lee antes que las filas. Si alguien guarda justo en el medio, la
        // huella queda más vieja que lo mostrado y la confirmación se rechaza (nunca al revés).
        string? huellaGuardada = null;
        if (puedeEditar)
        {
            huellaGuardada = await _repositorio.ObtenerHuellaPersistidaAsync(
                presupuesto.Id, cancellationToken);
        }

        (List<FilaConceptoDto> filas, BorradorPresupuestoDto? borradorPendiente) =
            await ObtenerFilasActualesAsync(
                presupuesto.Id, usuario.Id, puedeEditar, cancellationToken);

        string? borradorId = null;
        int versionBorrador = 0;
        string? huellaEstadoBase = huellaGuardada;

        if (borradorPendiente != null)
        {
            borradorId = borradorPendiente.BorradorId;
            versionBorrador = borradorPendiente.Version;
            huellaEstadoBase = borradorPendiente.HuellaEstadoBase;
        }

        decimal? totalUYU = null;
        decimal? totalUSD = null;
        Core.Comun.ImporteExacto? totalUYUExacto = null;
        Core.Comun.ImporteExacto? totalUSDExacto = null;
        string? mensajeErrorCotizacion = null;
        CotizacionUsd? cotizacionUtilizada = null;

        // Sin conceptos no hay nada para calcular, así que ni consultamos la cotización.
        if (filas.Count > 0)
        {
            // Es el mismo cálculo de la pantalla de elaboración: completa el subtotal del margen
            // dentro de la lista de filas y obtiene los totales con una única cotización.
            ResultadoCalculoTotales resultadoTotales = await _calcularTotales.EjecutarAsync(filas, cancellationToken);

            totalUYU = resultadoTotales.TotalUYU;
            totalUSD = resultadoTotales.TotalUSD;
            totalUYUExacto = resultadoTotales.TotalUYUExacto;
            totalUSDExacto = resultadoTotales.TotalUSDExacto;
            mensajeErrorCotizacion = resultadoTotales.MensajeError;
            cotizacionUtilizada = resultadoTotales.Cotizacion;
        }

        return new ResumenPresupuestoViewModel
        {
            PresupuestoId = presupuesto.Id,
            Informacion = informacion,
            PuedeEditar = puedeEditar,
            TieneCambiosPendientes = borradorPendiente != null,
            Filas = filas,
            SubtotalesPorTipo = AgrupadorSubtotalesPorTipo.Agrupar(filas),
            TotalUYU = totalUYU,
            TotalUSD = totalUSD,
            TotalUYUExacto = totalUYUExacto,
            TotalUSDExacto = totalUSDExacto,
            MensajeErrorCotizacion = mensajeErrorCotizacion,
            CotizacionUtilizada = cotizacionUtilizada,
            BorradorId = borradorId,
            VersionBorrador = versionBorrador,
            HuellaEstadoBase = huellaEstadoBase,
            DatosConfirmados = DatosConfirmadosViewModel.Crear(presupuesto)
        };
    }

    private async Task<ConceptosPresupuestoViewModel> PrepararPantallaAsync(
        Presupuesto presupuesto, Usuario usuario, ConceptoManualViewModel entrada,
        CancellationToken cancellationToken, EdicionConceptoViewModel? edicionRechazada = null,
        ContextoEdicionBorrador? contextoOriginal = null, string? relevamientoRechazado = null)
    {
        bool puedeAgregar = PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuario);

        PresupuestoDetalleDto informacion = await ObtenerInformacionGeneralAsync(
            presupuesto.Id, cancellationToken);

        (List<FilaConceptoDto> filas, BorradorPresupuestoDto? borradorPendiente) =
            await ObtenerFilasActualesAsync(
                presupuesto.Id, usuario.Id, puedeAgregar, cancellationToken);

        bool tieneCambiosPendientes = false;
        string? borradorId = null;
        int versionBorrador = 0;
        string? huellaEstadoBase = null;

        if (borradorPendiente != null)
        {
            tieneCambiosPendientes = true;
            borradorId = borradorPendiente.BorradorId;
            versionBorrador = borradorPendiente.Version;
            huellaEstadoBase = borradorPendiente.HuellaEstadoBase;
        }
        else if (puedeAgregar)
        {
            huellaEstadoBase = await _repositorio.ObtenerHuellaPersistidaAsync(
                presupuesto.Id, cancellationToken);
        }

        // S6-T01: con cambios pendientes mostramos el texto del borrador; si no, el guardado. Se lee
        // después de la huella: si alguien guarda justo en el medio, la edición se rechaza en vez de
        // pisar ese texto.
        string textoRelevamiento;
        if (borradorPendiente != null)
        {
            textoRelevamiento = borradorPendiente.TextoRelevamiento;
        }
        else
        {
            textoRelevamiento = await _consultarDetalle.ObtenerTextoRelevamientoAsync(
                presupuesto.Id, cancellationToken);
        }

        // S3-T37: si volvemos por un error, los formularios siguen siendo los que el usuario abrió. Si
        // les pusiéramos la versión actual, podría pisar lo que otra pestaña cambió mientras tanto.
        if (contextoOriginal != null)
        {
            borradorId = contextoOriginal.BorradorIdEsperado;
            versionBorrador = contextoOriginal.VersionBorradorEsperada;
            huellaEstadoBase = contextoOriginal.HuellaEstadoBaseEsperada;
        }

        // Agrupamos los subtotales por tipo de concepto.
        // Los importes en USD y UYU se mantienen separados.
        var tiposBaseMargen = AgrupadorSubtotalesPorTipo.Agrupar(filas);

        // Calculamos el margen utilizando los subtotales actuales
        // y la cotización vigente cuando sea necesaria.
        // También calculamos los totales generales utilizando
        // la misma cotización para todas las conversiones.
        var resultadoTotales = await _calcularTotales.EjecutarAsync(filas, cancellationToken);

        // RF-27: un presupuesto puede tener como máximo un concepto Margen.
        // Si ya existe uno, no mostramos la opción de agregar otro.
        bool tieneMargen = filas.Any(fila =>
            fila.TipoId == TipoConcepto.MargenId);

        var tipos = new List<TipoConceptoOpcionDto>();

        if (puedeAgregar)
        {
            var tiposRegistrados = await _consultarConceptos.ObtenerTiposAsync(cancellationToken);

            // Mostramos los tipos normales y habilitamos Margen solamente
            // cuando todavía no existe y hay conceptos para usar como base.
            tipos = tiposRegistrados.Where(tipo =>
                tipo.Id == TipoConcepto.MaterialId
                || TipoConcepto.AdmiteImporteDirecto(tipo.Id)
                || (tipo.Id == TipoConcepto.MargenId
                    && !tieneMargen
                    && tiposBaseMargen.Count > 0))
                .ToList();
        }

        var pantalla = new ConceptosPresupuestoViewModel
        {
            PresupuestoId = presupuesto.Id,
            Codigo = presupuesto.Codigo,
            Informacion = informacion,
            PuedeAgregar = puedeAgregar,
            PuedeVerResumen = PermisosConceptosPresupuesto.PuedeConsultarResumen(presupuesto, usuario),
            MensajeErrorCotizacion = resultadoTotales.MensajeError,
            CotizacionUtilizada = resultadoTotales.Cotizacion,
            TotalUYU = resultadoTotales.TotalUYU,
            TotalUSD = resultadoTotales.TotalUSD,
            TotalUYUExacto = resultadoTotales.TotalUYUExacto,
            TotalUSDExacto = resultadoTotales.TotalUSDExacto,
            TieneCambiosPendientes = tieneCambiosPendientes,
            BorradorId = borradorId,
            VersionBorrador = versionBorrador,
            HuellaEstadoBase = huellaEstadoBase,
            Filas = filas,
            TiposBaseMargen = tiposBaseMargen,
            Tipos = tipos,
            Entrada = entrada,
            Edicion = edicionRechazada ?? new EdicionConceptoViewModel(),
            VolvioPorErrorDeEdicion = edicionRechazada != null,
            TextoRelevamiento = textoRelevamiento,
            TextoRelevamientoRechazado = relevamientoRechazado
        };

        // UI-presupuestos: los materiales del catálogo ya no se cargan acá. El modal «Agregar
        // concepto» los pide recién cuando el usuario elige el tipo Material (CatalogoMateriales),
        // así no consultamos todo el catálogo cada vez que se abre el presupuesto.

        return pantalla;
    }
}
