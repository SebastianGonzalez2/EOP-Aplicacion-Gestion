using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Interfaces.Documentos;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Persistencia.Repositorios.Documentos
{
    public class RepositorioDocumentos : IRepositorioDocumentos
    {
        private readonly EopDbContext _context;

        public RepositorioDocumentos(EopDbContext context)
        {
            _context = context;
        }

        public Task<bool> ExisteTipoDocumentoAsync(int tipoDocumentoId, CancellationToken cancellationToken = default)
        {
            return _context.TiposDocumento.AnyAsync(tipo => tipo.Id == tipoDocumentoId, cancellationToken);
        }

        public async Task AgregarAsync(DocumentoProyecto documento, CancellationToken cancellationToken = default)
        {
            _context.DocumentosProyecto.Add(documento);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
