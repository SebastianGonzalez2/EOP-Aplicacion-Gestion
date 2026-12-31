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

        // Devuelve el proyecto (sin sus participantes) solo para consultarlo, o null si no existe.
        Task<Proyecto?> ObtenerPorIdAsync(int proyectoId, CancellationToken cancellationToken = default);

        // Igual que el anterior, pero con sus participantes: hacen falta para saber si un Operador
        // puede cargar documentos (RF-59).
        Task<Proyecto?> ObtenerConParticipantesAsync(int proyectoId, CancellationToken cancellationToken = default);

        // Cambia únicamente el estado (RF-51), siempre que el Responsable del proyecto siga siendo
        // responsableIdComprobado. Devuelve false si no se cambió nada.
        Task<bool> ActualizarEstadoAsync(int proyectoId,int responsableIdComprobado,EstadoProyecto nuevoEstado, CancellationToken cancellationToken = default);

        // Actualiza únicamente los datos generales editables del proyecto.
        Task<bool> ActualizarDatosGeneralesAsync(int proyectoId,int responsableIdComprobado,string nombre,int tipoProyectoId,DateOnly fechaInicio,DateOnly fechaEstimadaFinalizacion,CancellationToken cancellationToken = default);
    }
}
