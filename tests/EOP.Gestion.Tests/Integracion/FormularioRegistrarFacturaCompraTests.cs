using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Facturacion;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EOP.Gestion.Tests.Integracion;

// S5-T14 a S5-T17: registro manual de facturas de compra (US-068), por HTTP a la app entera.
public sealed class FormularioRegistrarFacturaCompraTests : IDisposable
{
    // Distinto del RUT del cliente del proyecto, para comprobar que el receptor es EOP.
    private const string RutEop = "214873040018";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly CotizacionesHistoricasFalsas _cotizaciones = new();
    private readonly FallasDeLaBase _fallas = new();
    private readonly WebApplicationFactory<Program> _app;

    public FormularioRegistrarFacturaCompraTests() => _app = CrearApp(RutEop);

    public void Dispose()
    {
        _app.Dispose();
        _fabrica.Dispose();
    }

    [Theory]
    [InlineData("Administrador")]
    [InlineData("Supervisor")]
    public async Task Formulario_MuestraProyectoYEopComoSoloLectura(string rol)
    {
        int proyectoId = CrearProyecto();
        using HttpClient cliente = CrearCliente(rol);

        string html = WebUtility.HtmlDecode(await cliente.GetStringAsync(Ruta(proyectoId)));

        Assert.Contains("Registrar factura de compra", html);
        foreach (string valor in new[] { "Obra de prueba", "EOP", RutEop })
        {
            Assert.Matches($"<input[^>]*value=\"{valor}\"[^>]*readonly", html);
        }
    }

    [Fact]
    public async Task Formulario_OfreceLosCamposManualesYElPdf()
    {
        int proyectoId = CrearProyecto();
        int proveedorId = CrearProveedor("Ferretería Central");
        using HttpClient cliente = CrearCliente("Administrador");

        string html = WebUtility.HtmlDecode(await cliente.GetStringAsync(Ruta(proyectoId)));

        Assert.Matches($"<option value=\"{proveedorId}\">Ferretería Central</option>", Selector(html, "ProveedorId"));
        string tipos = Selector(html, "TipoComprobante");
        Assert.All(new[] { 101, 102, 103, 111, 112, 113 }, tipo => Assert.Contains($"value=\"{tipo}\"", tipos));
        Assert.Contains("Nota de crédito de e-Ticket (102)", tipos);
        Assert.All(
            new[] { "PdfOriginal", "FechaEmision", "Serie", "NumeroReal", "Importe", "Moneda" },
            campo => Assert.Contains($"name=\"{campo}\"", html));
        Assert.Contains("multipart/form-data", html);
        Assert.Contains("registrar-factura-venta.js", html);
        Assert.Contains("buscar-proveedor-factura.js", html);
    }

    [Fact]
    public async Task Formulario_SinProveedores_AvisaYNoPermiteGuardar()
    {
        int proyectoId = CrearProyecto();
        using HttpClient cliente = CrearCliente("Supervisor");

        string html = WebUtility.HtmlDecode(await cliente.GetStringAsync(Ruta(proyectoId)));

        Assert.Contains("Todavía no hay proveedores registrados", html);
        Assert.Matches("<button type=\"submit\"[^>]*disabled", html);
        Assert.DoesNotContain("/Proveedores/Registrar", html);
    }

    [Fact]
    public async Task Formulario_SinRutDeEopConfigurado_LoAvisa()
    {
        using WebApplicationFactory<Program> sinRut = CrearApp(string.Empty);
        using HttpClient cliente = sinRut.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, "Administrador");

        string html = WebUtility.HtmlDecode(await cliente.GetStringAsync(Ruta(CrearProyecto())));

        Assert.Contains("El RUT de EOP todavía no está configurado.", html);
    }

    [Fact]
    public async Task Post_Vacio_PideLosDatosObligatorios()
    {
        string html = await EnviarAsync(new(), nombreArchivo: null);

        Assert.All(
            new[]
            {
                "Seleccioná un proveedor.", "Seleccioná un tipo de comprobante.", "Seleccioná el PDF original.",
                "Ingresá la fecha de emisión.", "Ingresá la serie.", "Ingresá el número del comprobante.",
                "Ingresá el importe.", "Seleccioná una moneda."
            },
            mensaje => Assert.Contains(mensaje, html));
    }

    [Fact]
    public async Task Post_ProveedorInexistenteYArchivoQueNoEsPdf_SeRechazan()
    {
        string html = await EnviarAsync(new() { ["ProveedorId"] = "999999" }, "factura.exe");

        Assert.Contains("El proveedor seleccionado no existe.", html);
        Assert.Contains("El archivo debe estar en formato PDF.", html);
    }

    [Fact]
    public async Task Post_Rechazado_NoTomaDatosAutomaticosDelNavegador()
    {
        int proveedorId = CrearProveedor("Proveedor de prueba");
        _cotizaciones.Responder = _ => null;

        string html = await EnviarAsync(
            new()
            {
                ["ProveedorId"] = proveedorId.ToString(),
                ["TipoComprobante"] = "111",
                ["FechaEmision"] = "2026-12-20",
                ["Serie"] = "A",
                ["NumeroReal"] = "123",
                ["Importe"] = "100",
                ["Moneda"] = "1",
                ["NombreProyecto"] = "Otro proyecto",
                ["RutReceptor"] = "000000000000"
            },
            "factura.PDF");

        Assert.Contains(GuardarFacturaCompra.MensajeSinCotizacion, html);
        Assert.DoesNotContain("Otro proyecto", html);
        Assert.DoesNotContain("000000000000", html);
    }

    // ---------- Validaciones (S5-T15) ----------

    [Theory]
    [InlineData("Importe", "0", "El importe debe ser mayor que cero.")]
    [InlineData("Importe", "-1500", "El importe debe ser mayor que cero.")]
    [InlineData("Moneda", "3", null)]
    [InlineData("TipoComprobante", "999", null)]
    [InlineData("Serie", "---", "Ingresá la serie.")]
    [InlineData("NumeroReal", "...", "Ingresá el número del comprobante.")]
    public async Task Post_DatoInvalido_MarcaElCampoYNoSigue(string campo, string valor, string? mensaje)
    {
        Dictionary<string, string> campos = DatosValidos(CrearProveedor("Proveedor de prueba"));
        campos[campo] = valor;

        string html = await EnviarAsync(campos, "factura.pdf");

        Assert.Matches($"<span[^>]*field-validation-error[^>]*data-valmsg-for=\"{campo}\"", html);
        Assert.Contains(mensaje ?? string.Empty, html);
        Assert.Empty(ObtenerCompras());
    }

    [Fact]
    public async Task Post_PdfFalso_SeRechaza()
    {
        string html = await EnviarAsync(
            DatosValidos(CrearProveedor("Proveedor de prueba")),
            "factura.pdf",
            "%PDF-1.4\nDocumento falso\n%%EOF"u8.ToArray());

        Assert.Contains("Seleccioná un PDF válido", html);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Post_ComprobanteRepetido_SoloSeRechazaSiLaOtraCompraEstaActiva(bool eliminada)
    {
        int proveedorId = CrearProveedor("Proveedor de prueba");
        AgregarCompra(CrearProyecto(2), proveedorId, eliminada);

        HttpResponseMessage respuesta = await PublicarAsync(DatosValidos(proveedorId), "factura.pdf");

        if (eliminada)
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal(["FC-0001", "FC-0002"], ObtenerCompras().Select(factura => factura.Codigo));
            return;
        }

        Assert.Contains(
            "Ya existe una factura de compra activa con ese comprobante.",
            WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
        Assert.Single(ObtenerCompras());
    }

    // ---------- Guardado (S5-T16) ----------

    [Theory]
    [InlineData("Administrador")]
    [InlineData("Supervisor")]
    public async Task Post_Valido_GuardaLaFacturaYVuelveALaFichaConElCodigo(string rol)
    {
        int proveedorId = CrearProveedor("Proveedor de prueba");
        int proyectoId = CrearProyecto();
        using HttpClient cliente = CrearCliente(rol);

        HttpResponseMessage respuesta = await PublicarAsync(
            cliente, proyectoId, DatosValidos(proveedorId), "factura.pdf");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        string destino = respuesta.Headers.Location!.ToString();
        Assert.Equal($"/Proyectos/Detalle/{proyectoId}?seccion=FacturasDeCompra", destino);
        Assert.Contains(
            "La factura de compra FC-0001 se registró correctamente.",
            WebUtility.HtmlDecode(await cliente.GetStringAsync(destino)));

        FacturaCompra factura = Assert.Single(ObtenerCompras());
        Assert.Equal((proyectoId, proveedorId), (factura.ProyectoId, factura.ProveedorId));
        Assert.Equal(("A01", "12345", 1500m), (factura.Serie, factura.NumeroReal, factura.Importe));
        Assert.Equal((40.5m, new DateOnly(2026, 12, 20)), (factura.CotizacionAplicada, factura.FechaCotizacionAplicada));
        Assert.Matches("^facturas-compra/[0-9a-f]{32}\\.pdf$", factura.ReferenciaPdf);
        Assert.Single(_fabrica.Azure.Pedidos);
    }

    [Fact]
    public async Task Post_SinCotizacion_InformaElMotivoYNoGuardaNada()
    {
        _cotizaciones.Responder = _ =>
            throw new CotizacionNoDisponibleException(MotivoCotizacionNoDisponible.FallaDeConexion, null);

        string html = await EnviarAsync(DatosValidos(CrearProveedor("Proveedor de prueba")), "factura.pdf");

        Assert.Contains("No se guardó la factura. No se pudo obtener la cotización del dólar", html);
        Assert.Empty(ObtenerCompras());
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    // ---------- Fallas técnicas (S5-T17) ----------

    [Fact]
    public async Task Post_AzureNoDisponible_LoInformaConservaLosDatosYPermiteReintentar()
    {
        Dictionary<string, string> campos = DatosValidos(CrearProveedor("Proveedor de prueba"));
        int proyectoId = CrearProyecto();
        using HttpClient cliente = CrearCliente("Supervisor");
        _fabrica.Azure.Responder = _ => AzureBlobSimulado.Respuesta(HttpStatusCode.ServiceUnavailable, "ServerBusy");

        HttpResponseMessage rechazo = await PublicarAsync(cliente, proyectoId, campos, "factura.pdf");

        Assert.Equal(HttpStatusCode.OK, rechazo.StatusCode);
        string html = WebUtility.HtmlDecode(await rechazo.Content.ReadAsStringAsync());
        Assert.Contains(GuardarFacturaCompra.MensajeAlmacenamientoNoDisponible, html);
        Assert.Contains("value=\"12.345\"", html);
        Assert.Empty(ObtenerCompras());
        ComprobarErrorRegistrado("TipoError=AlmacenamientoNoDisponibleException");

        _fabrica.Azure.Responder = _ => AzureBlobSimulado.Respuesta(HttpStatusCode.Created);

        Assert.Equal(
            HttpStatusCode.Redirect,
            (await PublicarAsync(cliente, proyectoId, campos, "factura.pdf")).StatusCode);
        Assert.Single(ObtenerCompras());
    }

    [Fact]
    public async Task Post_AlmacenamientoSinConfigurar_LoInforma()
    {
        _fabrica.CrearAlmacenamiento = () => throw new InvalidOperationException("Falta AlmacenamientoBlob:NombreCuenta");

        string html = await EnviarAsync(DatosValidos(CrearProveedor("Proveedor de prueba")), "factura.pdf");

        Assert.Contains(GuardarFacturaCompra.MensajeAlmacenamientoNoDisponible, html);
        Assert.DoesNotContain("NombreCuenta", html);
        Assert.Empty(ObtenerCompras());
    }

    [Fact]
    public async Task Post_FallaLaBaseAlGuardar_LoInformaYBorraElPdfSubido()
    {
        _fallas.AlAgregar = new TimeoutException("detalle interno");
        _fabrica.Azure.Responder = pedido => AzureBlobSimulado.Respuesta(
            pedido.Metodo == HttpMethod.Delete ? HttpStatusCode.Accepted : HttpStatusCode.Created);

        string html = await EnviarAsync(DatosValidos(CrearProveedor("Proveedor de prueba")), "factura.pdf");

        Assert.Contains(GuardarFacturaCompra.MensajeFallaAlRegistrar, html);
        Assert.DoesNotContain("detalle interno", html);
        Assert.Empty(ObtenerCompras());
        Assert.Equal([HttpMethod.Put, HttpMethod.Delete], _fabrica.Azure.Pedidos.Select(p => p.Metodo));
        Assert.Equal(_fabrica.Azure.Pedidos[0].Direccion.AbsolutePath, _fabrica.Azure.Pedidos[1].Direccion.AbsolutePath);
        ComprobarErrorRegistrado("TipoError=TimeoutException");
    }

    [Fact]
    public async Task Post_FallaLaBaseAlValidar_LoInformaYNoSubeElPdf()
    {
        _fallas.AlValidar = new TimeoutException("detalle interno");

        string html = await EnviarAsync(DatosValidos(CrearProveedor("Proveedor de prueba")), "factura.pdf");

        Assert.Contains(GuardarFacturaCompra.MensajeFallaAlRegistrar, html);
        Assert.DoesNotContain("detalle interno", html);
        Assert.Empty(_fabrica.Azure.Pedidos);
        ComprobarErrorRegistrado("TipoError=TimeoutException");
    }

    private void ComprobarErrorRegistrado(string valor) =>
        Assert.Contains(_fabrica.Logs.Entradas, e => e.Nivel == LogLevel.Error && e.Valores.Contains(valor));

    private sealed class FallasDeLaBase
    {
        public Exception? AlValidar { get; set; }
        public Exception? AlAgregar { get; set; }
    }

    private List<FacturaCompra> ObtenerCompras()
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        return [.. alcance.ServiceProvider.GetRequiredService<EopDbContext>().FacturasCompra.OrderBy(f => f.Id)];
    }

    // SQLite no tiene secuencias: numeramos contando. El correlativo real se prueba en FacturasCompraSqlServerTests.
    private sealed class RepositorioSinSecuencia(EopDbContext contexto, FallasDeLaBase fallas) : IRepositorioFacturasCompra
    {
        private readonly RepositorioFacturasCompra _real = new(contexto);

        public Task<int> ObtenerSiguienteCorrelativoAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(contexto.FacturasCompra.Count() + 1);

        public Task<bool> ExisteComprobanteActivoAsync(
            string rutEmisor, TipoComprobante tipoComprobante, string serie, string numeroReal,
            CancellationToken cancellationToken = default) =>
            fallas.AlValidar != null
                ? Task.FromException<bool>(fallas.AlValidar)
                : _real.ExisteComprobanteActivoAsync(rutEmisor, tipoComprobante, serie, numeroReal, cancellationToken);

        public Task<bool> ExisteCorrelativoAsync(int numeroCorrelativo, CancellationToken cancellationToken = default) =>
            _real.ExisteCorrelativoAsync(numeroCorrelativo, cancellationToken);

        public Task<FacturaCompra?> ObtenerActivaDelProyectoAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default) =>
            _real.ObtenerActivaDelProyectoAsync(proyectoId, facturaId, cancellationToken);

        public Task<bool> AgregarAsync(FacturaCompra factura, CancellationToken cancellationToken = default) =>
            fallas.AlAgregar != null
                ? Task.FromException<bool>(fallas.AlAgregar)
                : _real.AgregarAsync(factura, cancellationToken);
    }

    private static Dictionary<string, string> DatosValidos(int proveedorId) => new()
    {
        ["ProveedorId"] = proveedorId.ToString(),
        ["TipoComprobante"] = "111",
        ["FechaEmision"] = "2026-12-20",
        ["Serie"] = "a-01",
        ["NumeroReal"] = "12.345",
        ["Importe"] = "1500",
        ["Moneda"] = "1"
    };

    private void AgregarCompra(int proyectoId, int proveedorId, bool eliminada)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var factura = new FacturaCompra(
            1, proyectoId, proveedorId, TipoComprobante.EFactura, new DateOnly(2026, 12, 20),
            "A01", "12345", 1500m, Moneda.UYU, contexto.Proveedores.Single(p => p.Id == proveedorId).Rut,
            null, null, "facturas/prueba.pdf", "factura.pdf");
        contexto.FacturasCompra.Add(factura);
        contexto.Entry(factura).Property(f => f.Eliminada).CurrentValue = eliminada;
        contexto.SaveChanges();
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Operador_NoPuedeRegistrarFacturas(string verbo)
    {
        using HttpClient cliente = CrearCliente("Operador");
        using var solicitud = new HttpRequestMessage(new HttpMethod(verbo), Ruta(CrearProyecto()));

        HttpResponseMessage respuesta = await cliente.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task ProyectoInexistente_Devuelve404()
    {
        using HttpClient cliente = CrearCliente("Administrador");

        HttpResponseMessage respuesta = await cliente.GetAsync(Ruta(999999));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task Post_SinTokenEsRechazado()
    {
        using HttpClient cliente = CrearCliente("Supervisor");
        using var contenido = new FormUrlEncodedContent(new Dictionary<string, string>());

        HttpResponseMessage respuesta = await cliente.PostAsync(Ruta(CrearProyecto()), contenido);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // El RUT se fija acá para no depender de la configuración de la máquina donde corren las pruebas.
    private WebApplicationFactory<Program> CrearApp(string rutEop) =>
        _fabrica.WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration((_, configuracion) =>
                configuracion.AddInMemoryCollection(new Dictionary<string, string?> { ["Facturacion:RutEop"] = rutEop }))
            .ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton<IServicioCotizaciones>(_cotizaciones);
                servicios.AddSingleton(_fallas);
                servicios.AddScoped<IRepositorioFacturasCompra, RepositorioSinSecuencia>();
                servicios.AddSingleton<TimeProvider>(new RelojFijo(new DateTimeOffset(2026, 12, 23, 15, 0, 0, TimeSpan.Zero)));
            }));

    private static string Ruta(int proyectoId) => $"/FacturasCompra/Registrar/{proyectoId}";

    private static string Selector(string html, string id) =>
        Regex.Match(html, $"<select[^>]*id=\"{id}\".*?</select>", RegexOptions.Singleline).Value;

    // Para los envíos que se rechazan: vuelve a mostrar el formulario y devolvemos su HTML.
    private async Task<string> EnviarAsync(
        Dictionary<string, string> campos, string? nombreArchivo, byte[]? pdf = null)
    {
        HttpResponseMessage respuesta = await PublicarAsync(campos, nombreArchivo, pdf);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task<HttpResponseMessage> PublicarAsync(
        Dictionary<string, string> campos, string? nombreArchivo, byte[]? pdf = null)
    {
        using HttpClient cliente = CrearCliente("Administrador");
        return await PublicarAsync(cliente, CrearProyecto(), campos, nombreArchivo, pdf);
    }

    // Abre el formulario para obtener el token antifalsificación y lo envía como multipart.
    private static async Task<HttpResponseMessage> PublicarAsync(
        HttpClient cliente, int proyectoId, Dictionary<string, string> campos, string? nombreArchivo, byte[]? pdf = null)
    {
        string ruta = Ruta(proyectoId);
        string formulario = await cliente.GetStringAsync(ruta);
        using var contenido = new MultipartFormDataContent();
        contenido.Add(
            new StringContent(Regex.Match(formulario, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value),
            "__RequestVerificationToken");

        foreach (var (nombre, valor) in campos)
        {
            contenido.Add(new StringContent(valor), nombre);
        }

        if (nombreArchivo != null)
        {
            contenido.Add(new ByteArrayContent(pdf ?? PdfDePrueba.Crear()), "PdfOriginal", nombreArchivo);
        }

        return await cliente.PostAsync(ruta, contenido);
    }

    private HttpClient CrearCliente(string rol)
    {
        HttpClient cliente = _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);
        return cliente;
    }

    private int CrearProveedor(string nombre)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var proveedor = DatosDePruebaProveedores.CrearProveedor(nombre);
        contexto.Proveedores.Add(proveedor);
        contexto.SaveChanges();

        return proveedor.Id;
    }

    private int CrearProyecto(int correlativo = 1)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var proyecto = new Proyecto
        {
            Codigo = $"PRO-20261222-COMPRAS-{correlativo:D4}",
            NumeroCorrelativo = correlativo,
            Nombre = "Obra de prueba",
            ClienteId = _fabrica.ClienteActivoId,
            TipoProyectoId = _fabrica.TipoProyectoId,
            ResponsableId = _fabrica.UsuarioActivoId,
            FechaInicio = new DateOnly(2026, 12, 22),
            FechaEstimadaFinalizacion = new DateOnly(2027, 2, 20),
            FechaCreacion = new DateTime(2026, 12, 22)
        };
        proyecto.IncorporarParticipante(_fabrica.UsuarioActivoId);
        contexto.Proyectos.Add(proyecto);
        contexto.SaveChanges();

        return proyecto.Id;
    }
}
