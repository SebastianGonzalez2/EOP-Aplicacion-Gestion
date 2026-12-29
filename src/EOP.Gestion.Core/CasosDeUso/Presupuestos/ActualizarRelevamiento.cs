using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S6-T01 (US-004, RF-06): incorpora al borrador temporal el texto del relevamiento que escribió el
// usuario. Sigue el mismo recorrido que la edición de un concepto: se aplica sobre el borrador y
// recién llega a SQL Server cuando el usuario presiona «Guardar borrador» (RF-05).
public class ActualizarRelevamiento
{
    private readonly IRepositorioConceptosPresupuesto _repositorio;
    private readonly IAlmacenBorradorPresupuesto _almacenBorrador;
    private readonly ISincronizadorBorradorPresupuesto _sincronizador;
    private readonly TimeProvider _reloj;

    public ActualizarRelevamiento(
        IRepositorioConceptosPresupuesto repositorio,
        IAlmacenBorradorPresupuesto almacenBorrador,
        ISincronizadorBorradorPresupuesto sincronizador,
        TimeProvider reloj)
    {
        _repositorio = repositorio;
        _almacenBorrador = almacenBorrador;
        _sincronizador = sincronizador;
        _reloj = reloj;
    }

    // Devuelve null si el cambio quedó en el borrador, o el mensaje que hay que mostrarle al usuario.
    public async Task<string?> EjecutarAsync(
        int presupuestoId, string? texto, Usuario usuario,
        CancellationToken cancellationToken, ContextoEdicionBorrador? contextoEdicion = null)
    {
        ContextoEdicionBorrador contexto = contextoEdicion ?? ContextoEdicionBorrador.Inicial;

        return await _sincronizador.EjecutarConBloqueoAsync(
            usuario.Id,
            async () =>
            {
                await _almacenBorrador.CargarAsync(cancellationToken);

                // Verificamos permisos y estado editable en el servidor antes de modificar el borrador.
                bool puedeEditar = await _repositorio.PuedeEditarEnBaseAsync(
                    presupuestoId, usuario, cancellationToken);

                if (!puedeEditar)
                {
                    return "El presupuesto ya no está disponible para edición.";
                }

                ResultadoVerificacionBorrador verificacion = await ControladorEstadoBorrador.PrepararParaEdicionAsync(
                    presupuestoId, usuario.Id, contexto, _repositorio, _almacenBorrador, cancellationToken);

                if (verificacion.MensajeError != null || verificacion.BorradorParaEditar == null)
                {
                    return verificacion.MensajeError;
                }

                BorradorPresupuestoDto borrador = verificacion.BorradorParaEditar;
                string textoNuevo = Normalizar(texto);

                if (textoNuevo == borrador.TextoRelevamiento)
                {
                    return "No cambiaste el texto del relevamiento.";
                }

                borrador.TextoRelevamiento = textoNuevo;
                borrador.RelevamientoModificado = true;
                borrador.FechaModificacionRelevamientoUtc = _reloj.GetUtcNow().UtcDateTime;

                if (!verificacion.EsNuevoBorrador)
                {
                    borrador.IncrementarVersion();
                }

                _almacenBorrador.Guardar(presupuestoId, usuario.Id, borrador);
                await _almacenBorrador.ConfirmarAsync(cancellationToken);
                return null;
            },
            cancellationToken);
    }

    // El navegador manda los saltos de línea como \r\n: los unificamos para que el mismo texto no
    // parezca distinto. Si solo hay espacios o líneas vacías, es como no tener observaciones.
    private static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        return texto.Replace("\r\n", "\n");
    }
}
