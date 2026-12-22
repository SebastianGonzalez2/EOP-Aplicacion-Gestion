using EOP.Gestion.Core.Entidades.Documentos;

namespace EOP.Gestion.Core.Interfaces.Documentos
{
    public interface IRepositorioDocumentos
    {
        // Dice si el Id corresponde a uno de los tipos de documento fijos (RF-59).
        Task<bool> ExisteTipoDocumentoAsync(int tipoDocumentoId, CancellationToken cancellationToken = default);

        // Guarda los datos del documento. El archivo ya tiene que estar en el almacenamiento.
        Task AgregarAsync(DocumentoProyecto documento, CancellationToken cancellationToken = default);

        // Trae el documento solo si pertenece a ese proyecto. Si no existe o es de otro, devuelve null.
        Task<DocumentoProyecto?> ObtenerDelProyectoAsync(
            int proyectoId, int documentoId, CancellationToken cancellationToken = default);
    }
}
