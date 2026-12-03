using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S3-T37 (RF-27, RF-30): cambia el porcentaje y los tipos base del margen que el presupuesto ya tiene.
//
// Edita la misma fila de siempre, así que el presupuesto sigue teniendo un único margen. El importe
// no se escribe ni se calcula acá: lo recalcula CalcularMargenPresupuesto con las filas actuales.
// Igual que el resto de los cambios, queda pendiente hasta «Guardar borrador» (RF-05).
public class EditarMargen
{
    private readonly IRepositorioConceptosPresupuesto _repositorio;
    private readonly IAlmacenBorradorPresupuesto _almacenBorrador;
    private readonly ISincronizadorBorradorPresupuesto _sincronizador;
    private readonly VerificarImportesBorrador _verificarImportes;

    public EditarMargen(
        IRepositorioConceptosPresupuesto repositorio,
        IAlmacenBorradorPresupuesto almacenBorrador,
        ISincronizadorBorradorPresupuesto sincronizador,
        VerificarImportesBorrador verificarImportes)
    {
        _repositorio = repositorio;
        _almacenBorrador = almacenBorrador;
        _sincronizador = sincronizador;
        _verificarImportes = verificarImportes;
    }

    // Devuelve null si el cambio quedó en el borrador, o el mensaje que hay que mostrarle al usuario.
    public async Task<string?> EjecutarAsync(
        int presupuestoId,
        int conceptoId,
        decimal? porcentaje,
        IReadOnlyCollection<int>? tiposBase,
        Usuario usuario,
        CancellationToken cancellationToken,
        ContextoEdicionBorrador? contextoEdicion = null)
    {
        ContextoEdicionBorrador contexto = contextoEdicion ?? ContextoEdicionBorrador.Inicial;

        return await _sincronizador.EjecutarConBloqueoAsync(
            usuario.Id,
            async () =>
            {
                await _almacenBorrador.CargarAsync(cancellationToken);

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
                BorradorPresupuestoDto borradorAnterior = borrador.Clonar();

                // Son las mismas reglas que al registrar el margen: porcentaje válido y al menos un
                // tipo. Van después de comprobar el borrador: si la pantalla quedó vieja, eso es lo
                // primero que el usuario tiene que saber.
                string? error = ValidadorBaseMargen.ObtenerError(porcentaje, tiposBase);

                if (error != null)
                {
                    return error;
                }

                ConceptoBorradorDto? margen = borrador.BuscarConcepto(conceptoId);
                if (margen == null)
                {
                    return "La fila que querés modificar ya no existe en el presupuesto.";
                }

                if (margen.TipoConceptoId != TipoConcepto.MargenId)
                {
                    return "El porcentaje y la base solo se pueden editar en el margen.";
                }

                // RF-27: la base solo puede tener tipos que estén ahora en el presupuesto.
                foreach (int tipoSeleccionado in tiposBase!)
                {
                    if (!borrador.TieneConceptosDeTipo(tipoSeleccionado))
                    {
                        return "Seleccioná tipos de concepto que estén presentes en el presupuesto.";
                    }
                }

                // SetEquals compara los dos grupos de tipos sin importar el orden.
                var tiposAnteriores = new HashSet<int>(margen.TiposBaseMargen);
                bool mismaBase = tiposAnteriores.SetEquals(tiposBase);

                if (mismaBase && margen.PorcentajeMargen == porcentaje)
                {
                    return "No cambiaste ningún dato del margen.";
                }

                margen.PorcentajeMargen = porcentaje!.Value;
                margen.TiposBaseMargen = new List<int>(tiposBase);

                if (!margen.EsNuevo)
                {
                    margen.FueModificado = true;
                }

                // S3-T37: si con este cambio los importes no se pueden calcular, salimos sin guardar nada.
                string? errorImportes = await _verificarImportes.ObtenerErrorAsync(
                    borradorAnterior, borrador, cancellationToken);

                if (errorImportes != null)
                {
                    return errorImportes;
                }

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
}
