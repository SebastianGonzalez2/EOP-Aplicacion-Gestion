using EOP.Gestion.Core.DTOs.Documentos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Consultas.Documentos
{
    public class ConsultarTiposDocumentoParaSeleccion
    {
        private readonly EopDbContext _context;

        public ConsultarTiposDocumentoParaSeleccion(EopDbContext context)
        {
            _context = context;
        }

        // Los tipos que se pueden elegir al cargar un documento en un proyecto (RF-59).
        public async Task<List<TipoDocumentoOpcionDto>> EjecutarAsync(CancellationToken cancellationToken = default)
        {
            // Los ordenamos por Id, que es el orden en que se cargaron: así «Otro» queda al final.
            return await _context.TiposDocumento.AsNoTracking()
                .OrderBy(tipo => tipo.Id)
                .Select(tipo => new TipoDocumentoOpcionDto
                {
                    Id = tipo.Id,
                    Nombre = tipo.Nombre
                })
                .ToListAsync(cancellationToken);
        }
    }
}
