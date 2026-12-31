using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Proyectos;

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

    // Lo que no depende de la secuencia usa el repositorio real, que sí funciona en SQLite.
    public Task<Proyecto?> ObtenerPorIdAsync(int proyectoId, CancellationToken cancellationToken = default) =>
        new RepositorioProyectos(contexto).ObtenerPorIdAsync(proyectoId, cancellationToken);

    public Task<Proyecto?> ObtenerConParticipantesAsync(int proyectoId, CancellationToken cancellationToken = default) =>
        new RepositorioProyectos(contexto).ObtenerConParticipantesAsync(proyectoId, cancellationToken);

    public Task<bool> ActualizarDatosGeneralesAsync(
        int proyectoId,
        int responsableIdComprobado,
        string nombre,
        int tipoProyectoId,
        DateOnly fechaInicio,
        DateOnly fechaEstimadaFinalizacion,
        CancellationToken cancellationToken = default) =>
        new RepositorioProyectos(contexto).ActualizarDatosGeneralesAsync(
            proyectoId,
            responsableIdComprobado,
            nombre,
            tipoProyectoId,
            fechaInicio,
            fechaEstimadaFinalizacion,
            cancellationToken);

    public Task<bool> ActualizarEstadoAsync(
        int proyectoId, int responsableIdComprobado, EstadoProyecto nuevoEstado, CancellationToken cancellationToken = default) =>
        new RepositorioProyectos(contexto).ActualizarEstadoAsync(proyectoId, responsableIdComprobado, nuevoEstado, cancellationToken);
}
