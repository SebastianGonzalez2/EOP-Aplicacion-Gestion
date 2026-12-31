using System.Data;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;

public class RepositorioConceptosPresupuesto : IRepositorioConceptosPresupuesto
{
    private readonly EopDbContext _contexto;

    public RepositorioConceptosPresupuesto(EopDbContext contexto)
    {
        _contexto = contexto;
    }

    public Task<Presupuesto?> ObtenerPresupuestoAsync(int presupuestoId, CancellationToken cancellationToken)
    {
        return _contexto.Presupuestos.AsNoTracking()
            .SingleOrDefaultAsync(presupuesto => presupuesto.Id == presupuestoId, cancellationToken);
    }

    public async Task<bool> PuedeEditarEnBaseAsync(
        int presupuestoId, Usuario usuario, CancellationToken cancellationToken)
    {
        Usuario? usuarioActual = await _contexto.Usuarios.AsNoTracking()
            .SingleOrDefaultAsync(actual => actual.Id == usuario.Id, cancellationToken);

        Presupuesto? presupuesto = await ObtenerPresupuestoAsync(presupuestoId, cancellationToken);

        if (usuarioActual == null
            || usuarioActual.EntraObjectId != usuario.EntraObjectId
            || presupuesto == null)
        {
            return false;
        }

        return PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuarioActual);
    }

    // Construye el punto de partida del borrador a partir de los datos realmente guardados en SQL Server.
    // Todo se lee con AsNoTracking para que consultar o iniciar una edición nunca modifique la base.
    public async Task<BorradorPresupuestoDto?> ObtenerBorradorBaseAsync(
        int presupuestoId, CancellationToken cancellationToken)
    {
        bool existePresupuesto = await _contexto.Presupuestos.AsNoTracking()
            .AnyAsync(presupuesto => presupuesto.Id == presupuestoId, cancellationToken);

        if (!existePresupuesto)
        {
            return null;
        }

        List<ConceptoPresupuesto> conceptosPersistidos = await _contexto.ConceptosPresupuesto
            .AsNoTracking()
            .Where(concepto => concepto.PresupuestoId == presupuestoId)
            .OrderBy(concepto => concepto.Id)
            .ToListAsync(cancellationToken);

        List<int> idsConceptos = new List<int>();
        foreach (ConceptoPresupuesto concepto in conceptosPersistidos)
        {
            idsConceptos.Add(concepto.Id);
        }

        List<MargenBaseTipo> margenesBasePersistidos = new List<MargenBaseTipo>();
        if (idsConceptos.Count > 0)
        {
            margenesBasePersistidos = await _contexto.MargenesBaseTipo
                .AsNoTracking()
                .Where(baseMargen => idsConceptos.Contains(baseMargen.ConceptoPresupuestoId))
                .OrderBy(baseMargen => baseMargen.ConceptoPresupuestoId)
                .ThenBy(baseMargen => baseMargen.TipoConceptoId)
                .ToListAsync(cancellationToken);
        }

        Dictionary<int, string> nombresTipos = await _contexto.TiposConcepto
            .AsNoTracking()
            .ToDictionaryAsync(tipo => tipo.Id, tipo => tipo.Nombre, cancellationToken);

        // El nombre del proveedor se consulta solo para mostrarlo en la tabla; los cuatro datos
        // históricos del material (nombre, unidad, precio y moneda) salen siempre del concepto (DT-11).
        List<int> idsReferencias = new List<int>();
        foreach (ConceptoPresupuesto concepto in conceptosPersistidos)
        {
            if (concepto.MaterialProveedorId.HasValue)
            {
                idsReferencias.Add(concepto.MaterialProveedorId.Value);
            }
        }

        Dictionary<int, string> proveedoresPorReferencia = new Dictionary<int, string>();
        if (idsReferencias.Count > 0)
        {
            var filasProveedores = await (
                from referencia in _contexto.MaterialProveedores.AsNoTracking()
                join proveedor in _contexto.Proveedores.AsNoTracking()
                    on referencia.ProveedorId equals proveedor.Id
                where idsReferencias.Contains(referencia.Id)
                select new
                {
                    ReferenciaId = referencia.Id,
                    ProveedorNombre = proveedor.Nombre
                }
            ).ToListAsync(cancellationToken);

            foreach (var filaProveedor in filasProveedores)
            {
                proveedoresPorReferencia[filaProveedor.ReferenciaId] = filaProveedor.ProveedorNombre;
            }
        }

        string textoRelevamiento = await ObtenerTextoRelevamientoAsync(presupuestoId, cancellationToken);

        var borrador = new BorradorPresupuestoDto
        {
            PresupuestoId = presupuestoId,
            HuellaEstadoBase = CalculadorHuellaBorrador.Calcular(
                conceptosPersistidos, margenesBasePersistidos, textoRelevamiento),
            TextoRelevamiento = textoRelevamiento
        };

        foreach (ConceptoPresupuesto concepto in conceptosPersistidos)
        {
            string nombreTipo = string.Empty;
            if (nombresTipos.TryGetValue(concepto.TipoConceptoId, out string? encontradoTipo))
            {
                nombreTipo = encontradoTipo;
            }

            string? nombreProveedor = null;
            if (concepto.MaterialProveedorId.HasValue
                && proveedoresPorReferencia.TryGetValue(concepto.MaterialProveedorId.Value, out string? encontradoProveedor))
            {
                nombreProveedor = encontradoProveedor;
            }

            var tiposBase = new List<int>();
            foreach (MargenBaseTipo baseMargen in margenesBasePersistidos)
            {
                if (baseMargen.ConceptoPresupuestoId == concepto.Id)
                {
                    tiposBase.Add(baseMargen.TipoConceptoId);
                }
            }

            borrador.Conceptos.Add(new ConceptoBorradorDto
            {
                Id = concepto.Id,
                TipoConceptoId = concepto.TipoConceptoId,
                TipoNombre = nombreTipo,
                ConceptoDetectado = concepto.ConceptoDetectado,
                Concepto = concepto.Concepto,
                MaterialId = concepto.MaterialId,
                MaterialProveedorId = concepto.MaterialProveedorId,
                ProveedorNombre = nombreProveedor,
                Cantidad = concepto.Cantidad,
                Unidad = concepto.Unidad,
                PrecioUnitario = concepto.PrecioUnitario,
                Moneda = concepto.Moneda,
                PorcentajeMargen = concepto.PorcentajeMargen,
                TiposBaseMargen = tiposBase,
                EsNuevo = false,
                FueModificado = false
            });
        }

        return borrador;
    }

    // Lee la referencia, su material y su proveedor sin seguimiento: el catálogo solo se lee,
    // nunca se crea ni se modifica desde el presupuesto (DT-11, RF-20).
    public Task<ReferenciaCatalogoPresupuestoDto?> ObtenerReferenciaCatalogoAsync(
        int referenciaId, CancellationToken cancellationToken)
    {
        return (
            from referencia in _contexto.MaterialProveedores.AsNoTracking()
            join material in _contexto.Materiales.AsNoTracking()
                on referencia.MaterialId equals material.Id
            join proveedor in _contexto.Proveedores.AsNoTracking()
                on referencia.ProveedorId equals proveedor.Id
            where referencia.Id == referenciaId
            select new ReferenciaCatalogoPresupuestoDto(
                material.Id,
                referencia.Id,
                material.Nombre,
                material.Unidad,
                proveedor.Nombre,
                referencia.PrecioUnitario,
                referencia.Moneda)
        ).SingleOrDefaultAsync(cancellationToken);
    }

    public Task<string?> ObtenerNombreTipoConceptoAsync(int tipoId, CancellationToken cancellationToken)
    {
        return _contexto.TiposConcepto.AsNoTracking()
            .Where(tipo => tipo.Id == tipoId)
            .Select(tipo => (string?)tipo.Nombre)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<string?> ObtenerHuellaPersistidaAsync(int presupuestoId, CancellationToken cancellationToken)
    {
        bool existePresupuesto = await _contexto.Presupuestos.AsNoTracking()
            .AnyAsync(presupuesto => presupuesto.Id == presupuestoId, cancellationToken);

        if (!existePresupuesto)
        {
            return null;
        }

        return await CalcularHuellaActualEnBaseAsync(
            presupuestoId, incluirRelevamiento: true, cancellationToken);
    }

    // US-003 (RF-05): persiste de forma atómica todos los cambios pendientes del borrador.
    //
    // Todo ocurre dentro de una única transacción con UPDLOCK sobre la fila del Presupuesto:
    // - Dos guardados simultáneos sobre el mismo presupuesto se ejecutan en orden sin deadlocks.
    // - Volvemos a comprobar usuario activo, rol, responsabilidad y estado editable en ese instante.
    // - Verificamos la huella del estado base para detectar ediciones concurrentes sin pisar datos.
    // - Nunca modificamos Presupuestos ni el catálogo (Materiales, MaterialProveedores, Proveedores).
    // - Nunca tocamos filas persistidas que no fueron modificadas, preservando sus valores históricos.
    // - S3-T37: borramos solo las filas que el usuario eliminó (nunca registros del catálogo).
    // S3-T23: la única excepción a «nunca modificamos Presupuestos» son los datos de la
    // confirmación. Si el guardado cambia conceptos de un presupuesto ya confirmado, se marca la
    // confirmación como desactualizada. El estado, el código y los demás datos no se tocan.
    // S4-T15: con los mismos cambios, si el presupuesto tiene PDF comercial, también se lo marca
    // como desactualizado (no se borra ni se reemplaza).
    public Task<ResultadoPersistenciaBorrador> GuardarBorradorSiPuedeEditarAsync(
        BorradorPresupuestoDto borrador,
        Usuario usuario,
        CancellationToken cancellationToken)
    {
        return PersistirAsync(borrador, null, usuario, cancellationToken);
    }

    // S3-T23 (US-013, RF-31): guarda los cambios pendientes (si los hay) y la confirmación.
    public Task<ResultadoPersistenciaBorrador> ConfirmarDatosSiPuedeEditarAsync(
        BorradorPresupuestoDto borrador,
        DatosConfirmacionPresupuesto datosConfirmacion,
        Usuario usuario,
        CancellationToken cancellationToken)
    {
        return PersistirAsync(borrador, datosConfirmacion, usuario, cancellationToken);
    }

    // Guardar y confirmar comparten este método para no repetir las comprobaciones: la única
    // diferencia es que al confirmar llegan además los datos económicos a conservar.
    // Si algo falla antes del Commit, la transacción se deshace entera.
    private async Task<ResultadoPersistenciaBorrador> PersistirAsync(
        BorradorPresupuestoDto borrador,
        DatosConfirmacionPresupuesto? datosConfirmacion,
        Usuario usuario,
        CancellationToken cancellationToken)
    {
        // EF Core "recuerda" las filas que intentó guardar. Al cerrar sesión guardamos varios
        // presupuestos seguidos con el mismo contexto: si uno falló, empezamos limpios para que
        // sus filas no se intenten guardar de nuevo junto con las del siguiente.
        _contexto.ChangeTracker.Clear();

        await using var transaccion = await _contexto.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);

        Presupuesto? presupuesto = await ObtenerPresupuestoBloqueadoAsync(
            borrador.PresupuestoId, cancellationToken);

        Usuario? usuarioActual = await _contexto.Usuarios.AsNoTracking()
            .SingleOrDefaultAsync(actual => actual.Id == usuario.Id, cancellationToken);

        if (usuarioActual == null
            || usuarioActual.EntraObjectId != usuario.EntraObjectId
            || presupuesto == null
            || !PermisosConceptosPresupuesto.PuedeEditar(presupuesto, usuarioActual))
        {
            return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.EdicionNoPermitida);
        }

        List<ConceptoPresupuesto> conceptosPersistidos = await _contexto.ConceptosPresupuesto
            .Where(concepto => concepto.PresupuestoId == borrador.PresupuestoId)
            .OrderBy(concepto => concepto.Id)
            .ToListAsync(cancellationToken);

        List<int> idsPersistidos = new List<int>();
        foreach (ConceptoPresupuesto concepto in conceptosPersistidos)
        {
            idsPersistidos.Add(concepto.Id);
        }

        List<MargenBaseTipo> margenesBasePersistidos = new List<MargenBaseTipo>();
        if (idsPersistidos.Count > 0)
        {
            margenesBasePersistidos = await _contexto.MargenesBaseTipo
                .AsNoTracking()
                .Where(baseMargen => idsPersistidos.Contains(baseMargen.ConceptoPresupuestoId))
                .OrderBy(baseMargen => baseMargen.ConceptoPresupuestoId)
                .ThenBy(baseMargen => baseMargen.TipoConceptoId)
                .ToListAsync(cancellationToken);
        }

        // S6-T01: el relevamiento es una sola fila por presupuesto. La leemos con seguimiento para
        // poder actualizarla más abajo sin volver a buscarla.
        Relevamiento? relevamientoGuardado = await _contexto.Relevamientos
            .SingleOrDefaultAsync(
                relevamiento => relevamiento.PresupuestoId == borrador.PresupuestoId, cancellationToken);

        string textoGuardado = "";
        if (relevamientoGuardado != null && relevamientoGuardado.TextoActual != null)
        {
            textoGuardado = relevamientoGuardado.TextoActual;
        }

        // Control de concurrencia optimista: si algo cambió en la base desde que empezó la edición,
        // rechazamos el guardado para no perder ni duplicar datos en silencio.
        string huellaActual = CalculadorHuellaBorrador.Calcular(
            conceptosPersistidos, margenesBasePersistidos, textoGuardado);

        // Esta segunda huella deja afuera el relevamiento: al final sirve para saber si cambiaron
        // los conceptos, que es lo único que desactualiza la confirmación y el PDF.
        string huellaConceptosAntes = CalculadorHuellaBorrador.Calcular(
            conceptosPersistidos, margenesBasePersistidos);

        if (!string.Equals(huellaActual, borrador.HuellaEstadoBase, StringComparison.Ordinal))
        {
            return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.ConflictoConcurrencia);
        }

        // Al confirmar seguimos aunque no haya cambios: igual hay que guardar la confirmación.
        if (!borrador.TieneCambiosPendientes && datosConfirmacion == null)
        {
            return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.SinCambios, huellaActual);
        }

        // Volvemos a validar el borrador completo dentro de la transacción.
        if (ValidadorBorradorPresupuesto.ValidarBorrador(borrador) != null)
        {
            return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.DatosInvalidos);
        }

        Dictionary<int, ConceptoPresupuesto> persistidosPorId = new Dictionary<int, ConceptoPresupuesto>();
        foreach (ConceptoPresupuesto concepto in conceptosPersistidos)
        {
            persistidosPorId[concepto.Id] = concepto;
        }

        // Separamos las filas nuevas y las filas modificadas; las filas sin cambios no se tocan.
        var conceptosModificados = new List<ConceptoBorradorDto>();
        var conceptosNuevosSinMargen = new List<ConceptoBorradorDto>();
        ConceptoBorradorDto? margenNuevo = null;
        ConceptoBorradorDto? margenModificado = null;
        var conceptosEliminados = new List<ConceptoPresupuesto>();

        var referenciasAValidar = new Dictionary<int, int>();
        var referenciasFinalesDeCambios = new HashSet<int>();
        var referenciasFinalesDelPresupuesto = new HashSet<int>();
        var tiposPresentesSinMargen = new HashSet<int>();

        // S3-T37: filas guardadas que el usuario eliminó. Las buscamos entre las de este presupuesto,
        // así nunca se puede borrar una fila de otro.
        foreach (int idEliminado in borrador.IdsEliminados)
        {
            if (!persistidosPorId.TryGetValue(idEliminado, out ConceptoPresupuesto? entidadEliminada))
            {
                return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.ConflictoConcurrencia);
            }

            conceptosEliminados.Add(entidadEliminada);
        }

        bool yaExisteMargenPersistido = false;
        foreach (ConceptoPresupuesto persistido in conceptosPersistidos)
        {
            // Lo que se va a borrar ya no cuenta: si se elimina el margen se puede agregar otro, y un
            // tipo sin conceptos no puede ser base del margen.
            if (conceptosEliminados.Contains(persistido))
            {
                continue;
            }

            if (persistido.TipoConceptoId == TipoConcepto.MargenId)
            {
                yaExisteMargenPersistido = true;
            }
            else
            {
                tiposPresentesSinMargen.Add(persistido.TipoConceptoId);
            }
        }

        foreach (ConceptoBorradorDto fila in borrador.Conceptos)
        {
            if (fila.MaterialProveedorId.HasValue)
            {
                if (!referenciasFinalesDelPresupuesto.Add(fila.MaterialProveedorId.Value))
                {
                    return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.ReferenciaDuplicada);
                }
            }

            if (fila.EsNuevo)
            {
                if (fila.TipoConceptoId == TipoConcepto.MargenId)
                {
                    if (yaExisteMargenPersistido || margenNuevo != null)
                    {
                        return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.MargenExistente);
                    }

                    margenNuevo = fila;
                }
                else
                {
                    conceptosNuevosSinMargen.Add(fila);
                    tiposPresentesSinMargen.Add(fila.TipoConceptoId);
                }

                if (fila.MaterialProveedorId.HasValue && fila.MaterialId.HasValue)
                {
                    referenciasAValidar[fila.MaterialProveedorId.Value] = fila.MaterialId.Value;
                    referenciasFinalesDeCambios.Add(fila.MaterialProveedorId.Value);
                }
            }
            else if (fila.FueModificado)
            {
                if (!persistidosPorId.TryGetValue(fila.Id, out ConceptoPresupuesto? entidadExistente))
                {
                    return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.ConflictoConcurrencia);
                }

                // Las filas de tipo Material se modifican al seleccionar o cambiar su referencia de
                // proveedor o al actualizar sus valores históricos. Desde S3-T37 también se editan la
                // cantidad, los conceptos con importe manual y el margen.
                // Lo que nunca cambia es el tipo de una fila.
                if (entidadExistente.TipoConceptoId != fila.TipoConceptoId)
                {
                    return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.DatosInvalidos);
                }

                if (fila.TipoConceptoId == TipoConcepto.MargenId)
                {
                    margenModificado = fila;
                }
                else
                {
                    conceptosModificados.Add(fila);
                }

                if (fila.MaterialProveedorId.HasValue && fila.MaterialId.HasValue)
                {
                    referenciasAValidar[fila.MaterialProveedorId.Value] = fila.MaterialId.Value;
                    referenciasFinalesDeCambios.Add(fila.MaterialProveedorId.Value);
                }
            }
        }

        // Validamos que los tipos seleccionados como base del margen nuevo o modificado existan en el
        // presupuesto.
        ConceptoBorradorDto? margenAValidar = margenNuevo;
        if (margenModificado != null)
        {
            margenAValidar = margenModificado;
        }

        if (margenAValidar != null)
        {
            foreach (int tipoBaseId in margenAValidar.TiposBaseMargen)
            {
                if (!tiposPresentesSinMargen.Contains(tipoBaseId))
                {
                    return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.TiposBaseMargenNoDisponibles);
                }
            }
        }

        // Comprobamos sin seguimiento que todas las referencias del catálogo elegidas existan y
        // correspondan exactamente al material indicado (integridad referencial y sin tocar el catálogo).
        if (referenciasAValidar.Count > 0)
        {
            List<int> idsReferenciasAValidar = new List<int>(referenciasAValidar.Keys);

            Dictionary<int, int> materialesPorReferenciaEnBase = await _contexto.MaterialProveedores
                .AsNoTracking()
                .Where(referencia => idsReferenciasAValidar.Contains(referencia.Id))
                .ToDictionaryAsync(
                    referencia => referencia.Id,
                    referencia => referencia.MaterialId,
                    cancellationToken);

            foreach (KeyValuePair<int, int> par in referenciasAValidar)
            {
                if (!materialesPorReferenciaEnBase.TryGetValue(par.Key, out int materialIdEnBase)
                    || materialIdEnBase != par.Value)
                {
                    return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.ReferenciaInexistente);
                }
            }
        }

        // Si alguna fila modificada cede una referencia que otra fila del mismo borrador pasa a usar
        // (por ejemplo, un intercambio de proveedores entre dos filas), limpiamos primero las
        // referencias en conflicto dentro de la misma transacción para evitar choques transitorios
        // con el índice único filtrado IX_ConceptosPresupuesto_PresupuestoId_MaterialProveedorId.
        var filasParaDespejar = new List<ConceptoPresupuesto>();
        foreach (ConceptoBorradorDto filaModificada in conceptosModificados)
        {
            ConceptoPresupuesto entidad = persistidosPorId[filaModificada.Id];
            if (entidad.MaterialProveedorId.HasValue
                && entidad.MaterialProveedorId != filaModificada.MaterialProveedorId
                && referenciasFinalesDeCambios.Contains(entidad.MaterialProveedorId.Value))
            {
                filasParaDespejar.Add(entidad);
            }
        }

        try
        {
            // S3-T37: primero borramos las filas eliminadas, para liberar su referencia o el lugar del
            // margen por si otra fila del mismo borrador los pasa a usar. La base del margen eliminado
            // se borra con él (clave foránea en cascada).
            if (conceptosEliminados.Count > 0)
            {
                _contexto.ConceptosPresupuesto.RemoveRange(conceptosEliminados);
                await _contexto.SaveChangesAsync(cancellationToken);
            }

            if (filasParaDespejar.Count > 0)
            {
                foreach (ConceptoPresupuesto entidad in filasParaDespejar)
                {
                    entidad.MaterialId = null;
                    entidad.MaterialProveedorId = null;
                }

                await _contexto.SaveChangesAsync(cancellationToken);
            }

            // Aplicamos las actualizaciones sobre las filas persistidas que cambiaron.
            // Conservamos ConceptoDetectado sin tocarlo. La cantidad se puede editar desde S3-T37.
            foreach (ConceptoBorradorDto filaModificada in conceptosModificados)
            {
                ConceptoPresupuesto entidad = persistidosPorId[filaModificada.Id];
                entidad.MaterialId = filaModificada.MaterialId;
                entidad.MaterialProveedorId = filaModificada.MaterialProveedorId;
                entidad.Concepto = filaModificada.Concepto;
                entidad.Cantidad = filaModificada.Cantidad;
                entidad.Unidad = filaModificada.Unidad;
                entidad.PrecioUnitario = filaModificada.PrecioUnitario;
                entidad.Moneda = filaModificada.Moneda;
            }

            // S3-T37: el margen conserva su fila; cambian su porcentaje y los tipos de su base.
            if (margenModificado != null)
            {
                persistidosPorId[margenModificado.Id].PorcentajeMargen = margenModificado.PorcentajeMargen;
                await ActualizarBaseDelMargenAsync(margenModificado, cancellationToken);
            }

            // Insertamos las filas nuevas que no son Margen.
            foreach (ConceptoBorradorDto filaNueva in conceptosNuevosSinMargen)
            {
                var nuevaEntidad = new ConceptoPresupuesto
                {
                    PresupuestoId = borrador.PresupuestoId,
                    TipoConceptoId = filaNueva.TipoConceptoId,
                    Concepto = filaNueva.Concepto,
                    ConceptoDetectado = filaNueva.ConceptoDetectado,
                    MaterialId = filaNueva.MaterialId,
                    MaterialProveedorId = filaNueva.MaterialProveedorId,
                    Cantidad = filaNueva.Cantidad,
                    Unidad = filaNueva.Unidad,
                    PrecioUnitario = filaNueva.PrecioUnitario,
                    Moneda = filaNueva.Moneda
                };

                _contexto.ConceptosPresupuesto.Add(nuevaEntidad);
            }

            // S6-T01: el texto del relevamiento se guarda en la misma transacción que los conceptos.
            if (borrador.RelevamientoModificado)
            {
                AplicarRelevamiento(borrador, relevamientoGuardado, textoGuardado);
            }

            // Si hay un margen nuevo, guardamos primero los conceptos para obtener el Id del margen
            // y luego registramos sus tipos base en la misma transacción atómica.
            if (margenNuevo != null)
            {
                var entidadMargen = new ConceptoPresupuesto
                {
                    PresupuestoId = borrador.PresupuestoId,
                    TipoConceptoId = TipoConcepto.MargenId,
                    PorcentajeMargen = margenNuevo.PorcentajeMargen
                };

                _contexto.ConceptosPresupuesto.Add(entidadMargen);
                await _contexto.SaveChangesAsync(cancellationToken);

                foreach (int tipoBaseId in margenNuevo.TiposBaseMargen)
                {
                    _contexto.MargenesBaseTipo.Add(new MargenBaseTipo
                    {
                        ConceptoPresupuestoId = entidadMargen.Id,
                        TipoConceptoId = tipoBaseId
                    });
                }

                await _contexto.SaveChangesAsync(cancellationToken);
            }
            else
            {
                await _contexto.SaveChangesAsync(cancellationToken);
            }
        }
        catch (DbUpdateException excepcion) when (
            IndicesUnicos.RepitioElIndice(excepcion, IndicesUnicos.ConceptosPresupuestoMaterialProveedor))
        {
            _contexto.ChangeTracker.Clear();
            return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.ReferenciaDuplicada);
        }
        catch (DbUpdateException excepcion) when (
            IndicesUnicos.RepitioElIndice(excepcion, IndicesUnicos.ConceptosPresupuestoUnicoMargen))
        {
            _contexto.ChangeTracker.Clear();
            return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.MargenExistente);
        }

        // Calculamos la huella del estado recién guardado dentro de la misma transacción bloqueada.
        string nuevaHuella = await CalcularHuellaActualEnBaseAsync(
            borrador.PresupuestoId, incluirRelevamiento: true, cancellationToken);

        // S6-T01: el relevamiento son observaciones, no datos técnicos ni económicos. Por eso la
        // comparación que desactualiza la confirmación y el PDF mira solamente los conceptos.
        string huellaConceptosDespues = await CalcularHuellaActualEnBaseAsync(
            borrador.PresupuestoId, incluirRelevamiento: false, cancellationToken);

        bool cambiaronLosConceptos = !string.Equals(
            huellaConceptosDespues, huellaConceptosAntes, StringComparison.Ordinal);

        if (datosConfirmacion != null || cambiaronLosConceptos)
        {
            // La fila se leyó sin seguimiento. Con Attach, EF Core empieza a seguirla y al
            // guardar actualiza solamente las columnas que cambiemos de acá en adelante.
            _contexto.Presupuestos.Attach(presupuesto);

            if (datosConfirmacion != null)
            {
                presupuesto.ConfirmarDatosEconomicos(
                    datosConfirmacion.TotalUYU,
                    datosConfirmacion.TotalUSD,
                    datosConfirmacion.Cotizacion,
                    datosConfirmacion.FechaCotizacion,
                    datosConfirmacion.FechaConfirmacionUtc);
            }
            else
            {
                presupuesto.MarcarConfirmacionDesactualizada();
            }

            // S4-T15 (RF-44): guardar cambios reales en los conceptos deja desactualizado el PDF
            // comercial desde ese momento, aunque todavía no se confirmen de nuevo los datos. Guardar
            // sin cambios no llega hasta acá. Si lo que cambia al confirmar son los importes, de eso se
            // encarga ConfirmarDatosEconomicos.
            if (cambiaronLosConceptos)
            {
                presupuesto.MarcarPdfComercialDesactualizado();
            }

            await _contexto.SaveChangesAsync(cancellationToken);
        }

        await transaccion.CommitAsync(cancellationToken);
        return new ResultadoPersistenciaBorrador(ResultadoGuardarBorrador.Guardado, nuevaHuella);
    }

    // Crea o actualiza la única fila de relevamiento del presupuesto. No llama a SaveChanges: de eso
    // se encarga PersistirAsync, para que todo entre en la misma transacción.
    private void AplicarRelevamiento(
        BorradorPresupuestoDto borrador, Relevamiento? relevamientoGuardado, string textoGuardado)
    {
        // Si el usuario cambió el texto y después lo dejó como estaba, no hay nada que escribir.
        if (string.Equals(borrador.TextoRelevamiento, textoGuardado, StringComparison.Ordinal))
        {
            return;
        }

        if (relevamientoGuardado == null)
        {
            relevamientoGuardado = new Relevamiento { PresupuestoId = borrador.PresupuestoId };
            _contexto.Relevamientos.Add(relevamientoGuardado);
        }

        // Borrar todas las observaciones deja la fila con el texto vacío (NULL), no la elimina.
        if (string.IsNullOrEmpty(borrador.TextoRelevamiento))
        {
            relevamientoGuardado.TextoActual = null;
        }
        else
        {
            relevamientoGuardado.TextoActual = borrador.TextoRelevamiento;
        }

        relevamientoGuardado.FechaUltimaModificacion = borrador.FechaModificacionRelevamientoUtc;
    }

    // Devuelve el texto guardado en la base, o "" si el presupuesto todavía no tiene relevamiento.
    private async Task<string> ObtenerTextoRelevamientoAsync(
        int presupuestoId, CancellationToken cancellationToken)
    {
        string? texto = await _contexto.Relevamientos
            .AsNoTracking()
            .Where(relevamiento => relevamiento.PresupuestoId == presupuestoId)
            .Select(relevamiento => relevamiento.TextoActual)
            .SingleOrDefaultAsync(cancellationToken);

        if (texto == null)
        {
            return "";
        }

        return texto;
    }

    // Deja en la base solamente los tipos que el usuario eligió: borra los que sacó, agrega los que
    // sumó y no toca los demás.
    private async Task ActualizarBaseDelMargenAsync(
        ConceptoBorradorDto margen, CancellationToken cancellationToken)
    {
        List<MargenBaseTipo> baseGuardada = await _contexto.MargenesBaseTipo
            .Where(baseMargen => baseMargen.ConceptoPresupuestoId == margen.Id)
            .ToListAsync(cancellationToken);

        var tiposGuardados = new HashSet<int>();

        foreach (MargenBaseTipo tipoGuardado in baseGuardada)
        {
            tiposGuardados.Add(tipoGuardado.TipoConceptoId);

            if (!margen.TiposBaseMargen.Contains(tipoGuardado.TipoConceptoId))
            {
                _contexto.MargenesBaseTipo.Remove(tipoGuardado);
            }
        }

        foreach (int tipoBaseId in margen.TiposBaseMargen)
        {
            if (!tiposGuardados.Contains(tipoBaseId))
            {
                _contexto.MargenesBaseTipo.Add(new MargenBaseTipo
                {
                    ConceptoPresupuestoId = margen.Id,
                    TipoConceptoId = tipoBaseId
                });
            }
        }
    }

    // Con incluirRelevamiento en false la huella representa solamente los conceptos y el margen.
    private async Task<string> CalcularHuellaActualEnBaseAsync(
        int presupuestoId, bool incluirRelevamiento, CancellationToken cancellationToken)
    {
        List<ConceptoPresupuesto> conceptos = await _contexto.ConceptosPresupuesto
            .AsNoTracking()
            .Where(concepto => concepto.PresupuestoId == presupuestoId)
            .OrderBy(concepto => concepto.Id)
            .ToListAsync(cancellationToken);

        List<int> idsConceptos = new List<int>();
        foreach (ConceptoPresupuesto concepto in conceptos)
        {
            idsConceptos.Add(concepto.Id);
        }

        List<MargenBaseTipo> margenesBase = new List<MargenBaseTipo>();
        if (idsConceptos.Count > 0)
        {
            margenesBase = await _contexto.MargenesBaseTipo
                .AsNoTracking()
                .Where(baseMargen => idsConceptos.Contains(baseMargen.ConceptoPresupuestoId))
                .OrderBy(baseMargen => baseMargen.ConceptoPresupuestoId)
                .ThenBy(baseMargen => baseMargen.TipoConceptoId)
                .ToListAsync(cancellationToken);
        }

        string textoRelevamiento = "";
        if (incluirRelevamiento)
        {
            textoRelevamiento = await ObtenerTextoRelevamientoAsync(presupuestoId, cancellationToken);
        }

        return CalculadorHuellaBorrador.Calcular(conceptos, margenesBase, textoRelevamiento);
    }

    // Bloquea la fila del presupuesto durante la transacción con UPDLOCK y sin seguimiento
    // (AsNoTracking): serializa guardados simultáneos y garantiza que nunca se altere el presupuesto.
    // S3-T23: lo único que después se puede escribir en esta fila son los datos de la confirmación.
    private Task<Presupuesto?> ObtenerPresupuestoBloqueadoAsync(
        int presupuestoId, CancellationToken cancellationToken)
    {
        return _contexto.Presupuestos
            .FromSqlInterpolated($"SELECT * FROM Presupuestos WITH (UPDLOCK) WHERE Id = {presupuestoId}")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }
}
