using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S3-T37 (RF-30): quita una fila del presupuesto, incluido el margen.
//
// La fila sale del borrador pendiente. Si ya estaba guardada en SQL Server, se borra recién cuando
// el usuario presiona «Guardar borrador»; hasta entonces «Descartar cambios» la recupera.
//
// Solo se borra la fila del presupuesto: los materiales, los proveedores y las referencias de
// precio del catálogo no se tocan (RF-20, DT-11).
public class EliminarConcepto
{
    private readonly IRepositorioConceptosPresupuesto _repositorio;
    private readonly IAlmacenBorradorPresupuesto _almacenBorrador;
    private readonly ISincronizadorBorradorPresupuesto _sincronizador;
    private readonly VerificarImportesBorrador _verificarImportes;

    public EliminarConcepto(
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

    // Devuelve null si la fila se quitó, o el mensaje que hay que mostrarle al usuario.
    public async Task<string?> EjecutarAsync(
        int presupuestoId, int conceptoId, bool confirmado, Usuario usuario,
        CancellationToken cancellationToken, ContextoEdicionBorrador? contextoEdicion = null)
    {
        // Decisión del equipo para S3-T37: eliminar una fila pide confirmación explícita. El diálogo
        // es una comodidad; lo que vale es que el servidor rechaza un pedido sin confirmar.
        if (!confirmado)
        {
            return "Confirmá que querés eliminar el concepto del presupuesto.";
        }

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

                ConceptoBorradorDto? fila = borrador.BuscarConcepto(conceptoId);
                if (fila == null)
                {
                    return "La fila que querés eliminar ya no existe en el presupuesto.";
                }

                borrador.Conceptos.Remove(fila);

                // Después de sacar la fila nos fijamos si el margen se quedó con un tipo sin conceptos.
                if (DejaAlMargenSinUnTipoDeSuBase(borrador, fila.TipoConceptoId))
                {
                    return $"No se puede eliminar: es el último concepto de tipo {fila.TipoNombre} y el margen lo usa como base. "
                        + $"Primero editá el margen para sacar {fila.TipoNombre} de su base, o eliminá el margen.";
                }

                // Una fila nueva nunca llegó a la base: alcanza con sacarla de la lista. De una fila
                // guardada, en cambio, anotamos el Id para borrarla al guardar el borrador.
                if (!fila.EsNuevo)
                {
                    borrador.IdsEliminados.Add(fila.Id);
                }

                // S3-T37: si con este cambio los importes no se pueden calcular, salimos sin guardar nada.
                string? errorImportes = await _verificarImportes.ObtenerErrorAsync(
                    borradorAnterior, borrador, cancellationToken);

                if (errorImportes != null)
                {
                    return errorImportes;
                }

                if (borrador.TieneCambiosPendientes)
                {
                    if (!verificacion.EsNuevoBorrador)
                    {
                        borrador.IncrementarVersion();
                    }

                    _almacenBorrador.Guardar(presupuestoId, usuario.Id, borrador);
                }
                else
                {
                    // El usuario eliminó lo único que tenía sin guardar, así que el borrador quedó
                    // igual a la base. Lo quitamos y lo anotamos como descartado, para que otra
                    // pestaña que lo siga mostrando no reciba un aviso de que sus cambios se perdieron.
                    _almacenBorrador.Eliminar(presupuestoId, usuario.Id);
                    _almacenBorrador.RegistrarDescarte(presupuestoId, usuario.Id, borrador.BorradorId);
                }

                await _almacenBorrador.ConfirmarAsync(cancellationToken);
                return null;
            },
            cancellationToken);
    }

    // RF-27: la base del margen solo puede tener tipos presentes en el presupuesto. Por decisión del
    // equipo (S3-T37) no se cambia la base sola: se impide la eliminación y el usuario decide.
    private static bool DejaAlMargenSinUnTipoDeSuBase(BorradorPresupuestoDto borrador, int tipoEliminadoId)
    {
        if (borrador.TieneConceptosDeTipo(tipoEliminadoId))
        {
            return false;
        }

        foreach (ConceptoBorradorDto concepto in borrador.Conceptos)
        {
            if (concepto.TipoConceptoId == TipoConcepto.MargenId
                && concepto.TiposBaseMargen.Contains(tipoEliminadoId))
            {
                return true;
            }
        }

        return false;
    }
}
