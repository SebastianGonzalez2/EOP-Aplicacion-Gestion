using EOP.Gestion.Core.Entidades.Presupuestos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EOP.Gestion.Infrastructure.Persistencia.Configuraciones;

public class RelevamientoConfiguracion : IEntityTypeConfiguration<Relevamiento>
{
    public void Configure(EntityTypeBuilder<Relevamiento> builder)
    {
        builder.ToTable("Relevamientos");

        builder.HasKey(relevamiento => relevamiento.Id);

        // Sin HasMaxLength: en SQL Server queda nvarchar(max).
        builder.Property(relevamiento => relevamiento.TextoActual);

        // Uno a uno: al haber un índice único sobre PresupuestoId, un presupuesto no puede
        // tener dos relevamientos. Restrict, como el resto de lo que cuelga de un presupuesto.
        builder.HasOne<Presupuesto>()
            .WithOne()
            .HasForeignKey<Relevamiento>(relevamiento => relevamiento.PresupuestoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
