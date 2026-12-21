using EOP.Gestion.Core.Entidades.Documentos;

namespace EOP.Gestion.Core.Interfaces.Documentos
{
    public interface IRepositorioDocumentos
    {
        // Dice si el Id corresponde a uno de los tipos de documento fijos (RF-59).
        Task<bool> ExisteTipoDocumentoAsync(int tipoDocumentoId, CancellationToken cancellationToken = default);

        // Guarda los datos del documento. El archivo ya tiene que estar en el almacenamiento.
        Task AgregarAsync(DocumentoProyecto documento, CancellationToken cancellationToken = default);
    }
}
