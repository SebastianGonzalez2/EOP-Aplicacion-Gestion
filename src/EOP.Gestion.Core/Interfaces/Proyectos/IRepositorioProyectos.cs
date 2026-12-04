using EOP.Gestion.Core.Entidades.Proyectos;

namespace EOP.Gestion.Core.Interfaces.Proyectos
{
    public interface IRepositorioProyectos
    {
        // Guarda un proyecto nuevo y le asigna su código interno (RF-48 y RF-52).
        //
        // Pide el siguiente correlativo global de proyectos a la base, arma el código con
        // GeneradorCodigoProyecto y completa Codigo y NumeroCorrelativo del proyecto que
        // recibe. El que llama NO los informa: el código nunca lo elige el usuario.
        // Los participantes que traiga el proyecto se guardan en la misma operación.
        // Si el proyecto no se puede guardar (por ejemplo, el cliente no existe) lanza la
        // excepción de la base y no queda nada guardado: ni el proyecto ni sus participantes.
        Task AgregarConCodigoAsignadoAsync(Proyecto proyecto, CancellationToken cancellationToken = default);
    }
}
