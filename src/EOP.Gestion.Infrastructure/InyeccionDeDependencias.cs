using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using EOP.Gestion.Core.Interfaces.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Usuarios;
using EOP.Gestion.Core.Interfaces.Clientes;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Clientes;
using EOP.Gestion.Infrastructure.Telefonia;
using EOP.Gestion.Infrastructure.Consultas.Proveedores;
using EOP.Gestion.Core.Interfaces.Materiales;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Materiales;
using EOP.Gestion.Core.Interfaces.Proveedores;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Proveedores;
using EOP.Gestion.Infrastructure.Consultas.Clientes;
using EOP.Gestion.Infrastructure.Consultas.Materiales;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Infrastructure.Consultas.Presupuestos;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Infrastructure.Almacenamiento;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Infrastructure.Integraciones.DatosUruguay;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Proyectos;
using EOP.Gestion.Infrastructure.Consultas.Proyectos;
using EOP.Gestion.Infrastructure.Excel;
using EOP.Gestion.Core.Interfaces.Documentos;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Documentos;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Facturacion;
using EOP.Gestion.Infrastructure.Consultas.Facturacion;
using EOP.Gestion.Core.CasosDeUso.Facturacion;

namespace EOP.Gestion.Infrastructure;

/// <summary>
/// Punto único de registro de los servicios de Infrastructure en el contenedor.
/// </summary>
public static class InyeccionDeDependencias
{
    public const string NombreCadenaConexion = "EopDb";

    public static IServiceCollection AgregarInfraestructura(this IServiceCollection services,IConfiguration configuration)
    {
        // La cadena nunca se versiona (RNF-2 / RNF-11): en desarrollo viene de
        // User Secrets y en Azure de la configuración del App Service.
        var cadenaConexion = configuration.GetConnectionString(NombreCadenaConexion);

        if (string.IsNullOrWhiteSpace(cadenaConexion))
        {
            throw new InvalidOperationException(
                $"Falta la cadena de conexión '{NombreCadenaConexion}'. En desarrollo, configurala con: " +
                $"dotnet user-secrets set \"ConnectionStrings:{NombreCadenaConexion}\" \"<cadena>\" " +
                "--project src/EOP.Gestion.WebApp");
        }

        services.AddDbContext<EopDbContext>(opciones => opciones.UseSqlServer(cadenaConexion));
        //AddDbContext<EopDbContext>: registra nuestro contexto para que la aplicación pueda utilizarlo.
        //UseSqlServer(cadenaConexion): indica que trabajaremos con SQL Server y proporciona los datos de conexión.

        // Registramos el repositorio de clientes para consultar sus datos.
        services.AddScoped<IRepositorioClientes, RepositorioClientes>();

        // Registramos el servicio encargado de consultar
        // y filtrar los clientes para el listado.
        services.AddScoped<ConsultarClientes>();

        // Registramos el servicio que consulta y filtra los materiales
        // por nombre, unidad y proveedor para el listado del catálogo.
        services.AddScoped<ConsultarMateriales>();

        // Registramos el servicio que consulta los proveedores existentes
        // para mostrarlos en el selector del formulario de materiales.
        services.AddScoped<ConsultarProveedoresParaSeleccion>();

        // Registramos el repositorio de proveedores para comprobar duplicados de nombre y RUT
        // y para guardar los proveedores nuevos.
        // También lo utilizaremos para comprobar que el proveedor
        // seleccionado al registrar un material exista.
        services.AddScoped<IRepositorioProveedores, RepositorioProveedores>();

        // Singleton: arma la lista de países una sola vez y no guarda nada de cada pedido,
        // así que todos los pedidos pueden compartir la misma instancia sin pisarse.
        services.AddSingleton<IServicioTelefonos, ServicioTelefonos>();

        services.AddScoped<IRepositorioUsuarios, RepositorioUsuarios>();
        //Cuando alguna clase necesite un IRepositorioUsuarios, creá y proporcionale una instancia de RepositorioUsuarios.


        // Registramos el repositorio de materiales.
        // Cuando una clase necesite IRepositorioMateriales,
        // ASP.NET Core le proporcionará RepositorioMateriales.
        services.AddScoped<IRepositorioMateriales, RepositorioMateriales>();

        // Registramos el repositorio de presupuestos, que guarda el presupuesto
        // y le asigna su código interno.
        services.AddScoped<IRepositorioPresupuestos, RepositorioPresupuestos>();
        
        // S4-T18: repositorio para registrar el envío comercial.
        services.AddScoped<IRepositorioEnvioPresupuesto, RepositorioPresupuestos>();

        // S4-T20: repositorio para registrar
        // las respuestas comerciales del cliente.
        services.AddScoped<IRepositorioRespuestaPresupuesto, RepositorioPresupuestos>();

        // S4-T27: repositorio para aprobar un presupuesto
        // junto con la creación de su proyecto.
        services.AddScoped<IRepositorioAprobacionPresupuesto, RepositorioPresupuestos>();

        services.AddScoped<IRepositorioConceptosPresupuesto, RepositorioConceptosPresupuesto>();

        // Registramos el repositorio de proyectos, que guarda el proyecto
        // y le asigna su código interno.
        services.AddScoped<IRepositorioProyectos, RepositorioProyectos>();

        // Guarda los datos de los documentos de cada proyecto (el archivo va a Blob Storage).
        services.AddScoped<IRepositorioDocumentos, RepositorioDocumentos>();

        services.AddScoped<IRepositorioFacturasVenta, RepositorioFacturasVenta>();

        services.AddScoped<ValidarFacturaVenta>();

        services.AddScoped<IRepositorioFacturasCompra, RepositorioFacturasCompra>();

        services.AddScoped<ValidarFacturaCompra>();

        // Consulta los datos que muestra la ficha de un proyecto.
        services.AddScoped<ConsultarProyectoDetalle>();

        services.AddScoped<ConsultarDatosRegistroFacturaVenta>();

        // Consulta las facturas de las pestañas de la ficha del proyecto.
        services.AddScoped<ConsultarFacturasProyecto>();

        // Marca como eliminadas las facturas de venta y de compra, sin borrarlas (US-049).
        services.AddScoped<IRepositorioEliminacionFacturas, RepositorioEliminacionFacturas>();

        // Consulta los proyectos que muestra el listado general.
        services.AddScoped<ConsultarProyectos>();

        services.AddScoped<ConsultarConceptosPresupuesto>();

        // Registramos el servicio que comprueba que el cliente
        // esté activo y que el tipo de proyecto exista.
        services.AddScoped<IConsultaReferenciasPresupuesto, ConsultaReferenciasPresupuesto>();

        // S4-T10 (US-014): lectura coherente de los datos guardados del presupuesto para el Excel
        // y el generador de la planilla con ClosedXML. El generador no guarda nada entre pedidos,
        // así que alcanza con una sola instancia para toda la aplicación.
        services.AddScoped<IConsultaDatosExcelPresupuesto, ConsultaDatosExcelPresupuesto>();
        services.AddSingleton<IGeneradorExcelPresupuesto, GeneradorExcelPresupuesto>();


        // Consulta los tipos de proyecto disponibles
        // para el formulario de creación de presupuestos.
        services.AddScoped<ConsultarTiposProyectoParaSeleccion>();

        // Registramos el servicio de almacenamiento de archivos privados (Azure Blob Storage).
        // Singleton: el cliente de Azure está pensado para reutilizarse y guarda en memoria el token
        // de acceso, así que conviene crearlo una sola vez y compartirlo.
        // Se crea la primera vez que alguien lo pide, no al arrancar: así la aplicación inicia
        // aunque Azure no esté disponible (RNF-13), y si falta configuración el error aparece claro
        // en la primera operación con archivos.
        services.AddSingleton<IServicioAlmacenamiento>(proveedorDeServicios =>
        {
            var opcionesAlmacenamiento = AlmacenamientoBlobOpciones.Leer(configuration);
            var contenedor = FabricaContenedorBlob.Crear(opcionesAlmacenamiento);
            var logger = proveedorDeServicios.GetRequiredService<ILogger<ServicioAlmacenamientoBlob>>();

            return new ServicioAlmacenamientoBlob(contenedor, logger);
        });

        // S4-T14: validación de la estructura interna de los PDF comerciales.
        services.AddScoped<IValidadorEstructuraPdf, ServicioValidacionEstructuraPdf>();

        AgregarServicioCotizaciones(services);

        return services;
    }

    // S3-T18: servicio de cotizaciones USD/UYU con datosUruguay (DT-12).
    private static void AgregarServicioCotizaciones(IServiceCollection services)
    {
        // La caché en memoria de ASP.NET Core. Es una sola para toda la instancia de la aplicación,
        // así que la comparten todos los usuarios. Llamarla dos veces no crea otra.
        services.AddMemoryCache();

        // El reloj del sistema. WebApp ya lo registra; TryAdd no lo duplica si ya está.
        services.TryAddSingleton(TimeProvider.System);

        // AddHttpClient registra ClienteDatosUruguay y le pasa un HttpClient ya configurado,
        // creado por IHttpClientFactory (no hacemos "new HttpClient()" a mano en cada consulta,
        // que puede agotar las conexiones del servidor).
        services.AddHttpClient<ClienteDatosUruguay>(cliente =>
            {
                cliente.BaseAddress = new Uri(ClienteDatosUruguay.UrlBase);
                cliente.Timeout = ClienteDatosUruguay.TiempoMaximoDeEspera;
                cliente.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            })
            // El servicio es Singleton, así que se queda con el mismo HttpClient toda la vida de la
            // aplicación. Para que igual se entere si cambia la dirección IP del proveedor (DNS),
            // le pedimos al manejador que renueve sus conexiones cada 15 minutos. Es la forma que
            // recomienda Microsoft para usar un cliente tipado dentro de un Singleton.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(15)
            })
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan);

        services.AddSingleton<BuscadorCotizacionesDatosUruguay>();

        // Singleton a propósito: la caché y los "turnos" por fecha tienen que ser los mismos para
        // todos los pedidos; si hubiera una instancia por pedido, cada una tendría sus propios turnos.
        services.AddSingleton<IServicioCotizaciones, ServicioCotizacionesDatosUruguay>();
    }
}
