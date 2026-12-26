using System.Net;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EOP.Gestion.Tests.Integracion;

// S5-T21: consulta y descarga del PDF original de las facturas (US-036, RF-83), por HTTP a la app entera. El
// servicio de almacenamiento es el real; lo simulado es Azure, así que se ve si se le llegó a pedir el archivo.
public sealed class DescargaPdfFacturasTests : IDisposable
{
    private const string Identidad = "usuario-de-prueba";
    private const string NombrePdf = "Factura \"año 1\".pdf";

    private static readonly byte[] Contenido = [0x25, 0x50, 0x44, 0x46, 0x00, 0xFF, 0x0A];

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly int _proyectoId;
    private readonly int _otroProyectoId;

    public DescargaPdfFacturasTests()
    {
        _proyectoId = CrearProyecto(1);
        _otroProyectoId = CrearProyecto(2);
        // El tipo que dice Azure no manda: la factura siempre se entrega como PDF.
        _fabrica.Azure.Responder = _ => AzureBlobSimulado.RespuestaConArchivo(Contenido, "text/html");
    }

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData(RolUsuario.Operador, true)]
    [InlineData(RolUsuario.Operador, false)]
    [InlineData(RolUsuario.Supervisor, true)]
    [InlineData(RolUsuario.Supervisor, false)]
    [InlineData(RolUsuario.Administrador, true)]
    [InlineData(RolUsuario.Administrador, false)]
    public async Task LosTresRolesVenYDescarganElPdfDeEsaFactura(RolUsuario rol, bool esVenta)
    {
        VincularUsuario(rol);
        // Las dos tienen el mismo Id en su tabla: cada ruta tiene que traer la suya.
        int venta = GuardarVenta(_proyectoId, "facturas-venta");
        int compra = GuardarCompra(_proyectoId, "facturas-compra");
        Assert.Equal(venta, compra);
        string categoria = esVenta ? "Venta" : "Compra";
        using HttpClient cliente = CrearCliente(rol.ToString());

        foreach (var (accion, disposicion) in new[] { ("Ver", "inline"), ("Descargar", "attachment") })
        {
            _fabrica.Azure.Pedidos.Clear();

            HttpResponseMessage respuesta = await cliente.GetAsync(Ruta(accion + categoria, _proyectoId, venta));

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Equal(Contenido, await respuesta.Content.ReadAsByteArrayAsync());
            Assert.Equal("application/pdf", respuesta.Content.Headers.ContentType!.MediaType);
            Assert.Equal(disposicion, respuesta.Content.Headers.ContentDisposition!.DispositionType);
            Assert.Equal(NombrePdf, respuesta.Content.Headers.ContentDisposition.FileNameStar);
            Assert.Equal("nosniff", Assert.Single(respuesta.Headers.GetValues("X-Content-Type-Options")));
            Assert.True(respuesta.Headers.CacheControl!.NoStore);

            AzureBlobSimulado.PedidoRecibido pedido = Assert.Single(_fabrica.Azure.Pedidos);
            Assert.Equal(HttpMethod.Get, pedido.Metodo);
            Assert.Contains($"/facturas-{categoria.ToLowerInvariant()}/", pedido.Direccion.AbsolutePath);

            // RNF-5: en la respuesta no viaja nada que permita encontrar el archivo en Azure.
            string encabezados = respuesta.Headers.ToString() + respuesta.Content.Headers;
            Assert.DoesNotContain("blob.core.windows.net", encabezados);
            Assert.DoesNotContain("x-ms-", encabezados);
        }
    }

    [Theory]
    // La sesión puede traer un rol válido, pero el usuario tiene que existir y estar activo en EOP.
    [InlineData(false, "Supervisor")]
    [InlineData(true, "RolInventado")]
    public async Task SinAutorizacion_SeRechazaSinPedirElArchivo(bool activo, string rolDeLaSesion)
    {
        VincularUsuario(RolUsuario.Supervisor, activo);
        int venta = GuardarVenta(_proyectoId);
        int compra = GuardarCompra(_proyectoId);
        using HttpClient cliente = CrearCliente(rolDeLaSesion);

        foreach (string ruta in Rutas(_proyectoId, venta, compra))
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);
        }

        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    // RF-78 y RF-83: una eliminada, una de otro proyecto y una inexistente responden igual.
    [Fact]
    public async Task FacturaQueNoEsActivaDelProyecto_DaNoEncontradoSinPedirElArchivo()
    {
        VincularUsuario(RolUsuario.Administrador);
        int ventaEliminada = GuardarVenta(_proyectoId, eliminada: true);
        int compraAjena = GuardarCompra(_otroProyectoId);
        int ventaAjena = GuardarVenta(_otroProyectoId, numero: 2);
        int compraEliminada = GuardarCompra(_proyectoId, numero: 2, eliminada: true);
        using HttpClient cliente = CrearCliente("Administrador");

        string[] rutas =
        [
            .. Rutas(_proyectoId, ventaEliminada, compraAjena),
            .. Rutas(_proyectoId, ventaAjena, compraEliminada),
            .. Rutas(_proyectoId, 999, 999),
            $"/PdfFacturas/DescargarVenta/{_proyectoId}",
            $"/PdfFacturas/VerCompra/{_proyectoId}?facturaId=abc"
        ];

        foreach (string ruta in rutas)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(ruta)).StatusCode);
        }

        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    [Theory]
    [InlineData("VerVenta", HttpStatusCode.NotFound, "BlobNotFound", "ArchivoNoEncontrado")]
    [InlineData("DescargarCompra", HttpStatusCode.ServiceUnavailable, "ServerBusy", "AlmacenamientoNoDisponible")]
    public async Task SiAzureNoEntregaElArchivo_VuelveALaPestaniaYLoInforma(
        string accion, HttpStatusCode estado, string codigo, string estadoRegistrado)
    {
        _fabrica.Azure.Responder = _ => AzureBlobSimulado.Respuesta(estado, codigo);

        await AssertInformaLaFallaAsync(accion);

        Assert.Contains(_fabrica.Logs.Entradas, e =>
            e.Nivel == LogLevel.Error && e.Valores.Contains("Estado=" + estadoRegistrado));
    }

    [Fact]
    public async Task SinElAlmacenamientoConfigurado_LoInformaYLaFichaSigueFuncionando()
    {
        _fabrica.CrearAlmacenamiento = () => throw new InvalidOperationException("Falta 'AlmacenamientoBlob:NombreCuenta'");

        await AssertInformaLaFallaAsync("DescargarVenta");
    }

    [Theory]
    [InlineData("Venta", "FacturasDeVenta", "FV-0001", "factura de venta")]
    [InlineData("Compra", "FacturasDeCompra", "FC-0001", "factura de compra")]
    public async Task ElListadoOfreceVerYDescargarSinExponerLaReferencia(
        string categoria, string seccion, string codigo, string nombre)
    {
        VincularUsuario(RolUsuario.Operador);
        int venta = GuardarVenta(_proyectoId, "pdf-de-prueba");
        int compra = GuardarCompra(_proyectoId, "pdf-de-prueba");
        int id = categoria == "Venta" ? venta : compra;
        using HttpClient cliente = CrearCliente("Operador");

        string ficha = WebUtility.HtmlDecode(
            await cliente.GetStringAsync($"/Proyectos/Detalle/{_proyectoId}?seccion={seccion}"));

        // El asistente de etiquetas escribe el href al final, por eso el target se busca antes.
        Assert.Matches($"<a [^>]*target=\"_blank\"[^>]*href=\"/PdfFacturas/Ver{categoria}/{_proyectoId}\\?facturaId={id}\"", ficha);
        Assert.Matches($"<a [^>]*href=\"/PdfFacturas/Descargar{categoria}/{_proyectoId}\\?facturaId={id}\"", ficha);
        Assert.Contains($"aria-label=\"Ver el PDF de la {nombre} {codigo} (se abre en otra pestaña)\"", ficha);
        Assert.Contains($"aria-label=\"Descargar el PDF de la {nombre} {codigo}\"", ficha);
        Assert.DoesNotContain("pdf-de-prueba", ficha);
    }

    private async Task AssertInformaLaFallaAsync(string accion)
    {
        VincularUsuario(RolUsuario.Supervisor);
        int venta = GuardarVenta(_proyectoId, "pdf-de-prueba");
        GuardarCompra(_proyectoId, "pdf-de-prueba");
        string seccion = accion.EndsWith("Venta") ? "FacturasDeVenta" : "FacturasDeCompra";
        using HttpClient cliente = CrearCliente("Supervisor");

        HttpResponseMessage respuesta = await cliente.GetAsync(Ruta(accion, _proyectoId, venta));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal($"/Proyectos/Detalle/{_proyectoId}?seccion={seccion}", respuesta.Headers.Location!.OriginalString);

        string ficha = WebUtility.HtmlDecode(await cliente.GetStringAsync(respuesta.Headers.Location));
        Assert.Contains(
            accion.StartsWith("Ver") ? "No se pudo abrir el PDF de la factura." : "No se pudo descargar el PDF de la factura.",
            ficha);
        Assert.DoesNotContain("pdf-de-prueba", ficha);
        Assert.DoesNotContain("AlmacenamientoBlob", ficha);
    }

    private static string Ruta(string accion, int proyectoId, int facturaId) =>
        $"/PdfFacturas/{accion}/{proyectoId}?facturaId={facturaId}";

    private static string[] Rutas(int proyectoId, int ventaId, int compraId) =>
    [
        Ruta("VerVenta", proyectoId, ventaId), Ruta("DescargarVenta", proyectoId, ventaId),
        Ruta("VerCompra", proyectoId, compraId), Ruta("DescargarCompra", proyectoId, compraId)
    ];

    private HttpClient CrearCliente(string rolDeLaSesion)
    {
        HttpClient cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rolDeLaSesion);
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad, Identidad);

        return cliente;
    }

    private void VincularUsuario(RolUsuario rol, bool activo = true)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
        Usuario usuario = contexto.Usuarios.Single(u => u.Id == _fabrica.UsuarioActivoId);
        (usuario.Rol, usuario.Activo, usuario.EntraObjectId) = (rol, activo, Identidad);
        contexto.SaveChanges();
    }

    private int CrearProyecto(int numero) => Guardar(new Proyecto
    {
        Codigo = $"PRO-20261226-PDFFACTURAS-{numero:0000}",
        NumeroCorrelativo = numero,
        Nombre = $"Obra {numero}",
        ClienteId = _fabrica.ClienteActivoId,
        TipoProyectoId = _fabrica.TipoProyectoId,
        ResponsableId = _fabrica.UsuarioActivoId,
        FechaInicio = new DateOnly(2026, 12, 20),
        FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
        FechaCreacion = new DateTime(2026, 12, 19, 15, 0, 0)
    }).Id;

    // La referencia tiene el formato que genera el almacenamiento: carpeta y un identificador sin guiones.
    private static string Referencia(string carpeta) => $"{carpeta}/{Guid.NewGuid():N}.pdf";

    private int GuardarVenta(int proyectoId, string carpeta = "facturas-venta", int numero = 1, bool eliminada = false) =>
        Guardar(new FacturaVenta(numero, proyectoId, _fabrica.ClienteActivoId, TipoComprobante.EFactura,
            new DateOnly(2026, 12, 1), "A", numero.ToString(), 100m, Moneda.UYU, "214873040018", "215521750017",
            null, null, Referencia(carpeta), NombrePdf), eliminada).Id;

    private int GuardarCompra(int proyectoId, string carpeta = "facturas-compra", int numero = 1, bool eliminada = false)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
        int proveedorId = contexto.Proveedores.Select(p => p.Id).FirstOrDefault();

        if (proveedorId == 0)
        {
            proveedorId = Guardar(DatosDePruebaProveedores.CrearProveedor(nombre: "Proveedor de prueba")).Id;
        }

        return Guardar(new FacturaCompra(numero, proyectoId, proveedorId, TipoComprobante.EFactura,
            new DateOnly(2026, 12, 1), "A", numero.ToString(), 100m, Moneda.UYU, "215521750017",
            null, null, Referencia(carpeta), NombrePdf), eliminada).Id;
    }

    private T Guardar<T>(T entidad, bool eliminada = false) where T : class
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
        contexto.Add(entidad);
        if (eliminada)
        {
            contexto.Entry(entidad).Property("Eliminada").CurrentValue = true;
        }

        contexto.SaveChanges();

        return entidad;
    }
}
