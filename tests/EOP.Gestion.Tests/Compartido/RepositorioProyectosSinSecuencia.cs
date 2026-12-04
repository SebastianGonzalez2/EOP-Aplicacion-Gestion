using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;

namespace EOP.Gestion.Tests.Compartido;

// SQLite no tiene secuencias, así que para las pruebas sin SQL Server numeramos contando los
// proyectos. El repositorio real y su atomicidad se prueban en ProyectosSqlServerTests.
public sealed class RepositorioProyectosSinSecuencia(EopDbContext contexto) : IRepositorioProyectos
{
    public async Task AgregarConCodigoAsignadoAsync(Proyecto proyecto, CancellationToken cancellationToken = default)
    {
        proyecto.NumeroCorrelativo = contexto.Proyectos.Count() + 1;
        proyecto.Codigo = GeneradorCodigoProyecto.GenerarDesdeFechaUtc(
            proyecto.FechaCreacion, proyecto.Nombre, proyecto.NumeroCorrelativo);

        contexto.Proyectos.Add(proyecto);
        await contexto.SaveChangesAsync(cancellationToken);
    }
}
