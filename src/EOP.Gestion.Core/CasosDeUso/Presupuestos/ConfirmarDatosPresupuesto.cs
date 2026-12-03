using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S3-T23 (US-013, RF-29, RF-31): «Confirmar datos y continuar» desde el resumen.
//
// El recorrido es:
// 1. Comprobar en la base que el usuario todavía puede editar este presupuesto.
// 2. Tomar los mismos datos que se ven en el resumen: el borrador temporal si hay cambios
//    pendientes, o lo guardado en SQL Server si no los hay.
// 3. Validar los conceptos y calcular los totales con la cotización vigente.
// 4. Comprobar que esa cotización sea la que el usuario estaba viendo.
// 5. Pedirle al repositorio que guarde los cambios pendientes y la confirmación en una sola
//    transacción: o se guarda todo, o no se guarda nada.
// 6. Recién después limpiar el borrador temporal.
//
// No cambia el estado del presupuesto ni escribe nada en el catálogo.
public class ConfirmarDatosPresupuesto
{
    public const string MensajeSinCotizacion =
        "No hay una cotización válida, así que no se pueden confirmar los datos. Podés guardar el borrador y confirmar más tarde.";

    public const string MensajeCotizacionModificada =
        "La cotización cambió desde que abriste el resumen. Revisá los totales actualizados y volvé a confirmar.";

    private readonly IRepositorioConceptosPresupuesto _repositorio;
    private readonly IAlmacenBorradorPresupuesto _almacenBorrador;
    private readonly ISincronizadorBorradorPresupuesto _sincronizador;
    private readonly CalcularTotalesPresupuesto _calcularTotales;
    private readonly TimeProvider _reloj;

    public ConfirmarDatosPresupuesto(
        IRepositorioConceptosPresupuesto repositorio,
        IAlmacenBorradorPresupuesto almacenBorrador,
        ISincronizadorBorradorPresupuesto sincronizador,
        CalcularTotalesPresupuesto calcularTotales,
        TimeProvider reloj)
    {
        _repositorio = repositorio;
        _almacenBorrador = almacenBorrador;
        _sincronizador = sincronizador;
        _calcularTotales = calcularTotales;
        _reloj = reloj;
    }

    // cotizacionVista es null cuando el resumen no pudo mostrar totales.
    public Task<ResultadoAccionConfirmarDatos> EjecutarAsync(
        int presupuestoId,
        ContextoEdicionBorrador contextoEdicion,
        CotizacionVistaDto? cotizacionVista,
        Usuario usuario,
        CancellationToken cancellationToken)
    {
        // Usamos el mismo bloqueo que «Guardar borrador», así dos pestañas del mismo usuario
        // no pueden guardar y confirmar al mismo tiempo.
        return _sincronizador.EjecutarConBloqueoAsync(
            usuario.Id,
            () => EjecutarDentroDelBloqueoAsync(
                presupuestoId, contextoEdicion, cotizacionVista, usuario, cancellationToken),
            cancellationToken);
    }

    private async Task<ResultadoAccionConfirmarDatos> EjecutarDentroDelBloqueoAsync(
        int presupuestoId,
        ContextoEdicionBorrador contextoEdicion,
        CotizacionVistaDto? cotizacionVista,
        Usuario usuario,
        CancellationToken cancellationToken)
    {
        await _almacenBorrador.CargarAsync(cancellationToken);

        // El permiso y el estado se revisan antes que nada, para no mostrarle datos del
        // presupuesto a quien no puede modificarlo (RNF-4, RF-73).
        bool puedeEditar = await _repositorio.PuedeEditarEnBaseAsync(
            presupuestoId, usuario, cancellationToken);

        if (!puedeEditar)
        {
            return EdicionNoPermitida();
        }

        // Aplicamos las mismas comprobaciones que al editar: si la pantalla quedó vieja (otra
        // pestaña, otro usuario o cambios temporales perdidos) no confirmamos nada.
        ResultadoVerificacionBorrador verificacion = await ControladorEstadoBorrador.PrepararParaEdicionAsync(
            presupuestoId, usuario.Id, contextoEdicion, _repositorio, _almacenBorrador, cancellationToken);

        if (verificacion.BorradorParaEditar == null)
        {
            // El controlador de estado pudo haber quitado la marca de cambios pendientes.
            await _almacenBorrador.ConfirmarAsync(cancellationToken);

            if (verificacion.ErrorEstado == ResultadoGuardarBorrador.EdicionNoPermitida)
            {
                return EdicionNoPermitida();
            }

            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.BorradorNoVigente, verificacion.MensajeError!);
        }

        BorradorPresupuestoDto borrador = verificacion.BorradorParaEditar;
        bool habiaCambiosPendientes = borrador.TieneCambiosPendientes;

        // Sin cambios pendientes, la huella es la única forma de saber que el usuario vio lo que
        // está guardado ahora. El resumen siempre la envía.
        if (!habiaCambiosPendientes && string.IsNullOrWhiteSpace(contextoEdicion.HuellaEstadoBaseEsperada))
        {
            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.ConflictoConcurrencia,
                MensajesBorradorPresupuesto.PresupuestoModificadoSinPendientes);
        }

        string? errorBorrador = ValidadorBorradorPresupuesto.ValidarBorrador(borrador);
        if (errorBorrador != null)
        {
            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.DatosInvalidos, errorBorrador);
        }

        var filas = new List<FilaConceptoDto>();
        foreach (ConceptoBorradorDto concepto in borrador.Conceptos)
        {
            filas.Add(concepto.AFilaDto());
        }

        string? errorConfirmacion = ValidadorConfirmacionPresupuesto.ObtenerError(filas);
        if (errorConfirmacion != null)
        {
            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.DatosInvalidos, errorConfirmacion);
        }

        // Es el mismo cálculo que usan la elaboración y el resumen: una sola cotización para el
        // margen y los totales, y redondeo recién al final (RF-29).
        ResultadoCalculoTotales totales = await _calcularTotales.EjecutarAsync(filas, cancellationToken);

        if (totales.Cotizacion == null)
        {
            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.CotizacionNoDisponible, MensajeSinCotizacion);
        }

        // S3-T37 (tercera auditoría): revisamos primero la cotización, para informar el motivo
        // exacto aunque también haya impedido calcular los totales (por ejemplo con 10^-28) o
        // haya perdido precisión al leer el JSON (por ejemplo 40,00000000000000000000000000001).
        string? errorDeCotizacion = ValidadorConfirmacionPresupuesto.ObtenerErrorDeCotizacion(
            totales.Cotizacion);

        if (errorDeCotizacion != null)
        {
            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.DatosInvalidos, errorDeCotizacion);
        }

        if (totales.TotalUYUExacto == null || totales.TotalUSDExacto == null)
        {
            string mensajeSinTotales = "No se pudieron calcular los totales. Revisá los conceptos del presupuesto.";
            if (!string.IsNullOrWhiteSpace(totales.MensajeError))
            {
                mensajeSinTotales = totales.MensajeError;
            }

            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.DatosInvalidos, mensajeSinTotales);
        }

        // S3-T37: antes de intentar guardar, comprobamos que los valores entren exactos en la base.
        string? errorDeGuardado = ValidadorConfirmacionPresupuesto.ObtenerErrorDeGuardado(
            totales.TotalUYUExacto, totales.TotalUSDExacto, totales.Cotizacion);

        if (errorDeGuardado != null)
        {
            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.DatosInvalidos, errorDeGuardado);
        }

        decimal totalUYUConfirmado = totales.TotalUYU!.Value;
        decimal totalUSDConfirmado = totales.TotalUSD!.Value;

        // No confirmamos importes que el usuario no vio: si entre que abrió el resumen y apretó
        // el botón cambió la cotización, primero tiene que revisar los totales nuevos.
        if (cotizacionVista == null
            || cotizacionVista.Valor != totales.Cotizacion.Valor
            || cotizacionVista.FechaPublicacion != totales.Cotizacion.FechaPublicacion)
        {
            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.CotizacionModificada, MensajeCotizacionModificada);
        }

        var datosConfirmacion = new DatosConfirmacionPresupuesto(
            totalUYUConfirmado,
            totalUSDConfirmado,
            totales.Cotizacion.Valor,
            totales.Cotizacion.FechaPublicacion,
            _reloj.GetUtcNow().UtcDateTime);

        ResultadoPersistenciaBorrador persistencia = await _repositorio.ConfirmarDatosSiPuedeEditarAsync(
            borrador, datosConfirmacion, usuario, cancellationToken);

        if (persistencia.Estado == ResultadoGuardarBorrador.EdicionNoPermitida)
        {
            return EdicionNoPermitida();
        }

        if (persistencia.Estado == ResultadoGuardarBorrador.ConflictoConcurrencia)
        {
            string mensajeConflicto = MensajesBorradorPresupuesto.PresupuestoModificadoSinPendientes;
            if (habiaCambiosPendientes)
            {
                mensajeConflicto = MensajesBorradorPresupuesto.PresupuestoModificadoConPendientesConservados;
            }

            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.ConflictoConcurrencia, mensajeConflicto);
        }

        if (persistencia.Estado != ResultadoGuardarBorrador.Guardado)
        {
            return ResultadoAccionConfirmarDatos.Error(
                ResultadoConfirmarDatos.DatosInvalidos,
                MensajesBorradorPresupuesto.ObtenerMensajeDeRechazo(persistencia.Estado));
        }

        // La base ya confirmó la transacción: ahora sí podemos limpiar los cambios temporales.
        // La huella se registra solo si había cambios, para que otra pestaña vieja se entere de
        // que se guardaron en lugar de pensar que se perdieron.
        _almacenBorrador.Eliminar(presupuestoId, usuario.Id);

        if (habiaCambiosPendientes && !string.IsNullOrWhiteSpace(persistencia.HuellaPersistida))
        {
            _almacenBorrador.RegistrarHuellaGuardada(presupuestoId, usuario.Id, persistencia.HuellaPersistida);
        }

        await _almacenBorrador.ConfirmarAsync(cancellationToken);

        return ResultadoAccionConfirmarDatos.Exito();
    }

    private static ResultadoAccionConfirmarDatos EdicionNoPermitida()
    {
        return ResultadoAccionConfirmarDatos.Error(
            ResultadoConfirmarDatos.EdicionNoPermitida,
            MensajesBorradorPresupuesto.ObtenerMensajeDeRechazo(ResultadoGuardarBorrador.EdicionNoPermitida));
    }
}
