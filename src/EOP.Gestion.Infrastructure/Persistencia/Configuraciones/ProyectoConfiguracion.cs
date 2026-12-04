using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EOP.Gestion.Infrastructure.Persistencia.Configuraciones;

public class ProyectoConfiguracion : IEntityTypeConfiguration<Proyecto>
{
    public void Configure(EntityTypeBuilder<Proyecto> builder)
    {
        builder.ToTable("Proyectos", tabla =>
        {
            // Solo se permiten los cinco estados definidos en EstadoProyecto (RF-51).
            tabla.HasCheckConstraint("CK_Proyectos_EstadoValido", "[Estado] IN (1, 2, 3, 4, 5)");

            // El correlativo del código tiene cuatro cifras: de 1 a 9999.
            tabla.HasCheckConstraint(
                "CK_Proyectos_CorrelativoDeCuatroCifras",
                $"[NumeroCorrelativo] BETWEEN {GeneradorCodigoProyecto.CorrelativoMinimo} AND {GeneradorCodigoProyecto.CorrelativoMaximo}");

            // IsRequired solo prohíbe NULL, así que un texto vacío entraría igual.
            tabla.HasCheckConstraint("CK_Proyectos_NombreNoVacio", "TRIM([Nombre]) <> ''");
            tabla.HasCheckConstraint("CK_Proyectos_CodigoNoVacio", "TRIM([Codigo]) <> ''");
        });

        builder.HasKey(p => p.Id);

        // Largo del código: "PRO-" (4) + fecha (8) + "-" + nombre (hasta 200) + "-" + correlativo (4) = 218.
        // Usamos el mismo margen que en el código de los presupuestos.
        builder.Property(p => p.Codigo)
            .IsRequired()
            .HasMaxLength(250);

        builder.HasIndex(p => p.Codigo)
            .IsUnique();

        builder.Property(p => p.NumeroCorrelativo)
            .IsRequired();

        // El correlativo es global: no se reinicia por fecha, cliente ni tipo de proyecto (RF-48).
        // Por eso el índice único es sobre este campo solo.
        builder.HasIndex(p => p.NumeroCorrelativo)
            .IsUnique();

        // Mismo largo que el nombre de proyecto del presupuesto, porque al aprobar un presupuesto
        // ese nombre pasa al proyecto (RF-52).
        builder.Property(p => p.Nombre)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(p => p.FechaInicio)
            .IsRequired();

        builder.Property(p => p.FechaEstimadaFinalizacion)
            .IsRequired();

        // Guardamos el estado como número entero. Si no se informa, queda en Pendiente de inicio
        // por el valor inicial de la propiedad en la entidad.
        builder.Property(p => p.Estado)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(p => p.FechaCreacion)
            .IsRequired();

        // Las relaciones son Restrict: no se puede borrar un cliente, un usuario ni un tipo de
        // proyecto que tenga proyectos. (Clientes y usuarios de todas formas se inactivan.)
        builder.HasOne<Cliente>()
            .WithMany()
            .HasForeignKey(p => p.ClienteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<TipoProyecto>()
            .WithMany()
            .HasForeignKey(p => p.TipoProyectoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(p => p.ResponsableId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
