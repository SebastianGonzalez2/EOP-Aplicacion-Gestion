using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Usuarios;
using Microsoft.EntityFrameworkCore;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Proveedores;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.ServiciosDominio.Facturacion;


namespace EOP.Gestion.Infrastructure.Persistencia;

/// <summary>
/// Contexto de EF Core del sistema. Cada entidad tiene su DbSet acá y su
/// configuración (columnas, índices y restricciones) en la carpeta Configuraciones.
/// El modelo de datos se revisó en S1-T27.
/// </summary>
// DbContext es la clase de Entity Framework que permite trabajar
// con la base de datos desde C#.
// Nuestro EopDbContext utiliza SQL Server para guardar y consultar datos.
public class EopDbContext(DbContextOptions<EopDbContext> options)
    : DbContext(options)
{
    // DbSet representa un conjunto de entidades de tipo Usuario.
    // Permite consultar, agregar, modificar y eliminar usuarios
    // mediante Entity Framework, sin escribir SQL manualmente.
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Cliente> Clientes => Set<Cliente>();

    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<CuentaBancaria> CuentasBancarias => Set<CuentaBancaria>();

    // Representa los materiales registrados en el catálogo.
    public DbSet<Material> Materiales => Set<Material>();


    // Representa las relaciones entre materiales y proveedores.
    // Cada relación guarda el precio, la moneda y la fecha de actualización.
    public DbSet<MaterialProveedor> MaterialProveedores => Set<MaterialProveedor>();

    // Los presupuestos y los tipos de proyecto fijos que se les asignan (S2-T23).
    public DbSet<Presupuesto> Presupuestos => Set<Presupuesto>();
    public DbSet<TipoProyecto> TiposProyecto => Set<TipoProyecto>();

    // Las filas económicas del presupuesto y los tipos fijos de concepto (S3-T05).
    public DbSet<ConceptoPresupuesto> ConceptosPresupuesto => Set<ConceptoPresupuesto>();
    public DbSet<TipoConcepto> TiposConcepto => Set<TipoConcepto>();

    // Los tipos que forman la base de cálculo de cada concepto Margen (RF-27).
    public DbSet<MargenBaseTipo> MargenesBaseTipo => Set<MargenBaseTipo>();

    // El texto del relevamiento de cada presupuesto (S6-T01, RF-06).
    public DbSet<Relevamiento> Relevamientos => Set<Relevamiento>();

    public DbSet<Proyecto> Proyectos => Set<Proyecto>();

    public DbSet<FacturaVenta> FacturasVenta => Set<FacturaVenta>();

    public DbSet<FacturaCompra> FacturasCompra => Set<FacturaCompra>();

    // Los tipos fijos con los que se clasifican los documentos de un proyecto (RF-59).
    public DbSet<TipoDocumento> TiposDocumento => Set<TipoDocumento>();

    // Los documentos cargados en cada proyecto. El archivo está en Blob Storage (RNF-6).
    public DbSet<DocumentoProyecto> DocumentosProyecto => Set<DocumentoProyecto>();

    // Quiénes participan en cada proyecto (S4-T05).
    public DbSet<ParticipanteProyecto> ParticipantesProyecto => Set<ParticipanteProyecto>();

    // Nombre de la secuencia de SQL Server que entrega el correlativo global del código
    // de los presupuestos (el #### de PRES-AAAAMMDD-NOMBRE-####).
    public const string NombreSecuenciaPresupuestos = "SecuenciaPresupuestos";

    // La secuencia del correlativo de proyectos (el #### de PRO-AAAAMMDD-NOMBRE-####).
    // Es otra distinta porque los dos correlativos son independientes (RF-48).
    public const string NombreSecuenciaProyectos = "SecuenciaProyectos";

    // Correlativo global e independiente de las facturas de venta.
    public const string NombreSecuenciaFacturasVenta = "SecuenciaFacturasVenta";

    // El de las facturas de compra es otro, así una serie no afecta a la otra (RF-104).
    public const string NombreSecuenciaFacturasCompra = "SecuenciaFacturasCompra";

    // Se ejecuta cuando Entity Framework construye el modelo
    // de datos de la aplicación.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Busca y aplica las configuraciones de las entidades.
        // Por ejemplo: campos obligatorios, longitudes e índices únicos.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(EopDbContext).Assembly);

        // Secuencia del correlativo de presupuestos: arranca en 1, sube de a uno y llega hasta 9999
        // porque el código admite cuatro cifras. No es cíclica: al agotarse, SQL Server da error
        // en vez de repetir números, que es lo correcto para un código único.
        //
        // Solo se define con SQL Server: algunas pruebas crean la base en SQLite en memoria, que
        // no soporta secuencias y fallaría al crear las tablas. Esas pruebas no guardan
        // presupuestos; las que sí lo hacen usan SQL Server real.
        if (Database.IsSqlServer())
        {
            modelBuilder.HasSequence<int>(NombreSecuenciaPresupuestos)
                .StartsAt(GeneradorCodigoPresupuesto.CorrelativoMinimo)
                .IncrementsBy(1)
                .HasMin(GeneradorCodigoPresupuesto.CorrelativoMinimo)
                .HasMax(GeneradorCodigoPresupuesto.CorrelativoMaximo);

            // La de proyectos funciona igual, con su propia numeración.
            modelBuilder.HasSequence<int>(NombreSecuenciaProyectos)
                .StartsAt(GeneradorCodigoProyecto.CorrelativoMinimo)
                .IncrementsBy(1)
                .HasMin(GeneradorCodigoProyecto.CorrelativoMinimo)
                .HasMax(GeneradorCodigoProyecto.CorrelativoMaximo);

            // Las facturas de venta tienen su propio correlativo global.
            // Pueden superar las cuatro cifras.
            modelBuilder.HasSequence<int>(NombreSecuenciaFacturasVenta)
                .StartsAt(GeneradorCodigoFacturaVenta.CorrelativoMinimo)
                .IncrementsBy(1)
                .HasMin(GeneradorCodigoFacturaVenta.CorrelativoMinimo);

            // La de compras funciona igual, con su propia numeración.
            modelBuilder.HasSequence<int>(NombreSecuenciaFacturasCompra)
                .StartsAt(GeneradorCodigoFacturaCompra.CorrelativoMinimo)
                .IncrementsBy(1)
                .HasMin(GeneradorCodigoFacturaCompra.CorrelativoMinimo);
        }

        /*
            Podriamos poner:
        
            modelBuilder.ApplyConfiguration(
                new UsuarioConfiguracion());

           Y ahi iria directamente a la clase UsuarioConfiguracion.cs, pero tendriamos que hacer lo mismo para cada entidad digamos.

           Pero poniendo "typeof(EopDbContext).Assembly", le estamos diciendo que obtenga el ensamblado que contenga la clase
           EopDbContext, osea EOP.Gestion.Infrastructure. Y lo que hace es buscar dentro de ese ensamblado las clases que implementen "IEntityTypeConfiguration<T>"
           y despues aplica sus configuraciones (que el nombre sea unique, etc, etc)
        */
    }
}
