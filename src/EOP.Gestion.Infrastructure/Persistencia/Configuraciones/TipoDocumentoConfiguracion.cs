using EOP.Gestion.Core.Entidades.Documentos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EOP.Gestion.Infrastructure.Persistencia.Configuraciones;

public class TipoDocumentoConfiguracion : IEntityTypeConfiguration<TipoDocumento>
{
    public void Configure(EntityTypeBuilder<TipoDocumento> builder)
    {
        builder.ToTable("TiposDocumento", tabla =>
        {
            // IsRequired solo prohíbe NULL: un nombre con solo espacios entraría igual.
            tabla.HasCheckConstraint("CK_TiposDocumento_NombreNoVacio", "TRIM([Nombre]) <> ''");
        });

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Nombre)
            .IsRequired()
            .HasMaxLength(100);

        // No puede haber dos tipos de documento con el mismo nombre.
        builder.HasIndex(t => t.Nombre)
            .IsUnique();

        // OJO: estos tipos son PROVISORIOS, para poder armar y probar la carga documental.
        // La lista definitiva sigue PENDIENTE DE VALIDAR CON EOP (RF-59). Cuando EOP la confirme,
        // se reemplazan con una migración nueva.
        builder.HasData(
            new TipoDocumento { Id = 1, Nombre = "Plano" },
            new TipoDocumento { Id = 2, Nombre = "Contrato" },
            new TipoDocumento { Id = 3, Nombre = "Informe" },
            new TipoDocumento { Id = 4, Nombre = "Fotografía" },
            new TipoDocumento { Id = 5, Nombre = "Otro" });
    }
}
