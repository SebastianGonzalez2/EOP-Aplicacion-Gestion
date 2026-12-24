using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proveedores;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T20: listados de facturas de venta y compra de la ficha (US-036, RF-82), por HTTP a la app entera.
public sealed class ListadoFacturasProyectoTests : IDisposable
{
    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Ventas_MuestraSoloLasActivasDelProyectoConSusDatos(string rol)
    {
        int proyecto = CrearProyecto(1);
        int otroProyecto = CrearProyecto(2);
        GuardarVenta(1, proyecto, new DateOnly(2026, 12, 1));
        GuardarVenta(2, proyecto, new DateOnly(2026, 12, 15));
        GuardarVenta(3, proyecto, new DateOnly(2026, 12, 20), eliminada: true);
        GuardarVenta(4, otroProyecto, new DateOnly(2026, 12, 20));
        GuardarCompra(1, proyecto, new DateOnly(2026, 12, 20));

        string contenido = await LeerSeccionAsync(proyecto, "FacturasDeVenta", rol);

        // Las más nuevas primero, sin la eliminada, la de otro proyecto ni las de compra.
        Assert.Equal(["FV-0002", "FV-0001"], Codigos(contenido));
        Assert.Equal(
            ["FV-0002", "e-Factura (111)", "A", "2", "15/12/2026", "Cliente activo", "UYU 1.234,50"],
            Celdas(contenido).Take(7));
        Assert.Contains("Se muestran 2 facturas.", contenido);
    }

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Compras_MuestraSoloLasActivasDelProyectoConSusDatos(string rol)
    {
        int proyecto = CrearProyecto(1);
        int otroProyecto = CrearProyecto(2);
        GuardarCompra(1, proyecto, new DateOnly(2026, 12, 15), importe: 0.125m);
        GuardarCompra(2, proyecto, new DateOnly(2026, 12, 20), eliminada: true);
        GuardarCompra(3, otroProyecto, new DateOnly(2026, 12, 20));
        GuardarVenta(1, proyecto, new DateOnly(2026, 12, 20));

        string contenido = await LeerSeccionAsync(proyecto, "FacturasDeCompra", rol);

        // El importe original se muestra completo, sin redondearlo a dos decimales.
        Assert.Equal(
            ["FC-0001", "e-Factura (111)", "A", "1", "15/12/2026", "Proveedor de prueba", "UYU 0,125"],
            Celdas(contenido));
        Assert.Contains("Se muestra 1 factura.", contenido);
    }

    [Theory]
    [InlineData("FacturasDeVenta", "Todavía no hay facturas de venta registradas")]
    [InlineData("FacturasDeCompra", "Todavía no hay facturas de compra registradas")]
    public async Task SinFacturasActivas_MuestraLaSeccionVacia(string seccion, string mensaje)
    {
        int proyecto = CrearProyecto(1);
        int otroProyecto = CrearProyecto(2);
        GuardarVenta(1, otroProyecto, new DateOnly(2026, 12, 1));
        GuardarCompra(1, proyecto, new DateOnly(2026, 12, 1), eliminada: true);

        string contenido = await LeerSeccionAsync(proyecto, seccion, "Operador");

        Assert.Contains(mensaje, contenido);
        Assert.DoesNotContain("<table", contenido);
        // Al Operador no se le ofrece ninguna acción.
        Assert.DoesNotMatch("<(a|button|form)\\b", contenido);
    }

    // Con facturas cargadas, el alta sigue disponible según el rol y no hay acciones de edición.
    [Theory]
    [InlineData("Operador", "FacturasDeVenta", null)]
    [InlineData("Supervisor", "FacturasDeVenta", "/FacturasVenta/Registrar/")]
    [InlineData("Operador", "FacturasDeCompra", null)]
    [InlineData("Administrador", "FacturasDeCompra", "/FacturasCompra/Registrar/")]
    public async Task ConFacturas_SoloOfreceElAltaAQuienPuedeRegistrar(string rol, string seccion, string? ruta)
    {
        int proyecto = CrearProyecto(1);
        GuardarVenta(1, proyecto, new DateOnly(2026, 12, 1));
        GuardarCompra(1, proyecto, new DateOnly(2026, 12, 1));

        string contenido = await LeerSeccionAsync(proyecto, seccion, rol);

        string[] enlaces = Regex.Matches(contenido, "href=\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(ruta == null ? [] : [ruta + proyecto], enlaces);
    }

    // S5-T19 (US-049): con los servicios que registra la app. Las dos facturas tienen el mismo Id en su tabla.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FacturaEliminada_SaleDelListadoYDeSuContadorSinTocarLaOtraCategoriaNiElPdf(bool esVenta)
    {
        int proyecto = CrearProyecto(1);
        int venta = GuardarVenta(1, proyecto, new DateOnly(2026, 12, 1));
        int compra = GuardarCompra(1, proyecto, new DateOnly(2026, 12, 1));
        Assert.Equal(venta, compra);
        GuardarVenta(2, proyecto, new DateOnly(2026, 12, 2));
        GuardarCompra(2, proyecto, new DateOnly(2026, 12, 2));
        Guardar(contexto =>
        {
            Usuario supervisor = contexto.Usuarios.Single(u => u.Id == _fabrica.UsuarioActivoId);
            (supervisor.Rol, supervisor.EntraObjectId) = (RolUsuario.Supervisor, "supervisor-de-prueba");
            return () => supervisor.Id;
        });

        using (IServiceScope alcance = _fabrica.Services.CreateScope())
        {
            var eliminar = alcance.ServiceProvider.GetRequiredService<EliminarFactura>();
            Assert.Equal(ResultadoEliminarFactura.Eliminada, esVenta
                ? await eliminar.EliminarVentaAsync(venta, "supervisor-de-prueba")
                : await eliminar.EliminarCompraAsync(compra, "supervisor-de-prueba"));
        }

        string ventas = await LeerSeccionAsync(proyecto, "FacturasDeVenta", "Supervisor");
        string compras = await LeerSeccionAsync(proyecto, "FacturasDeCompra", "Supervisor");
        Assert.Equal(esVenta ? ["FV-0002"] : ["FV-0002", "FV-0001"], Codigos(ventas));
        Assert.Equal(esVenta ? ["FC-0002", "FC-0001"] : ["FC-0002"], Codigos(compras));
        Assert.Contains("Se muestra 1 factura.", esVenta ? ventas : compras);
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    private static string[] Celdas(string contenido) =>
        Regex.Matches(contenido, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline)
            .Select(celda => celda.Groups[1].Value.Trim())
            .ToArray();

    private static string[] Codigos(string contenido) =>
        Celdas(contenido).Where(celda => Regex.IsMatch(celda, "^F[VC]-")).ToArray();

    private async Task<string> LeerSeccionAsync(int proyectoId, string seccion, string rol)
    {
        using HttpClient cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);

        HttpResponseMessage respuesta = await cliente.GetAsync($"/Proyectos/Detalle/{proyectoId}?seccion={seccion}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        string ficha = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        return Regex.Match(ficha, "<div class=\"p-4\" data-seccion=.*?</section>", RegexOptions.Singleline).Value;
    }

    private int CrearProyecto(int numero) =>
        Guardar(contexto =>
        {
            var proyecto = new Proyecto
            {
                Codigo = $"PRO-20261207-FACTURAS-000{numero}",
                NumeroCorrelativo = numero,
                Nombre = "Obra " + numero,
                ClienteId = _fabrica.ClienteActivoId,
                TipoProyectoId = _fabrica.TipoProyectoId,
                ResponsableId = _fabrica.UsuarioActivoId,
                FechaInicio = new DateOnly(2026, 12, 10),
                FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
                FechaCreacion = new DateTime(2026, 12, 7, 15, 0, 0)
            };
            contexto.Proyectos.Add(proyecto);
            return () => proyecto.Id;
        });

    private int GuardarVenta(int numero, int proyectoId, DateOnly fecha, bool eliminada = false) =>
        Guardar(contexto =>
        {
            var factura = new FacturaVenta(numero, proyectoId, _fabrica.ClienteActivoId, TipoComprobante.EFactura,
                fecha, "A", numero.ToString(), 1234.5m, Moneda.UYU, "214873040018", "215521750017",
                null, null, "facturas/prueba.pdf", "prueba.pdf");
            contexto.FacturasVenta.Add(factura);
            contexto.Entry(factura).Property(f => f.Eliminada).CurrentValue = eliminada;
            return () => factura.Id;
        });

    private int GuardarCompra(
        int numero, int proyectoId, DateOnly fecha, bool eliminada = false, decimal importe = 100m) =>
        Guardar(contexto =>
        {
            Proveedor? proveedor = contexto.Proveedores.FirstOrDefault();

            if (proveedor == null)
            {
                proveedor = DatosDePruebaProveedores.CrearProveedor(nombre: "Proveedor de prueba");
                contexto.Proveedores.Add(proveedor);
                contexto.SaveChanges();
            }

            var factura = new FacturaCompra(numero, proyectoId, proveedor.Id, TipoComprobante.EFactura,
                fecha, "A", numero.ToString(), importe, Moneda.UYU, "215521750017",
                null, null, "facturas/prueba.pdf", "prueba.pdf");
            contexto.FacturasCompra.Add(factura);
            contexto.Entry(factura).Property(f => f.Eliminada).CurrentValue = eliminada;
            return () => factura.Id;
        });

    // Agrega con un contexto propio, guarda y devuelve el Id que asignó la base.
    private int Guardar(Func<EopDbContext, Func<int>> agregar)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        Func<int> obtenerId = agregar(contexto);
        contexto.SaveChanges();

        return obtenerId();
    }
}
