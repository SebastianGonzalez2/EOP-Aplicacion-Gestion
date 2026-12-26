using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Documentos;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Infrastructure.Consultas.Documentos
{
    // Obtiene los documentos de un proyecto para la pestaña Documentos de la ficha (US-034, RF-60).
    public class ConsultarDocumentosProyecto
    {
        private readonly EopDbContext _context;

        public ConsultarDocumentosProyecto(EopDbContext context)
        {
            _context = context;
        }

        // Devuelve los documentos activos del proyecto, los más recientes primero.
        // La búsqueda por nombre y los filtros son opcionales: el que no se informa no restringe
        // nada, y si se informan varios el documento tiene que cumplirlos todos.
        public async Task<List<DocumentoListadoDto>> EjecutarAsync(
            int proyectoId,
            string? nombre = null,
            int? tipoDocumentoId = null,
            DateTime? fechaSubida = null,
            CancellationToken cancellationToken = default)
        {
            // Lo primero y no negociable: solo los documentos de ESTE proyecto (RF-60). Los demás
            // filtros se suman encima, así que ninguna combinación puede traer documentos ajenos.
            IQueryable<DocumentoProyecto> documentosFiltrados = FiltrarDocumentosActivos(proyectoId);

            if (!string.IsNullOrWhiteSpace(nombre))
            {
                // Sirve tanto el nombre completo como una parte. Las mayúsculas las resuelve
                // la intercalación de SQL Server, que no las distingue.
                string nombreBuscado = nombre.Trim();

                documentosFiltrados = documentosFiltrados.Where(documento => documento.NombreArchivo.Contains(nombreBuscado));
            }

            if (tipoDocumentoId.HasValue)
            {
                documentosFiltrados = documentosFiltrados.Where(documento => documento.TipoDocumentoId == tipoDocumentoId.Value);
            }

            // Comparamos el día completo, sin importar la hora. El usuario elige el día según la
            // hora de Uruguay, pero en la base las fechas están en UTC: por eso pasamos los límites
            // de ese día a UTC, desde el inicio (inclusive) hasta el inicio del día siguiente (exclusive).
            if (fechaSubida.HasValue)
            {
                var intervalo = ZonaHorariaUruguay.ObtenerIntervaloUtcDelDia(fechaSubida.Value);
                DateTime inicioDiaUtc = intervalo.InicioUtc;
                DateTime finDiaUtc = intervalo.FinUtcExclusivo;

                documentosFiltrados = documentosFiltrados.Where(documento =>
                    documento.FechaSubida >= inicioDiaUtc && documento.FechaSubida < finDiaUtc);
            }

            // El documento guarda solo los Id: lo cruzamos con el tipo y el usuario para traer los
            // nombres, todo en una sola consulta. No filtramos por usuarios activos: quien subió un
            // documento sigue figurando aunque después lo hayan inactivado.
            var consulta =
                from documento in documentosFiltrados

                join tipoDocumento in _context.TiposDocumento.AsNoTracking()
                    on documento.TipoDocumentoId equals tipoDocumento.Id

                join usuario in _context.Usuarios.AsNoTracking()
                    on documento.SubidoPorId equals usuario.Id

                // Si dos documentos se subieron en el mismo instante, desempatamos por Id
                // para que el orden sea siempre el mismo.
                orderby documento.FechaSubida descending, documento.Id descending

                select new DocumentoListadoDto
                {
                    Id = documento.Id,
                    NombreArchivo = documento.NombreArchivo,
                    NombreTipoDocumento = tipoDocumento.Nombre,
                    FechaSubida = documento.FechaSubida,
                    NombreUsuarioQueSubio = usuario.NombreCompleto,
                    TamanioEnBytes = documento.TamanioEnBytes
                };

            return await consulta.ToListAsync(cancellationToken);
        }

        // La cantidad de documentos del resumen de la ficha (RF-55). Los PDF de las facturas no
        // entran: se guardan con su factura y no como documentos del proyecto.
        public async Task<int> ContarAsync(int proyectoId, CancellationToken cancellationToken = default)
        {
            return await FiltrarDocumentosActivos(proyectoId).CountAsync(cancellationToken);
        }

        // De acá parten el listado y el contador. AsNoTracking porque los dos solo muestran información.
        //
        // Hoy todos los documentos guardados están activos. Cuando exista la eliminación lógica
        // (US-035), la condición que deja afuera a los eliminados se agrega acá, una sola vez.
        private IQueryable<DocumentoProyecto> FiltrarDocumentosActivos(int proyectoId)
        {
            return _context.DocumentosProyecto
                .AsNoTracking()
                .Where(documento => documento.ProyectoId == proyectoId);
        }
    }
}
