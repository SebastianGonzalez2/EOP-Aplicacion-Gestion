using System.Globalization;
using System.Net;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Cotizaciones;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static EOP.Gestion.Tests.Integracion.RegistroFacturasTests;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.ChangeTracking;


namespace EOP.Gestion.Tests.Integracion;

// S5-T26: altas manuales de facturas que se guardan (US-048 y US-068), por HTTP a la app entera contra SQL Server.
// Así el código interno sale de la secuencia real y no de un reemplazo, como en las pruebas con SQLite.
// Lo único simulado es lo externo: Azure, la cotización y el inicio de sesión.
public sealed class RegistroFacturasSqlServerTests : IAsyncLifetime
{
    private const string RutEop = "214873040018";
    private const string RutCliente = "215521750017";
    private const string RutProveedor = "215521750017";

    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly CotizacionesHistoricasFalsas _cotizaciones = new();
    private readonly List<WebApplicationFactory<Program>> _apps = [];

    private int _clienteId;
    private int _proveedorId;
    private int _proyectoId;
    private int _otroProyectoId;

    public async Task InitializeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync();

        var cliente = new Cliente
        {
            Nombre = "Cliente de prueba",
            Rut = RutCliente,
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var responsable = new Usuario
        {
            NombreCompleto = "Usuario de prueba",
            CorreoCorporativo = "prueba@eop.com.uy",
            Rol = RolUsuario.Supervisor,
            Activo = true
        };
        var proveedor = DatosDePruebaProveedores.CrearProveedor(rut: RutProveedor);
        contexto.AddRange(cliente, responsable, proveedor);
        await contexto.SaveChangesAsync();

        int tipoProyectoId = (await contexto.TiposProyecto.FirstAsync()).Id;
        Proyecto[] proyectos =
        [
            .. new[] { 1, 2 }.Select(numero => new Proyecto
            {
                Codigo = $"PRO-20261220-OBRA-{numero:D4}",
                NumeroCorrelativo = numero,
                Nombre = $"Obra de prueba {numero}",
                ClienteId = cliente.Id,
                ResponsableId = responsable.Id,
                TipoProyectoId = tipoProyectoId,
                FechaInicio = new DateOnly(2026, 12, 20),
                FechaEstimadaFinalizacion = new DateOnly(2027, 2, 20),
                FechaCreacion = new DateTime(2026, 12, 20, 15, 0, 0)
            })
        ];
        contexto.Proyectos.AddRange(proyectos);
        await contexto.SaveChangesAsync();

        (_clienteId, _proveedorId) = (cliente.Id, proveedor.Id);
        (_proyectoId, _otroProyectoId) = (proyectos[0].Id, proyectos[1].Id);
    }

    public async Task DisposeAsync()
    {
        _apps.ForEach(app => app.Dispose());
        _fabrica.Dispose();

        if (ServidorSqlDePrueba.EstaDisponible)
        {
            using EopDbContext contexto = CrearContexto();
            await contexto.Database.EnsureDeletedAsync();
        }
    }

    // ---------- Caminos correctos ----------

    [FactConSqlServer]
    public async Task CompraEnDolares_GuardaTodosLosDatosYSubeElPdfAlAlmacenamientoPrivado()
    {
        var publicacion = new DateOnly(2026, 12, 18);
        _cotizaciones.Responder = fecha => new CotizacionUsd(40.123456m, publicacion, fecha);
        Dictionary<string, string> datos = DatosValidos("Compra", _proveedorId);
        datos["Moneda"] = "2";
        datos["Importe"] = "1500.25";
        // Datos que pone el servidor y que alguien intenta cambiar desde el navegador.
        datos["ProyectoId"] = _otroProyectoId.ToString();
        datos["RutEmisor"] = "000000000000";
        datos["Codigo"] = "FC-9999";
        datos["NumeroCorrelativo"] = "9999";
        datos["ReferenciaPdf"] = "facturas-compra/otro.pdf";
        byte[] pdf = PdfDePrueba.Crear();
        using HttpClient cliente = CrearCliente(CrearApp(), "Administrador");

        await RegistrarAsync(cliente, "Compra", _proyectoId, datos, pdf);

        using EopDbContext contexto = CrearContexto();
        FacturaCompra factura = await contexto.FacturasCompra.SingleAsync();
        Assert.Equal(("FC-0001", 1), (factura.Codigo, factura.NumeroCorrelativo));
        Assert.Equal((_proyectoId, _proveedorId), (factura.ProyectoId, factura.ProveedorId));
        Assert.Equal(
            (TipoComprobante.EFactura, new DateOnly(2026, 12, 20)),
            (factura.TipoComprobante, factura.FechaEmision));
        Assert.Equal((RutProveedor, "A01", "12345"), (factura.RutEmisor, factura.Serie, factura.NumeroReal));
        Assert.Equal((1500.25m, Moneda.USD), (factura.Importe, factura.Moneda));
        Assert.Equal((40.123456m, publicacion), (factura.CotizacionAplicada, factura.FechaCotizacionAplicada));
        Assert.Equal("factura.pdf", factura.NombrePdf);
        Assert.False(factura.Eliminada);
        Assert.Matches("^facturas-compra/[0-9a-f]{32}\\.pdf$", factura.ReferenciaPdf);

        AzureBlobSimulado.PedidoRecibido pedido = Assert.Single(_fabrica.Azure.Pedidos);
        Assert.Equal(HttpMethod.Put, pedido.Metodo);
        Assert.EndsWith(factura.ReferenciaPdf, pedido.Direccion.AbsolutePath);
        Assert.Equal(pdf, pedido.Cuerpo);
        Assert.Equal("application/pdf", pedido.Encabezados["x-ms-blob-content-type"]);
    }

    [TheoryConSqlServer]
    [InlineData("Venta")]
    [InlineData("Compra")]
    public async Task LosSeisTiposDeComprobante_SeRegistranDesdeElFormulario(string categoria)
    {
        int[] tipos = [101, 102, 103, 111, 112, 113];
        using HttpClient cliente = CrearCliente(CrearApp(), "Supervisor");

        foreach (int tipo in tipos)
        {
            Dictionary<string, string> datos = DatosValidos(categoria, _proveedorId);
            datos["TipoComprobante"] = tipo.ToString();

            // Mismo emisor, serie y número: lo que distingue a cada comprobante es el tipo.
            await RegistrarAsync(cliente, categoria, _proyectoId, datos);
        }

        using EopDbContext contexto = CrearContexto();
        TipoComprobante[] guardados = categoria == "Venta"
            ? await contexto.FacturasVenta.OrderBy(f => f.Id).Select(f => f.TipoComprobante).ToArrayAsync()
            : await contexto.FacturasCompra.OrderBy(f => f.Id).Select(f => f.TipoComprobante).ToArrayAsync();
        Assert.Equal(tipos, guardados.Select(tipo => (int)tipo));
    }

    // ---------- Códigos ----------

    [FactConSqlServer]
    public async Task Codigos_SonCorrelativosPorCategoriaSinReiniciarPorProyecto()
    {
        using HttpClient cliente = CrearCliente(CrearApp(), "Administrador");

        Dictionary<string, string> Comprobante(string categoria, string numero)
        {
            Dictionary<string, string> datos = DatosValidos(categoria, _proveedorId);
            datos["NumeroReal"] = numero;
            datos["Codigo"] = "FV-9999";
            return datos;
        }

        Assert.Contains("FV-0001", await RegistrarAsync(cliente, "Venta", _proyectoId, Comprobante("Venta", "1")));
        Assert.Contains("FV-0002", await RegistrarAsync(cliente, "Venta", _otroProyectoId, Comprobante("Venta", "2")));
        Assert.Contains("FC-0001", await RegistrarAsync(cliente, "Compra", _proyectoId, Comprobante("Compra", "1")));

        // Un comprobante repetido se rechaza antes de pedir número, así que no deja un hueco.
        string ruta = Ruta("Venta", _proyectoId);
        HttpResponseMessage repetido = await PublicarAsync(
            cliente, ruta, ruta, Comprobante("Venta", "1"), PdfDePrueba.Crear());
        Assert.Equal(HttpStatusCode.OK, repetido.StatusCode);

        Assert.Contains("FV-0003", await RegistrarAsync(cliente, "Venta", _proyectoId, Comprobante("Venta", "3")));
        Assert.Contains("FC-0002", await RegistrarAsync(cliente, "Compra", _otroProyectoId, Comprobante("Compra", "2")));
    }

    // Ni siquiera una factura eliminada libera su código ni su correlativo (US-048 y US-068).
    [TheoryConSqlServer]
    [InlineData("FV-0001", 2, "IX_FacturasVenta_Codigo")]
    [InlineData("FV-0002", 1, "IX_FacturasVenta_NumeroCorrelativo")]
    public async Task Venta_CodigoOCorrelativoRepetido_LoRechazaLaBase(string codigo, int correlativo, string indice)
    {
        FacturaVenta Factura(int numero) => new(
            numero, _proyectoId, _clienteId, TipoComprobante.EFactura, new DateOnly(2026, 12, 20), "A",
            Guid.NewGuid().ToString("N"), 1500m, Moneda.UYU, RutEop, RutCliente, null, null,
            "facturas-venta/prueba.pdf", "factura.pdf");

        using (EopDbContext contexto = CrearContexto())
        {
            contexto.Add(Factura(1)).Property(f => f.Eliminada).CurrentValue = true;
            await contexto.SaveChangesAsync();
        }

        using EopDbContext otro = CrearContexto();
        var repetida = otro.Add(Factura(correlativo));
        repetida.Property(f => f.Codigo).CurrentValue = codigo;

        DbUpdateException excepcion = await Assert.ThrowsAsync<DbUpdateException>(() => otro.SaveChangesAsync());
        Assert.Contains(indice, excepcion.GetBaseException().Message);
    }

    [TheoryConSqlServer]
    [InlineData("FC-0001", 2, "IX_FacturasCompra_Codigo")]
    [InlineData("FC-0002", 1, "IX_FacturasCompra_NumeroCorrelativo")]
    public async Task Compra_CodigoOCorrelativoRepetido_LoRechazaLaBase(string codigo, int correlativo, string indice)
    {
        FacturaCompra Factura(int numero) => new(
            numero, _proyectoId, _proveedorId, TipoComprobante.EFactura, new DateOnly(2026, 12, 20), "A",
            Guid.NewGuid().ToString("N"), 1500m, Moneda.UYU, RutProveedor, null, null,
            "facturas-compra/prueba.pdf", "factura.pdf");

        using (EopDbContext contexto = CrearContexto())
        {
            contexto.Add(Factura(1)).Property(f => f.Eliminada).CurrentValue = true;
            await contexto.SaveChangesAsync();
        }

        using EopDbContext otro = CrearContexto();
        var repetida = otro.Add(Factura(correlativo));
        repetida.Property(f => f.Codigo).CurrentValue = codigo;

        DbUpdateException excepcion = await Assert.ThrowsAsync<DbUpdateException>(() => otro.SaveChangesAsync());
        Assert.Contains(indice, excepcion.GetBaseException().Message);
    }


    // S5-T28 (US-049, RF-78): ciclo completo de eliminación lógica
    // y nuevo registro del mismo comprobante.
    [TheoryConSqlServer]
    [InlineData("Venta")]
    [InlineData("Compra")]
    public async Task EliminacionLogica_ConservaElHistoricoYPdfYPermiteNuevaAlta(
        string categoria)
    {
        const string identidad = "qa-eliminacion-logica";

        using (EopDbContext contexto = CrearContexto())
        {
            Usuario usuario = await contexto.Usuarios.SingleAsync();
            usuario.EntraObjectId = identidad;
            await contexto.SaveChangesAsync();
        }

        _cotizaciones.Responder = fecha =>
            new CotizacionUsd(
                40.125m,
                new DateOnly(2026, 12, 18),
                fecha);

        // Simulamos un almacenamiento que conserva los archivos
        // y permite comprobar que no se borran durante la baja.
        var archivos = new Dictionary<string, byte[]>();

        _fabrica.Azure.Responder = pedido =>
        {
            string ruta = pedido.Direccion.AbsolutePath;

            if (pedido.Metodo == HttpMethod.Put)
            {
                archivos[ruta] = pedido.Cuerpo;
                return AzureBlobSimulado.Respuesta(
                    HttpStatusCode.Created);
            }

            if (pedido.Metodo == HttpMethod.Get &&
                archivos.TryGetValue(ruta, out byte[]? contenido))
            {
                return AzureBlobSimulado.RespuestaConArchivo(
                    contenido, "application/pdf");
            }

            if (pedido.Metodo == HttpMethod.Delete)
            {
                archivos.Remove(ruta);
                return AzureBlobSimulado.Respuesta(
                    HttpStatusCode.Accepted);
            }

            return AzureBlobSimulado.Respuesta(
                HttpStatusCode.NotFound, "BlobNotFound");
        };

        using HttpClient cliente =
            CrearCliente(CrearApp(), "Supervisor");

        cliente.DefaultRequestHeaders.Add(
            FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad,
            identidad);

        string seccion = categoria == "Venta"
            ? "FacturasDeVenta"
            : "FacturasDeCompra";

        string prefijo = categoria == "Venta" ? "FV" : "FC";

        string rutaSeccion =
            $"/Proyectos/Detalle/{_proyectoId}?seccion={seccion}";

        string rutaEliminar =
            $"/EliminacionFacturas/{categoria}/{_proyectoId}";

        Dictionary<string, string> datos =
            DatosValidos(categoria, _proveedorId);

        datos["Moneda"] = "2";

        byte[] pdfOriginal = PdfDePrueba.Crear();

        // Otro archivo PDF válido, con contenido binario diferente.
        byte[] pdfNuevo = [.. pdfOriginal, (byte)'\n'];

        // 1. Registramos el comprobante original.
        string ficha = await RegistrarAsync(
            cliente, categoria, _proyectoId, datos,
            pdfOriginal, "original.pdf");

        Assert.Contains($"{prefijo}-0001", ficha);

        PropertyValues original =
            Assert.Single(await LeerFacturasAsync());

        int idOriginal = (int)original["Id"]!;
        string codigoOriginal = (string)original["Codigo"]!;
        string referenciaOriginal = (string)original["ReferenciaPdf"]!;

        Assert.False((bool)original["Eliminada"]!);

        string rutaBlobOriginal = Assert.Single(archivos).Key;

        Assert.EndsWith(referenciaOriginal, rutaBlobOriginal);
        Assert.Equal(pdfOriginal, archivos[rutaBlobOriginal]);

        await ComprobarContadorAsync(1);

        string RutaPdf(string accion, int facturaId) =>
            $"/PdfFacturas/{accion}{categoria}/{_proyectoId}?facturaId={facturaId}";

        using (HttpResponseMessage descarga = await cliente.GetAsync(
            RutaPdf("Descargar", idOriginal)))
        {
            Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
            Assert.Equal(
                pdfOriginal,
                await descarga.Content.ReadAsByteArrayAsync());
        }

        _fabrica.Azure.Pedidos.Clear();

        // 2. Enviamos una solicitud sin confirmar la eliminación.
        string fichaSinConfirmar = await EnviarEliminacionAsync(false);

        Assert.Contains("No se eliminó la factura", fichaSinConfirmar);

        PropertyValues sinConfirmar =
            Assert.Single(await LeerFacturasAsync());

        Assert.False((bool)sinConfirmar["Eliminada"]!);
        ComprobarHistorico(original, sinConfirmar);

        Assert.Equal(pdfOriginal, archivos[rutaBlobOriginal]);
        Assert.Empty(_fabrica.Azure.Pedidos);

        await ComprobarContadorAsync(1);

        // 3. Confirmamos la eliminación lógica.
        string fichaEliminada = await EnviarEliminacionAsync(true);

        Assert.Contains("se eliminó correctamente", fichaEliminada);
        Assert.DoesNotContain(codigoOriginal, fichaEliminada);

        PropertyValues eliminada =
            Assert.Single(await LeerFacturasAsync());

        Assert.True((bool)eliminada["Eliminada"]!);

        // Todos los campos originales deben permanecer iguales.
        ComprobarHistorico(original, eliminada);

        Assert.Single(archivos);
        Assert.Equal(pdfOriginal, archivos[rutaBlobOriginal]);

        await ComprobarContadorAsync(0);

        // 4. El archivo se conserva, pero ya no se puede consultar
        // desde las acciones habituales de facturas activas.
        foreach (string accion in new[] { "Ver", "Descargar" })
        {
            using HttpResponseMessage respuesta =
                await cliente.GetAsync(RutaPdf(accion, idOriginal));

            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        }

        // Eliminar y consultar una factura eliminada no toca Azure.
        Assert.Empty(_fabrica.Azure.Pedidos);

        // 5. Registramos nuevamente el mismo comprobante.
        string fichaNueva = await RegistrarAsync(
            cliente, categoria, _proyectoId, datos,
            pdfNuevo, "nuevo.pdf");

        Assert.Contains($"{prefijo}-0002", fichaNueva);
        Assert.DoesNotContain(codigoOriginal, fichaNueva);

        PropertyValues[] facturas = await LeerFacturasAsync();

        Assert.Equal(2, facturas.Length);

        PropertyValues anterior = Assert.Single(
            facturas, f => (bool)f["Eliminada"]!);

        PropertyValues nueva = Assert.Single(
            facturas, f => !(bool)f["Eliminada"]!);

        ComprobarHistorico(original, anterior);

        int idNuevo = (int)nueva["Id"]!;
        string referenciaNueva = (string)nueva["ReferenciaPdf"]!;

        Assert.NotEqual(idOriginal, idNuevo);
        Assert.NotEqual(referenciaOriginal, referenciaNueva);
        Assert.Equal($"{prefijo}-0002", (string)nueva["Codigo"]!);

        Assert.Equal(2, archivos.Count);
        Assert.Equal(pdfOriginal, archivos[rutaBlobOriginal]);

        AzureBlobSimulado.PedidoRecibido nuevaCarga =
            Assert.Single(_fabrica.Azure.Pedidos);

        Assert.Equal(HttpMethod.Put, nuevaCarga.Metodo);
        Assert.EndsWith(
            referenciaNueva, nuevaCarga.Direccion.AbsolutePath);
        Assert.Equal(pdfNuevo, nuevaCarga.Cuerpo);

        await ComprobarContadorAsync(1);

        using HttpResponseMessage descargaNueva =
            await cliente.GetAsync(RutaPdf("Descargar", idNuevo));

        Assert.Equal(HttpStatusCode.OK, descargaNueva.StatusCode);
        Assert.Equal(
            pdfNuevo,
            await descargaNueva.Content.ReadAsByteArrayAsync());

        // Métodos auxiliares de esta prueba.

        async Task<string> EnviarEliminacionAsync(bool confirmar)
        {
            var campos = new Dictionary<string, string>
            {
                ["facturaId"] = idOriginal.ToString(),
                ["confirmar"] = confirmar.ToString()
            };

            using HttpResponseMessage respuesta = await PublicarAsync(
                cliente, rutaSeccion, rutaEliminar, campos, null);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

            return WebUtility.HtmlDecode(
                await cliente.GetStringAsync(respuesta.Headers.Location));
        }

        async Task ComprobarContadorAsync(int esperado)
        {
            string resumen = await cliente.GetStringAsync(
                $"/Proyectos/Detalle/{_proyectoId}");

            string nombre = $"facturas-{categoria.ToLowerInvariant()}";

            string contador = Regex.Match(
                resumen,
                $"data-contador=\"{nombre}\"[^>]*>\\s*" +
                "<div class=\"contador-etiqueta\">.*?</div>\\s*" +
                "<[^>]+>([^<]*)<",
                RegexOptions.Singleline).Groups[1].Value;

            Assert.Equal(esperado.ToString(), contador);
        }

        async Task<PropertyValues[]> LeerFacturasAsync()
        {
            using EopDbContext contexto = CrearContexto();

            object[] registros = categoria == "Venta"
                ? await contexto.FacturasVenta
                    .OrderBy(f => f.Id).ToArrayAsync()
                : await contexto.FacturasCompra
                    .OrderBy(f => f.Id).ToArrayAsync();

            return registros
                .Select(f => contexto.Entry(f).CurrentValues.Clone())
                .ToArray();
        }

        static void ComprobarHistorico(
            PropertyValues antes,
            PropertyValues despues)
        {
            foreach (var propiedad in antes.Properties)
            {
                if (propiedad.Name != "Eliminada")
                {
                    Assert.Equal(
                        antes[propiedad.Name],
                        despues[propiedad.Name]);
                }
            }
        }
    }

    // ---------- PDF privado ----------

    [TheoryConSqlServer]
    [InlineData("Venta", "FacturasDeVenta")]
    [InlineData("Compra", "FacturasDeCompra")]
    public async Task PdfRegistrado_NoSeExponeNiSeSumaALosDocumentos(string categoria, string seccion)
    {
        const string nombrePdf = "comprobante-reservado.pdf";
        using HttpClient cliente = CrearCliente(CrearApp(), "Administrador");
        await RegistrarAsync(cliente, categoria, _proyectoId, DatosValidos(categoria, _proveedorId), nombrePdf: nombrePdf);

        using EopDbContext contexto = CrearContexto();
        string referencia = categoria == "Venta"
            ? (await contexto.FacturasVenta.SingleAsync()).ReferenciaPdf
            : (await contexto.FacturasCompra.SingleAsync()).ReferenciaPdf;
        _fabrica.Azure.Pedidos.Clear();

        // RNF-5: conocer la referencia no sirve para pedir el archivo a la aplicación.
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync("/" + referencia)).StatusCode);

        string ficha = await cliente.GetStringAsync($"/Proyectos/Detalle/{_proyectoId}?seccion={seccion}");
        Assert.DoesNotContain(referencia, ficha);
        Assert.DoesNotContain("blob.core.windows.net", ficha);

        // RF-83: la factura no se convierte en un documento genérico del proyecto.
        Assert.Empty(await contexto.DocumentosProyecto.ToListAsync());
        Assert.DoesNotContain(
            nombrePdf, await cliente.GetStringAsync($"/Proyectos/Detalle/{_proyectoId}?seccion=Documentos"));
        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    // La sesión trae un rol válido, pero esa persona no figura en EOP.
    [TheoryConSqlServer]
    [InlineData("Venta")]
    [InlineData("Compra")]
    public async Task UsuarioQueNoFiguraEnEop_NoVeNiDescargaElPdf(string categoria)
    {
        WebApplicationFactory<Program> app = CrearApp();
        using HttpClient administrador = CrearCliente(app, "Administrador");
        await RegistrarAsync(administrador, categoria, _proyectoId, DatosValidos(categoria, _proveedorId));
        _fabrica.Azure.Pedidos.Clear();

        using HttpClient desconocido = CrearCliente(app, "Supervisor");
        desconocido.DefaultRequestHeaders.Add(
            FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad, "no-registrado");

        foreach (string accion in new[] { "Ver", "Descargar" })
        {
            HttpResponseMessage respuesta = await desconocido.GetAsync(
                $"/PdfFacturas/{accion}{categoria}/{_proyectoId}?facturaId=1");

            Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        }

        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    // ---------- Importe ----------

    // RF-077 y RF-104: el importe original se conserva. La coma y el punto son decimales en cualquier servidor:
    // antes dependía de su cultura y "1500.50" o "1500,50" podían guardarse como 150050.
    [TheoryConSqlServer]
    [InlineData("Venta", "en-US", "1500.50")]
    [InlineData("Venta", "en-US", "1500,50")]
    [InlineData("Venta", "es-UY", "1500.50")]
    [InlineData("Venta", "es-UY", "1500,50")]
    [InlineData("Compra", "en-US", "1500.50")]
    [InlineData("Compra", "en-US", "1500,50")]
    [InlineData("Compra", "es-UY", "1500.50")]
    [InlineData("Compra", "es-UY", "1500,50")]
    public async Task ImporteConDecimales_SeGuardaIgualEnCualquierServidor(
        string categoria, string culturaDelServidor, string importe)
    {
        Dictionary<string, string> datos = DatosValidos(categoria, _proveedorId);
        datos["Importe"] = importe;
        using HttpClient cliente = CrearCliente(CrearApp(culturaDelServidor), "Administrador");

        await RegistrarAsync(cliente, categoria, _proyectoId, datos);

        using EopDbContext contexto = CrearContexto();
        decimal guardado = categoria == "Venta"
            ? (await contexto.FacturasVenta.SingleAsync()).Importe
            : (await contexto.FacturasCompra.SingleAsync()).Importe;
        Assert.Equal(1500.50m, guardado);
    }

    // Envía un alta que tiene que salir bien y devuelve la ficha a la que redirige, con el mensaje de éxito.
    private async Task<string> RegistrarAsync(
        HttpClient cliente, string categoria, int proyectoId, Dictionary<string, string> datos,
        byte[]? pdf = null, string nombrePdf = "factura.pdf")
    {
        string ruta = Ruta(categoria, proyectoId);

        HttpResponseMessage respuesta = await PublicarAsync(
            cliente, ruta, ruta, datos, pdf ?? PdfDePrueba.Crear(), nombrePdf);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await cliente.GetStringAsync(respuesta.Headers.Location));
    }

    private WebApplicationFactory<Program> CrearApp(string? culturaDelServidor = null)
    {
        WebApplicationFactory<Program> app = _fabrica.WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration((_, configuracion) =>
                configuracion.AddInMemoryCollection(new Dictionary<string, string?> { ["Facturacion:RutEop"] = RutEop }))
            .ConfigureTestServices(servicios =>
            {
                // La fábrica reutilizada usa SQLite: la cambiamos por el SQL Server de la prueba.
                servicios.RemoveAll<DbContextOptions<EopDbContext>>();
                servicios.RemoveAll<IDbContextOptionsConfiguration<EopDbContext>>();
                servicios.AddDbContext<EopDbContext>(opciones => opciones.UseSqlServer(_cadenaConexion));
                servicios.AddSingleton<IServicioCotizaciones>(_cotizaciones);
                servicios.AddSingleton<TimeProvider>(new RelojFijo(new DateTimeOffset(2026, 12, 23, 15, 0, 0, TimeSpan.Zero)));

                if (culturaDelServidor != null)
                {
                    servicios.AddSingleton<IStartupFilter>(new CulturaDelServidor(culturaDelServidor));
                }
            }));
        _apps.Add(app);
        return app;
    }

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    // Hace que cada pedido se procese como en un servidor configurado con esa cultura.
    private sealed class CulturaDelServidor(string cultura) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> siguiente) => constructor =>
        {
            constructor.Use(async (HttpContext http, RequestDelegate continuar) =>
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultura);
                await continuar(http);
            });

            siguiente(constructor);
        };
    }
}
