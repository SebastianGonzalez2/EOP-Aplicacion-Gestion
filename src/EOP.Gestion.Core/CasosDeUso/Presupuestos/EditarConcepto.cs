using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S3-T37 (RF-28, RF-30, US-012): edita una fila que ya está en el presupuesto.
// - En un Material se cambia solamente la cantidad.
// - En los conceptos con importe manual se cambian la descripción, el importe y la moneda.
//
// Lo que NO hace, a propósito:
// - No cambia el tipo de la fila ni el Concepto detectado.
// - No toca los cuatro valores históricos del material (DT-11) ni lee o modifica el catálogo.
//   Para cambiar el material o el proveedor están US-007 y US-010A.
// - No calcula importes: los subtotales, el margen y los totales se recalculan solos cuando la
//   pantalla vuelve a leer las filas (CalcularTotalesPresupuesto).
// - No guarda en SQL Server hasta que el usuario presiona «Guardar borrador» (RF-05).
public class EditarConcepto
{
    private readonly IRepositorioConceptosPresupuesto _repositorio;
    private readonly IAlmacenBorradorPresupuesto _almacenBorrador;
    private readonly ISincronizadorBorradorPresupuesto _sincronizador;
    private readonly VerificarImportesBorrador _verificarImportes;

    public EditarConcepto(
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
        int presupuestoId, int conceptoId, DatosEdicionConceptoDto datos, Usuario usuario,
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

                // Es una copia del borrador: si algo no valida, salimos sin guardarla y no cambió nada.
                BorradorPresupuestoDto borrador = verificacion.BorradorParaEditar;
                BorradorPresupuestoDto borradorAnterior = borrador.Clonar();

                ConceptoBorradorDto? fila = borrador.BuscarConcepto(conceptoId);
                if (fila == null)
                {
                    return "La fila que querés modificar ya no existe en el presupuesto.";
                }

                bool huboCambios;

                // El tipo sale siempre de la fila guardada en el borrador, nunca del formulario: así
                // nadie puede, por ejemplo, ponerle un importe escrito a mano a un material.
                if (fila.TipoConceptoId == TipoConcepto.MaterialId)
                {
                    if (!datos.Cantidad.HasValue)
                    {
                        return "Ingresá una cantidad mayor que cero.";
                    }

                    huboCambios = fila.Cantidad != datos.Cantidad;
                    fila.Cantidad = datos.Cantidad;
                }
                else if (TipoConcepto.AdmiteImporteDirecto(fila.TipoConceptoId))
                {
                    string? descripcionLimpia = LimpiarDescripcion(datos.Descripcion);

                    huboCambios = fila.Concepto != descripcionLimpia
                        || fila.PrecioUnitario != datos.Importe
                        || fila.Moneda != datos.Moneda;

                    fila.Concepto = descripcionLimpia;
                    fila.PrecioUnitario = datos.Importe;
                    fila.Moneda = datos.Moneda;
                }
                else
                {
                    return "Este concepto no se puede editar de esta forma. Si es el margen, usá su propia edición.";
                }

                // Son las mismas reglas que se comprueban al guardar el borrador.
                string? errorFila = ValidadorBorradorPresupuesto.ValidarFilaEditable(fila);
                if (errorFila != null)
                {
                    return errorFila;
                }

                if (!huboCambios)
                {
                    return "No cambiaste ningún dato del concepto.";
                }

                if (!fila.EsNuevo)
                {
                    fila.FueModificado = true;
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

    // La descripción es opcional: si quedó vacía, la fila se guarda sin descripción, igual que al
    // agregar el concepto.
    private static string? LimpiarDescripcion(string? descripcion)
    {
        if (string.IsNullOrWhiteSpace(descripcion))
        {
            return null;
        }

        return descripcion.Trim();
    }
}
