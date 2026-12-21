using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Documentos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EOP.Gestion.Infrastructure.Persistencia.Configuraciones;

public class DocumentoProyectoConfiguracion : IEntityTypeConfiguration<DocumentoProyecto>
{
    public void Configure(EntityTypeBuilder<DocumentoProyecto> builder)
    {
        builder.ToTable("DocumentosProyecto", tabla =>
        {
            tabla.HasCheckConstraint(
                "CK_DocumentosProyecto_ArchivoNoVacio",
                "TRIM([NombreArchivo]) <> '' AND TRIM([ReferenciaArchivo]) <> ''");

            tabla.HasCheckConstraint("CK_DocumentosProyecto_TamanioPositivo", "[TamanioEnBytes] > 0");
        });

        builder.HasKey(d => d.Id);

        builder.Property(d => d.NombreArchivo)
            .IsRequired()
            .HasMaxLength(ValidadorArchivoDocumento.LargoMaximoDelNombre);

        builder.Property(d => d.ReferenciaArchivo)
            .IsRequired()
            .HasMaxLength(250);

        // Un archivo guardado pertenece a un solo documento, y por lo tanto a un solo proyecto.
        builder.HasIndex(d => d.ReferenciaArchivo)
            .IsUnique();

        // Restrict en las tres: no se puede borrar un proyecto, un tipo o un usuario que tenga
        // documentos, porque el documento perdería ese dato.
        builder.HasOne<Proyecto>()
            .WithMany()
            .HasForeignKey(d => d.ProyectoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<TipoDocumento>()
            .WithMany()
            .HasForeignKey(d => d.TipoDocumentoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(d => d.SubidoPorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
