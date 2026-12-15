using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EOP.Gestion.Infrastructure.Persistencia.Configuraciones;

public class PresupuestoConfiguracion : IEntityTypeConfiguration<Presupuesto>
{
    public void Configure(EntityTypeBuilder<Presupuesto> builder)
    {
        builder.ToTable("Presupuestos", tabla =>
        {
            // Solo se permiten los ocho estados definidos en EstadoPresupuesto (RF-02).
            tabla.HasCheckConstraint(
                "CK_Presupuestos_EstadoValido",
                "[Estado] IN (1, 2, 3, 4, 5, 6, 7, 8)");

            // El correlativo del código tiene cuatro cifras: de 1 a 9999.
            tabla.HasCheckConstraint(
                "CK_Presupuestos_CorrelativoDeCuatroCifras",
                $"[NumeroCorrelativo] BETWEEN {GeneradorCodigoPresupuesto.CorrelativoMinimo} AND {GeneradorCodigoPresupuesto.CorrelativoMaximo}");

            // Un plazo de cero o negativo no tiene sentido: la vigencia es de al menos un día.
            tabla.HasCheckConstraint("CK_Presupuestos_PlazoVigenciaPositivo", "[PlazoVigenciaDias] > 0");

            // IsRequired solo prohíbe NULL, así que un texto vacío entraría igual.
            tabla.HasCheckConstraint("CK_Presupuestos_NombreProyectoNoVacio", "TRIM([NombreProyecto]) <> ''");
            tabla.HasCheckConstraint("CK_Presupuestos_CodigoNoVacio", "TRIM([Codigo]) <> ''");

            // S3-T23 (RF-31): una confirmación tiene los cinco datos o no tiene ninguno. Y solo
            // puede estar desactualizado algo que alguna vez se confirmó.
            tabla.HasCheckConstraint(
                "CK_Presupuestos_ConfirmacionCompleta",
                "([FechaConfirmacion] IS NULL AND [TotalUYUConfirmado] IS NULL AND [TotalUSDConfirmado] IS NULL " +
                "AND [CotizacionConfirmada] IS NULL AND [FechaCotizacionConfirmada] IS NULL AND [ConfirmacionDesactualizada] = 0) " +
                "OR ([FechaConfirmacion] IS NOT NULL AND [TotalUYUConfirmado] IS NOT NULL AND [TotalUSDConfirmado] IS NOT NULL " +
                "AND [CotizacionConfirmada] IS NOT NULL AND [FechaCotizacionConfirmada] IS NOT NULL)");

            // RF-29: la cotización utilizada es estrictamente mayor que cero.
            tabla.HasCheckConstraint(
                "CK_Presupuestos_CotizacionConfirmadaPositiva",
                "[CotizacionConfirmada] IS NULL OR [CotizacionConfirmada] > 0");

            // S4-T14 (RF-44): si existe un PDF comercial, tiene que tener
            // tanto la referencia de Azure como su nombre comercial.
            // Si todavía no se cargó un PDF, ambos campos quedan en NULL.
            tabla.HasCheckConstraint(
                "CK_Presupuestos_PdfComercialCompleto",
                "([ReferenciaPdfComercial] IS NULL AND [NombrePdfComercial] IS NULL) OR " +
                "([ReferenciaPdfComercial] IS NOT NULL AND [NombrePdfComercial] IS NOT NULL " +
                "AND TRIM([ReferenciaPdfComercial]) <> '' AND TRIM([NombrePdfComercial]) <> '')");

            // S4-T15 (RF-44): solo puede estar desactualizado un PDF que existe.
            tabla.HasCheckConstraint(
                "CK_Presupuestos_PdfDesactualizadoConPdf",
                "[PdfComercialDesactualizado] = 0 OR [ReferenciaPdfComercial] IS NOT NULL");

            // S4-T15 (decisión de S4-T29, RF-34): todo PDF tiene su fecha de carga,
            // y sin PDF no puede haber fecha.
            tabla.HasCheckConstraint(
                "CK_Presupuestos_PdfComercialConFechaCarga",
                "([ReferenciaPdfComercial] IS NULL AND [FechaCargaPdfComercial] IS NULL) OR " +
                "([ReferenciaPdfComercial] IS NOT NULL AND [FechaCargaPdfComercial] IS NOT NULL)");

            // S4-T18 (RF-34 y RF-36):
            // El registro del envío debe estar completo.
            // Los tres campos deben ser NULL o estar informados.
            tabla.HasCheckConstraint(
                "CK_Presupuestos_EnvioCompleto",
                "([MedioEnvio] IS NULL AND [FechaEnvio] IS NULL " +
                "AND [FechaVencimiento] IS NULL) OR " +
                "([MedioEnvio] IS NOT NULL AND [FechaEnvio] IS NOT NULL " +
                "AND [FechaVencimiento] IS NOT NULL)");

            // Los únicos medios permitidos son
            // Correo electrónico (1) y WhatsApp (2).
            tabla.HasCheckConstraint(
                "CK_Presupuestos_MedioEnvioValido",
                "[MedioEnvio] IS NULL OR [MedioEnvio] IN (1, 2)");

            // El vencimiento debe ser posterior a la fecha del envío.
            tabla.HasCheckConstraint(
                "CK_Presupuestos_VencimientoPosteriorAlEnvio",
                "[FechaVencimiento] IS NULL OR [FechaVencimiento] > [FechaEnvio]");

            // S4-T20 (RF-35): solamente se permiten los ocho
            // motivos de rechazo del catálogo aprobado.
            // El motivo corresponde exclusivamente a un
            // presupuesto en estado Rechazado.
            tabla.HasCheckConstraint(
                "CK_Presupuestos_MotivoRechazoValido",
                "[MotivoRechazo] IS NULL OR " +
                "([Estado] = 5 AND [MotivoRechazo] IN (1, 2, 3, 4, 5, 6, 7, 8))");
        });




        builder.HasKey(p => p.Id);

        // Largo del código: "PRES-" (5) + fecha (8) + "-" + nombre (hasta 200) + "-" + correlativo (4) = 219.
        // Dejamos un poco de margen.
        builder.Property(p => p.Codigo)
            .IsRequired()
            .HasMaxLength(250);

        // El código no puede repetirse. Como lleva el correlativo, la base lo garantiza dos veces:
        // acá y en el índice del correlativo.
        builder.HasIndex(p => p.Codigo)
            .IsUnique();

        builder.Property(p => p.NumeroCorrelativo)
            .IsRequired();

        // El correlativo es global: no se reinicia por fecha, cliente ni tipo de proyecto (RF-01).
        // Por eso el índice único es sobre este campo solo.
        builder.HasIndex(p => p.NumeroCorrelativo)
            .IsUnique();

        // Mismo largo que el nombre de Cliente, Proveedor y Material.
        builder.Property(p => p.NombreProyecto)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(p => p.PlazoVigenciaDias)
            .IsRequired();

        // Guardamos el estado como número entero. Si no se informa, queda en Borrador
        // por el valor inicial de la propiedad en la entidad.
        builder.Property(p => p.Estado)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(p => p.FechaCreacion)
            .IsRequired();

        // Los totales confirmados ya vienen redondeados a dos decimales (RF-29). Usamos la
        // precisión máxima porque la suma de muchos conceptos puede ser un número muy grande.
        builder.Property(p => p.TotalUYUConfirmado)
            .HasPrecision(38, 2);

        builder.Property(p => p.TotalUSDConfirmado)
            .HasPrecision(38, 2);

        // La cotización se conserva sin redondear: misma precisión que los precios.
        builder.Property(p => p.CotizacionConfirmada)
            .HasPrecision(28, 10);

        // Es una propiedad calculada a partir de FechaConfirmacion: no tiene columna propia.
        builder.Ignore(p => p.TieneDatosConfirmados);

        // S4-T14: en SQL Server guardamos la referencia privada del archivo,
        // no los bytes del PDF ni una URL pública.
        builder.Property(p => p.ReferenciaPdfComercial)
            .HasMaxLength(250)
            .IsRequired(false);

        // Nombre comercial con el formato establecido en RF-44:
        // Pres. AAAAMMDD - Nombre del Proyecto.pdf
        builder.Property(p => p.NombrePdfComercial)
            .HasMaxLength(250)
            .IsRequired(false);

        // Esta propiedad se calcula a partir de la referencia del PDF.
        // No necesitamos una columna adicional en la base de datos.
        builder.Ignore(p => p.TienePdfComercial);

        // S4-T15: indica si el PDF dejó de estar vigente por modificaciones guardadas.
        // Los presupuestos que ya existían quedan en false.
        builder.Property(p => p.PdfComercialDesactualizado)
            .HasDefaultValue(false);

        // La vigencia se calcula con TienePdfComercial y PdfComercialDesactualizado.
        builder.Ignore(p => p.PdfComercialVigente);

        // S4-T15: fecha (UTC) de la última carga del PDF. Es NULL mientras no haya PDF.
        builder.Property(p => p.FechaCargaPdfComercial)
            .IsRequired(false);

        // S4-T18: el medio de envío se guarda como entero.
        // Es opcional mientras no se haya registrado el envío.
        builder.Property(p => p.MedioEnvio)
            .HasConversion<int>()
            .IsRequired(false);

        // Fecha calendario del envío externo.
        builder.Property(p => p.FechaEnvio)
            .IsRequired(false);

        // Fecha calculada según el plazo de vigencia.
        builder.Property(p => p.FechaVencimiento)
            .IsRequired(false);

        // S4-T20 (RF-35): el motivo de rechazo se almacena
        // como un entero correspondiente al catálogo aprobado.
        builder.Property(p => p.MotivoRechazo)
            .HasConversion<int>()
            .IsRequired(false);

        // Las relaciones son Restrict: no se puede borrar un cliente, un usuario ni un tipo de
        // proyecto que tenga presupuestos. (Clientes y usuarios de todas formas se inactivan.)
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

        // US-027: la relación con el proyecto es opcional y uno a uno. Al ser uno a uno, EF Core
        // crea un índice único sobre ProyectoId (dos presupuestos no pueden apuntar al mismo
        // proyecto) y le agrega un filtro para que los que no tienen proyecto (NULL) no choquen.
        builder.HasOne<Proyecto>()
            .WithOne()
            .HasForeignKey<Presupuesto>(p => p.ProyectoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}