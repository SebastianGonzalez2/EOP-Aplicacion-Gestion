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
            Celdas(contenido).Take(7));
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

        // Sin contar los de ver y descargar el PDF de cada factura (DescargaPdfFacturasTests).
        string[] enlaces = Regex.Matches(contenido, "href=\"([^\"]*)\"").Select(m => m.Groups[1].Value)
            .Where(enlace => !enlace.StartsWith("/PdfFacturas/")).ToArray();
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
        VincularUsuario(RolUsuario.Supervisor);

        using (IServiceScope alcance = _fabrica.Services.CreateScope())
        {
            var eliminar = alcance.ServiceProvider.GetRequiredService<EliminarFactura>();
            Assert.Equal(ResultadoEliminarFactura.Eliminada, esVenta
                ? await eliminar.EliminarVentaAsync(proyecto, venta, "supervisor-de-prueba")
                : await eliminar.EliminarCompraAsync(proyecto, compra, "supervisor-de-prueba"));
        }

        string ventas = await LeerSeccionAsync(proyecto, "FacturasDeVenta", "Supervisor");
        string compras = await LeerSeccionAsync(proyecto, "FacturasDeCompra", "Supervisor");
        Assert.Equal(esVenta ? ["FV-0002"] : ["FV-0002", "FV-0001"], Codigos(ventas));
        Assert.Equal(esVenta ? ["FC-0002", "FC-0001"] : ["FC-0002"], Codigos(compras));
        Assert.Contains("Se muestra 1 factura.", esVenta ? ventas : compras);
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    // S5-T18 (US-049): el botón y la confirmación de cada factura, y los envíos a la app entera.
    [Theory]
    [InlineData("Supervisor", "FacturasDeVenta", "/EliminacionFacturas/Venta/", "FV-0001")]
    [InlineData("Administrador", "FacturasDeCompra", "/EliminacionFacturas/Compra/", "FC-0001")]
    public async Task ConPermiso_CadaFacturaTieneSuConfirmacionConTokenYSinEnlaces(
        string rol, string seccion, string ruta, string codigo)
    {
        int proyecto = CrearProyecto(1);
        GuardarVenta(1, proyecto, new DateOnly(2026, 12, 1));
        GuardarCompra(1, proyecto, new DateOnly(2026, 12, 1));

        string contenido = await LeerSeccionAsync(proyecto, seccion, rol);

        // El botón de la fila solo abre el diálogo: lo único que envía está adentro del formulario.
        Assert.Contains($"data-bs-target=\"#confirmarEliminarFactura-", contenido);
        Assert.Contains($"{codigo}?", contenido);
        string formulario = Assert.Single(Regex.Matches(contenido, "<form.*?</form>", RegexOptions.Singleline)).Value;
        Assert.Contains($"method=\"post\" action=\"{ruta}{proyecto}\"", formulario);
        Assert.Contains("__RequestVerificationToken", formulario);
        Assert.Contains("data-bs-dismiss=\"modal\"", formulario);
        Assert.Contains("Serie A, número 1", formulario);
    }

    [Theory]
    [InlineData("FacturasDeVenta")]
    [InlineData("FacturasDeCompra")]
    public async Task Operador_NoVeAccionesDeEliminacion(string seccion)
    {
        int proyecto = CrearProyecto(1);
        GuardarVenta(1, proyecto, new DateOnly(2026, 12, 1));
        GuardarCompra(1, proyecto, new DateOnly(2026, 12, 1));

        string contenido = await LeerSeccionAsync(proyecto, seccion, "Operador");

        Assert.DoesNotMatch("<(button|form)\\b", contenido);
    }

    [Theory]
    [InlineData(RolUsuario.Supervisor, true)]
    [InlineData(RolUsuario.Administrador, false)]
    public async Task Confirmada_EliminaSoloEsaFacturaYLoInforma(RolUsuario rol, bool esVenta)
    {
        int proyecto = CrearProyecto(1);
        int venta = GuardarVenta(1, proyecto, new DateOnly(2026, 12, 1));
        int compra = GuardarCompra(1, proyecto, new DateOnly(2026, 12, 1));
        VincularUsuario(rol);
        using HttpClient cliente = CrearCliente(rol.ToString());

        HttpResponseMessage respuesta = await EliminarAsync(cliente, proyecto, esVenta, esVenta ? venta : compra);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(
            $"/Proyectos/Detalle/{proyecto}?seccion={(esVenta ? "FacturasDeVenta" : "FacturasDeCompra")}",
            respuesta.Headers.Location!.OriginalString);
        Assert.Equal((esVenta, !esVenta), Eliminadas(venta, compra));
        string destino = WebUtility.HtmlDecode(await cliente.GetStringAsync(respuesta.Headers.Location));
        Assert.Contains(esVenta ? "La factura de venta se eliminó" : "La factura de compra se eliminó", destino);
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FacturaDeOtroProyecto_NoSeEliminaYSeAvisa(bool esVenta)
    {
        int proyecto = CrearProyecto(1);
        int otroProyecto = CrearProyecto(2);
        int venta = GuardarVenta(1, otroProyecto, new DateOnly(2026, 12, 1));
        int compra = GuardarCompra(1, otroProyecto, new DateOnly(2026, 12, 1));
        VincularUsuario(RolUsuario.Administrador);
        using HttpClient cliente = CrearCliente("Administrador");

        HttpResponseMessage respuesta = await EliminarAsync(cliente, proyecto, esVenta, esVenta ? venta : compra);

        Assert.Equal((false, false), Eliminadas(venta, compra));
        string destino = WebUtility.HtmlDecode(await cliente.GetStringAsync(respuesta.Headers.Location));
        Assert.Contains("entre las activas del proyecto", destino);
        Assert.DoesNotContain("se eliminó correctamente", destino);
    }

    [Theory]
    // El Operador no pasa el [Authorize]; los otros dos sí, pero en la base no pueden eliminar.
    [InlineData("Operador", RolUsuario.Operador, true)]
    [InlineData("Supervisor", RolUsuario.Operador, true)]
    [InlineData("Administrador", RolUsuario.Administrador, false)]
    public async Task SinPermiso_SeRechazaSinModificarNada(string rolDeLaSesion, RolUsuario rolEnLaBase, bool activo)
    {
        int proyecto = CrearProyecto(1);
        int venta = GuardarVenta(1, proyecto, new DateOnly(2026, 12, 1));
        int compra = GuardarCompra(1, proyecto, new DateOnly(2026, 12, 1));
        VincularUsuario(rolEnLaBase, activo);
        using HttpClient cliente = CrearCliente(rolDeLaSesion);
        // El Operador no tiene formulario de eliminación: su token sale del de la carga de documentos.
        string token = await LeerTokenAsync(cliente, proyecto, "Documentos");

        Assert.Equal(HttpStatusCode.Forbidden, (await PublicarAsync(cliente, proyecto, "Venta", venta, token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PublicarAsync(cliente, proyecto, "Compra", compra, token)).StatusCode);
        Assert.Equal((false, false), Eliminadas(venta, compra));
    }

    [Theory]
    [InlineData("Venta")]
    [InlineData("Compra")]
    public async Task SinTokenSinConfirmacionOPorGet_NoElimina(string accion)
    {
        int proyecto = CrearProyecto(1);
        int venta = GuardarVenta(1, proyecto, new DateOnly(2026, 12, 1));
        int compra = GuardarCompra(1, proyecto, new DateOnly(2026, 12, 1));
        VincularUsuario(RolUsuario.Administrador);
        using HttpClient cliente = CrearCliente("Administrador");
        string token = await LeerTokenAsync(cliente, proyecto, "Documentos");

        HttpResponseMessage sinToken = await PublicarAsync(cliente, proyecto, accion, venta, token: null);
        HttpResponseMessage sinConfirmar = await PublicarAsync(cliente, proyecto, accion, venta, token, confirmar: false);
        HttpResponseMessage porGet = await cliente.GetAsync(
            $"/EliminacionFacturas/{accion}/{proyecto}?facturaId={venta}&confirmar=true");

        Assert.Equal(HttpStatusCode.BadRequest, sinToken.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, sinConfirmar.StatusCode);
        Assert.False(porGet.IsSuccessStatusCode);
        Assert.Equal((false, false), Eliminadas(venta, compra));
    }

    private async Task<HttpResponseMessage> EliminarAsync(HttpClient cliente, int proyectoId, bool esVenta, int facturaId)
    {
        // El token sale de un formulario de la misma sesión, como en el navegador.
        string token = await LeerTokenAsync(cliente, proyectoId, "Documentos");

        return await PublicarAsync(cliente, proyectoId, esVenta ? "Venta" : "Compra", facturaId, token);
    }

    private static async Task<string> LeerTokenAsync(HttpClient cliente, int proyectoId, string seccion)
    {
        string ficha = await cliente.GetStringAsync($"/Proyectos/Detalle/{proyectoId}?seccion={seccion}");

        return Regex.Match(ficha, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    }

    private static Task<HttpResponseMessage> PublicarAsync(
        HttpClient cliente, int proyectoId, string accion, int facturaId, string? token, bool confirmar = true)
    {
        var campos = new Dictionary<string, string>
        {
            ["facturaId"] = facturaId.ToString(),
            ["confirmar"] = confirmar.ToString()
        };

        if (token != null)
        {
            campos["__RequestVerificationToken"] = token;
        }

        return cliente.PostAsync($"/EliminacionFacturas/{accion}/{proyectoId}", new FormUrlEncodedContent(campos));
    }

    private HttpClient CrearCliente(string rol)
    {
        HttpClient cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad, "supervisor-de-prueba");

        return cliente;
    }

    // El usuario de EOP que corresponde a la identidad "supervisor-de-prueba", con el rol que se pida.
    private void VincularUsuario(RolUsuario rol, bool activo = true) =>
        Guardar(contexto =>
        {
            Usuario usuario = contexto.Usuarios.Single(u => u.Id == _fabrica.UsuarioActivoId);
            (usuario.Rol, usuario.Activo, usuario.EntraObjectId) = (rol, activo, "supervisor-de-prueba");
            return () => usuario.Id;
        });

    private (bool Venta, bool Compra) Eliminadas(int ventaId, int compraId)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        return (contexto.FacturasVenta.Single(f => f.Id == ventaId).Eliminada,
            contexto.FacturasCompra.Single(f => f.Id == compraId).Eliminada);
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
