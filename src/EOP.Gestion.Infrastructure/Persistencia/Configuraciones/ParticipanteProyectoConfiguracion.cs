using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EOP.Gestion.Infrastructure.Persistencia.Configuraciones;

public class ParticipanteProyectoConfiguracion : IEntityTypeConfiguration<ParticipanteProyecto>
{
    public void Configure(EntityTypeBuilder<ParticipanteProyecto> builder)
    {
        builder.ToTable("ParticipantesProyecto");

        // La clave compuesta impide incorporar dos veces al mismo usuario en un proyecto (RF-56).
        builder.HasKey(p => new { p.ProyectoId, p.UsuarioId });

        // Estas filas son parte del proyecto: si se borrara el proyecto, se van con él.
        builder.HasOne<Proyecto>()
            .WithMany(proyecto => proyecto.Participantes)
            .HasForeignKey(p => p.ProyectoId)
            .OnDelete(DeleteBehavior.Cascade);

        // En cambio, no se puede borrar un usuario que participa en algún proyecto.
        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(p => p.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
