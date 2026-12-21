using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proyectos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EOP.Gestion.Infrastructure.Persistencia.Configuraciones;

public class FacturaVentaConfiguracion
    : IEntityTypeConfiguration<FacturaVenta>
{
    public void Configure(EntityTypeBuilder<FacturaVenta> builder)
    {
        builder.ToTable("FacturasVenta", tabla =>
        {
            // Solo se admiten los seis tipos de comprobante.
            tabla.HasCheckConstraint(
                "CK_FacturasVenta_TipoComprobanteValido",
                "[TipoComprobante] IN (101, 102, 103, 111, 112, 113)");

            tabla.HasCheckConstraint(
                "CK_FacturasVenta_MonedaValida",
                "[Moneda] IN (1, 2)");

            // Incluso las notas de crédito conservan su importe positivo.
            tabla.HasCheckConstraint(
                "CK_FacturasVenta_ImportePositivo",
                "[Importe] > 0");

            tabla.HasCheckConstraint(
                "CK_FacturasVenta_CorrelativoPositivo",
                "[NumeroCorrelativo] > 0");

            tabla.HasCheckConstraint(
                "CK_FacturasVenta_DatosNoVacios",
                "TRIM([Codigo]) <> '' AND " +
                "TRIM([Serie]) <> '' AND " +
                "TRIM([NumeroReal]) <> ''");

            // Los dos RUT deben conservarse normalizados.
            tabla.HasCheckConstraint(
                "CK_FacturasVenta_RutEmisorFormato",
                RestriccionesRut.CrearCondicionRutDeDoceDigitos(
                    "RutEmisor"));

            tabla.HasCheckConstraint(
                "CK_FacturasVenta_RutReceptorFormato",
                RestriccionesRut.CrearCondicionRutDeDoceDigitos(
                    "RutReceptor"));

            // Toda factura debe conservar la referencia y el nombre
            // de su PDF original.
            tabla.HasCheckConstraint(
                "CK_FacturasVenta_PdfObligatorio",
                "TRIM([ReferenciaPdf]) <> '' AND " +
                "TRIM([NombrePdf]) <> ''");

            // La cotización y su fecha deben guardarse juntas.
            // Si la factura está en USD, necesita conversión a UYU.
            tabla.HasCheckConstraint(
                "CK_FacturasVenta_CotizacionCompleta",
                "([Moneda] = 1 AND [CotizacionAplicada] IS NULL " +
                "AND [FechaCotizacionAplicada] IS NULL) OR " +
                "([CotizacionAplicada] IS NOT NULL " +
                "AND [FechaCotizacionAplicada] IS NOT NULL " +
                "AND [CotizacionAplicada] > 0 " +
                "AND [FechaCotizacionAplicada] <= [FechaEmision])");
        });

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Codigo)
            .IsRequired()
            .HasMaxLength(20);

        // El código y el correlativo nunca se pueden repetir.
        builder.HasIndex(f => f.Codigo)
            .IsUnique();

        builder.HasIndex(f => f.NumeroCorrelativo)
            .IsUnique();

        builder.Property(f => f.TipoComprobante)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(f => f.Moneda)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(f => f.FechaEmision)
            .IsRequired();

        builder.Property(f => f.Serie)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(f => f.NumeroReal)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(f => f.Importe)
            .HasPrecision(28, 10)
            .IsRequired();

        builder.Property(f => f.RutEmisor)
            .HasMaxLength(12)
            .IsRequired();

        builder.Property(f => f.RutReceptor)
            .HasMaxLength(12)
            .IsRequired();

        builder.Property(f => f.CotizacionAplicada)
            .HasPrecision(28, 10);

        builder.Property(f => f.ReferenciaPdf)
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(f => f.NombrePdf)
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(f => f.Eliminada)
            .HasDefaultValue(false);

        // Cada factura pertenece a un proyecto existente.
        builder.HasOne<Proyecto>()
            .WithMany()
            .HasForeignKey(f => f.ProyectoId)
            .OnDelete(DeleteBehavior.Restrict);

        // Conservamos también el cliente original de la factura.
        builder.HasOne<Cliente>()
            .WithMany()
            .HasForeignKey(f => f.ClienteId)
            .OnDelete(DeleteBehavior.Restrict);

        // No puede existir otro comprobante activo con la misma
        // identificación fiscal. Los eliminados no bloquean el alta.
        builder.HasIndex(f => new
        {
            f.RutEmisor,
            f.TipoComprobante,
            f.Serie,
            f.NumeroReal
        })
            .HasDatabaseName(IndicesUnicos.FacturasVentaComprobanteActivo)
            .IsUnique()
            .HasFilter("[Eliminada] = 0");
    }
}