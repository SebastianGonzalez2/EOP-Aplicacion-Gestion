using System.Data;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos
{
    public class RepositorioPresupuestos : IRepositorioPresupuestos
    {
        private readonly EopDbContext _context;

        public RepositorioPresupuestos(EopDbContext context)
        {
            _context = context;
        }

        public async Task AgregarConCodigoAsignadoAsync(
            Presupuesto presupuesto,
            CancellationToken cancellationToken = default)
        {
            // Pedimos el correlativo a la base y no lo calculamos acá (por ejemplo, con el máximo
            // + 1), porque dos personas creando un presupuesto a la vez leerían el mismo máximo y
            // les tocaría el mismo número. La secuencia de SQL Server entrega cada número una sola
            // vez, aunque haya muchos pedidos simultáneos.
            int correlativo = await ObtenerSiguienteCorrelativoAsync(cancellationToken);

            presupuesto.NumeroCorrelativo = correlativo;

            // FechaCreacion está en UTC; el generador la pasa a hora de Uruguay para el AAAAMMDD.
            presupuesto.Codigo = GeneradorCodigoPresupuesto.GenerarDesdeFechaUtc(
                presupuesto.FechaCreacion,
                presupuesto.NombreProyecto,
                correlativo);

            _context.Presupuestos.Add(presupuesto);

            await _context.SaveChangesAsync(cancellationToken);
        }

        // S4-T14 (US-016, RF-44): asociamos el PDF que ya fue
        // guardado en Azure con el presupuesto correspondiente.
        public async Task<bool> AsociarPdfComercialSiPuedeEditarAsync(
            Presupuesto presupuesto,
            Usuario usuario,
            string referencia,
            string nombreArchivo,
            DateTime fechaCargaUtc,
            CancellationToken cancellationToken = default)
        {
            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.RepeatableRead,
                    cancellationToken);

            // Bloqueamos la fila del presupuesto mientras guardamos.
            // Así evitamos que dos solicitudes simultáneas puedan
            // asociar documentos al mismo presupuesto.
            Presupuesto? presupuestoActual = await _context.Presupuestos
                .FromSqlInterpolated(
                    $"SELECT * FROM Presupuestos WITH (UPDLOCK) WHERE Id = {presupuesto.Id}")
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);

            if (presupuestoActual == null)
            {
                return false;
            }

            Usuario? usuarioActual = await _context.Usuarios
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    actual => actual.Id == usuario.Id,
                    cancellationToken);

            if (usuarioActual == null
                || usuarioActual.EntraObjectId != usuario.EntraObjectId)
            {
                return false;
            }

            // Los permisos pueden haber cambiado mientras
            // se estaba subiendo el archivo a Azure.
            if (!PermisosConceptosPresupuesto.PuedeEditar(
                presupuestoActual, usuarioActual))
            {
                return false;
            }

            if (!presupuestoActual.TieneDatosConfirmados
                || presupuestoActual.ConfirmacionDesactualizada)
            {
                return false;
            }

            // Comprobamos que los datos del presupuesto no hayan
            // cambiado desde que comenzamos la operación.
            if (!ConservaLosDatosDelPresupuesto(
                presupuesto, presupuestoActual))
            {
                return false;
            }

            // S4-T15: si ya había un PDF, este lo sustituye y vuelve a estar vigente.
            // Si el UPDATE falla, la transacción se deshace y queda el PDF anterior.
            presupuestoActual.AsociarPdfComercial(
                referencia, nombreArchivo, fechaCargaUtc);

            // Actualizamos únicamente las propiedades del PDF.
            // No queremos modificar los totales, la cotización
            // ni ningún otro dato económico del presupuesto.
            int filasActualizadas = await _context.Presupuestos
                .Where(actual => actual.Id == presupuestoActual.Id)
                .ExecuteUpdateAsync(
                    cambios => cambios
                        .SetProperty(
                            actual => actual.ReferenciaPdfComercial,
                            presupuestoActual.ReferenciaPdfComercial)
                        .SetProperty(
                            actual => actual.NombrePdfComercial,
                            presupuestoActual.NombrePdfComercial)
                        .SetProperty(
                            actual => actual.PdfComercialDesactualizado,
                            presupuestoActual.PdfComercialDesactualizado)
                        .SetProperty(
                            actual => actual.FechaCargaPdfComercial,
                            presupuestoActual.FechaCargaPdfComercial),
                    cancellationToken);

            if (filasActualizadas != 1)
            {
                return false;
            }

            await transaccion.CommitAsync(cancellationToken);

            return true;
        }

        private static bool ConservaLosDatosDelPresupuesto(
            Presupuesto presupuesto,
            Presupuesto presupuestoActual)
        {
            return presupuesto.FechaConfirmacion == presupuestoActual.FechaConfirmacion
                && presupuesto.TotalUYUConfirmado == presupuestoActual.TotalUYUConfirmado
                && presupuesto.TotalUSDConfirmado == presupuestoActual.TotalUSDConfirmado
                && presupuesto.CotizacionConfirmada == presupuestoActual.CotizacionConfirmada
                && presupuesto.FechaCotizacionConfirmada == presupuestoActual.FechaCotizacionConfirmada
                && presupuesto.NombreProyecto == presupuestoActual.NombreProyecto
                && presupuesto.FechaCreacion == presupuestoActual.FechaCreacion
                && presupuesto.ClienteId == presupuestoActual.ClienteId
                && presupuesto.TipoProyectoId == presupuestoActual.TipoProyectoId
                && presupuesto.PlazoVigenciaDias == presupuestoActual.PlazoVigenciaDias
                && presupuesto.ResponsableId == presupuestoActual.ResponsableId
                && presupuesto.Estado == presupuestoActual.Estado;
        }

        // Una secuencia no se deshace con una transacción: si el guardado falla después de pedir
        // el número (por ejemplo, el cliente no existe), ese número se pierde y el siguiente
        // presupuesto sale con el que sigue. Es el comportamiento normal de SQL Server y los
        // requerimientos no piden una numeración sin saltos. A cambio, nunca se repite un número.
        private async Task<int> ObtenerSiguienteCorrelativoAsync(
            CancellationToken cancellationToken)
        {
            // Usamos ToListAsync y no SingleAsync porque SingleAsync haría que EF envolviera la
            // consulta en otra, y SQL Server no permite NEXT VALUE FOR dentro de una subconsulta.
            List<int> resultado = await _context.Database
                .SqlQueryRaw<int>("SELECT NEXT VALUE FOR [" + EopDbContext.NombreSecuenciaPresupuestos + "] AS [Value]")
                .ToListAsync(cancellationToken);

            return resultado.Single();
        }
    }
}