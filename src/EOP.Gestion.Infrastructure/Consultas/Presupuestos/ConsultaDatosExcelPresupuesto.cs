using System.Data;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Consultas.Presupuestos;

// S4-T10 (US-014, RF-37): lee los datos guardados que necesita el Excel de un presupuesto.
//
// ¿Por qué una transacción con UPDLOCK si solo leemos? Porque el Excel tiene que salir de un único
// momento del presupuesto. «Guardar borrador» y «Confirmar datos» toman primero un UPDLOCK sobre la
// fila del presupuesto y recién después tocan los conceptos y la confirmación. Si nosotros pedimos
// el mismo bloqueo antes de leer:
// - si hay un guardado en curso, esperamos a que termine y leemos lo que quedó;
// - mientras leemos, ningún guardado puede empezar, así que no se cuelan conceptos nuevos entre la
//   lectura del presupuesto y la de sus conceptos.
// Como todos piden el bloqueo en el mismo orden (primero el presupuesto), no se forman deadlocks.
// El bloqueo dura solo lo que tardan estas consultas; el archivo se arma después, ya sin bloqueo.
//
// No se modifica nada: todas las lecturas son sin seguimiento y la transacción no escribe.
public class ConsultaDatosExcelPresupuesto : IConsultaDatosExcelPresupuesto
{
    private readonly EopDbContext _contexto;

    public ConsultaDatosExcelPresupuesto(EopDbContext contexto)
    {
        _contexto = contexto;
    }

    public async Task<DatosExcelPresupuestoDto?> ObtenerAsync(int presupuestoId, CancellationToken cancellationToken)
    {
        await using var transaccion = await _contexto.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);

        Presupuesto? presupuesto = await _contexto.Presupuestos
            .FromSqlInterpolated($"SELECT * FROM Presupuestos WITH (UPDLOCK) WHERE Id = {presupuestoId}")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (presupuesto == null)
        {
            return null;
        }

        // Reutilizamos las consultas que ya usan la ficha y la tabla de conceptos. Se crean con este
        // mismo contexto para que corran dentro de la transacción de arriba.
        var consultarDetalle = new ConsultarPresupuestoDetalle(_contexto);
        var consultarConceptos = new ConsultarConceptosPresupuesto(_contexto);

        PresupuestoDetalleDto? detalle = await consultarDetalle.EjecutarAsync(presupuestoId, cancellationToken);
        if (detalle == null)
        {
            return null;
        }

        // Los conceptos traen los valores históricos guardados en el presupuesto (nombre, unidad,
        // precio y moneda) y el proveedor se obtiene por la referencia elegida, no del catálogo actual.
        List<FilaConceptoDto> conceptos = await consultarConceptos.ObtenerFilasAsync(presupuestoId, cancellationToken);
        List<TipoConceptoOpcionDto> tipos = await consultarConceptos.ObtenerTiposAsync(cancellationToken);

        await transaccion.CommitAsync(cancellationToken);

        return new DatosExcelPresupuestoDto
        {
            Presupuesto = presupuesto,
            NombreCliente = detalle.NombreCliente,
            NombreTipoProyecto = detalle.NombreTipoProyecto,
            NombreResponsable = detalle.NombreResponsable,
            Conceptos = conceptos,
            TiposConcepto = tipos
        };
    }
}
