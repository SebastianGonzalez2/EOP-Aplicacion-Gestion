using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// S5-T14 (US-068): buscador de proveedores y carga del PDF del formulario de compra en un navegador real.
// S5-T18 (US-049): cancelar y confirmar la eliminación de una factura desde la ficha.
public sealed class FacturaCompraNavegadorTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private AplicacionEnNavegador? _aplicacion;
    private int _proyectoId;

    private AplicacionEnNavegador App => _aplicacion!;

    public async Task InitializeAsync()
    {
        if (RequisitosEnNavegador.MotivoParaOmitir != null)
        {
            return;
        }

        _aplicacion = await AplicacionEnNavegador.IniciarAsync(_cadenaConexion);
    }

    public async Task DisposeAsync()
    {
        if (_aplicacion == null)
        {
            return;
        }

        string[] errores = [.. _aplicacion.ErroresDeScript];
        await _aplicacion.DisposeAsync();

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.EnsureDeletedAsync();

        Assert.Empty(errores);
    }

    [FactEnNavegador]
    public async Task Supervisor_BuscaElProveedorYArrastraElPdf()
    {
        await PrepararDatosAsync();

        foreach (int ancho in new[] { 1366, 375 })
        {
            var (_, objectId) = await App.CrearUsuarioAsync(RolUsuario.Supervisor);
            IPage pagina = await App.IniciarSesionAsync(await App.AbrirNavegadorAsync(objectId, ancho, 900));
            await pagina.GotoAsync($"/FacturasCompra/Registrar/{_proyectoId}");

            ILocator opciones = pagina.Locator("#ProveedorId option");
            ILocator buscador = pagina.GetByRole(AriaRole.Searchbox, new() { Name = "Buscar proveedor por nombre" });
            await Expect(opciones).ToHaveCountAsync(3);

            // Filtra sin distinguir tildes ni mayúsculas.
            await buscador.FillAsync("electrica");
            await Expect(opciones).ToHaveTextAsync(["Seleccioná un proveedor", "Eléctrica del Sur"]);
            await pagina.SelectOptionAsync("#ProveedorId", new SelectOptionValue { Label = "Eléctrica del Sur" });

            // La selección no se pierde al seguir buscando, y Enter no envía el formulario.
            await buscador.FillAsync("no existe");
            await buscador.PressAsync("Enter");
            await Expect(opciones).ToHaveTextAsync(["Seleccioná un proveedor", "Eléctrica del Sur"]);
            await Expect(pagina.GetByText("No hay proveedores que coincidan con la búsqueda.")).ToBeVisibleAsync();
            await Expect(pagina.Locator(".field-validation-error")).ToHaveCountAsync(0);

            await buscador.FillAsync("");
            await Expect(opciones).ToHaveCountAsync(3);

            // Arrastrar y soltar el PDF sobre la zona de carga.
            IJSHandle datos = await pagina.EvaluateHandleAsync(
                "() => { const d = new DataTransfer(); d.items.add(new File(['%PDF-1.7'], 'compra.pdf', { type: 'application/pdf' })); return d; }");
            await pagina.DispatchEventAsync("#zona-pdf-factura", "drop", new { dataTransfer = datos });
            Assert.Equal("compra.pdf", await pagina.EvalOnSelectorAsync<string>("#PdfOriginal", "c => c.files[0].name"));

            Assert.True(await pagina.EvaluateAsync<bool>(
                "() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
    }

    [FactEnNavegador]
    public async Task Supervisor_CancelaYDespuesConfirmaLaEliminacion()
    {
        await PrepararDatosAsync();
        using (EopDbContext contexto = CrearContexto())
        {
            int proveedorId = (await contexto.Proveedores.FirstAsync()).Id;
            contexto.FacturasCompra.Add(new FacturaCompra(1, _proyectoId, proveedorId, TipoComprobante.EFactura,
                new DateOnly(2026, 12, 20), "A", "1234", 1500m, Moneda.UYU, "214873040018",
                null, null, "facturas/prueba.pdf", "factura.pdf"));
            await contexto.SaveChangesAsync();
        }

        var (_, objectId) = await App.CrearUsuarioAsync(RolUsuario.Supervisor);
        IPage pagina = await App.IniciarSesionAsync(await App.AbrirNavegadorAsync(objectId, 375, 800));
        await pagina.GotoAsync($"/Proyectos/Detalle/{_proyectoId}?seccion=FacturasDeCompra");

        ILocator eliminar = pagina.GetByRole(AriaRole.Button, new() { Name = "Eliminar la factura de compra FC-0001" });
        ILocator dialogo = pagina.GetByRole(AriaRole.Dialog);
        ILocator cancelar = dialogo.Locator("[data-boton-cancelar]");

        await eliminar.ClickAsync();
        await Expect(dialogo).ToContainTextAsync("¿Eliminar la factura de compra FC-0001?");
        await Expect(cancelar).ToBeFocusedAsync();
        await AplicacionEnNavegador.CapturarAsync(pagina, "s5-t18-confirmacion");
        await cancelar.ClickAsync();
        await Expect(dialogo).ToBeHiddenAsync();

        using (EopDbContext contexto = CrearContexto())
        {
            Assert.False((await contexto.FacturasCompra.SingleAsync()).Eliminada);
        }

        await eliminar.ClickAsync();
        await Expect(cancelar).ToBeFocusedAsync();
        await dialogo.GetByRole(AriaRole.Button, new() { Name = "Eliminar factura" }).ClickAsync();

        await Expect(pagina.GetByText("La factura de compra se eliminó correctamente.")).ToBeVisibleAsync();
        await Expect(pagina.GetByText("Todavía no hay facturas de compra registradas")).ToBeVisibleAsync();
        await AplicacionEnNavegador.CapturarAsync(pagina, "s5-t18-eliminada");

        using (EopDbContext contexto = CrearContexto())
        {
            Assert.True((await contexto.FacturasCompra.SingleAsync()).Eliminada);
        }
    }

    // S5-T28 (US-049, RF-78, RNF-1):
    // La confirmación debe identificar y eliminar únicamente
    // el comprobante seleccionado.
    [TheoryEnNavegador]
    [InlineData("Compra", RolUsuario.Supervisor, 375)]
    [InlineData("Venta", RolUsuario.Administrador, 1366)]
    public async Task Confirmacion_EliminaUnicamenteLaFacturaSeleccionada(
        string categoria,
        RolUsuario rol,
        int ancho)
    {
        await PrepararDatosAsync();

        bool esVenta = categoria == "Venta";
        string prefijo = esVenta ? "FV" : "FC";
        string nombreCategoria = esVenta ? "venta" : "compra";

        string seccion = esVenta
            ? "FacturasDeVenta"
            : "FacturasDeCompra";

        using (EopDbContext contexto = CrearContexto())
        {
            int clienteId = (await contexto.Proyectos.SingleAsync()).ClienteId;
            int proveedorId = (await contexto.Proveedores.FirstAsync()).Id;

            for (int numero = 1; numero <= 2; numero++)
            {
                if (esVenta)
                {
                    contexto.FacturasVenta.Add(
                        new FacturaVenta(
                            numero,
                            _proyectoId,
                            clienteId,
                            TipoComprobante.EFactura,
                            new DateOnly(2026, 12, 20),
                            "A",
                            numero.ToString(),
                            1500m,
                            Moneda.UYU,
                            "214873040018",
                            "215521750017",
                            null,
                            null,
                            $"facturas-venta/prueba-{numero}.pdf",
                            $"factura-{numero}.pdf"));
                }
                else
                {
                    contexto.FacturasCompra.Add(
                        new FacturaCompra(
                            numero,
                            _proyectoId,
                            proveedorId,
                            TipoComprobante.EFactura,
                            new DateOnly(2026, 12, 20),
                            "A",
                            numero.ToString(),
                            1500m,
                            Moneda.UYU,
                            "215521750017",
                            40.125m,
                            new DateOnly(2026, 12, 18),
                            $"facturas-compra/prueba-{numero}.pdf",
                            $"factura-{numero}.pdf"));
                }
            }

            await contexto.SaveChangesAsync();
        }

        var (_, objectId) = await App.CrearUsuarioAsync(rol);

        IPage pagina = await App.IniciarSesionAsync(
            await App.AbrirNavegadorAsync(objectId, ancho, 900));

        await pagina.GotoAsync(
            $"/Proyectos/Detalle/{_proyectoId}?seccion={seccion}");

        int enviosDeEliminacion = 0;

        pagina.Request += (_, pedido) =>
        {
            if (pedido.Method == "POST" &&
                new Uri(pedido.Url).AbsolutePath.StartsWith(
                    "/EliminacionFacturas/"))
            {
                Interlocked.Increment(ref enviosDeEliminacion);
            }
        };

        ILocator filas =
            pagina.Locator("[data-listado-facturas] tbody tr");

        await Expect(filas).ToHaveCountAsync(2);

        ILocator eliminar = pagina.GetByRole(
            AriaRole.Button,
            new()
            {
                Name = $"Eliminar la factura de {nombreCategoria} {prefijo}-0002",
                Exact = true
            });

        ILocator dialogo = pagina.GetByRole(AriaRole.Dialog);
        ILocator cancelar = dialogo.Locator("[data-boton-cancelar]");

        // 1. Abrir la confirmación de la segunda factura.
        await eliminar.ClickAsync();

        await Expect(dialogo).ToContainTextAsync(
            $"¿Eliminar la factura de {nombreCategoria} {prefijo}-0002?");

        await Expect(dialogo).ToContainTextAsync("Serie A, número 2");

        await Expect(cancelar).ToBeFocusedAsync();

        await AplicacionEnNavegador.CapturarAsync(
            pagina, $"s5-t28-{nombreCategoria}-confirmacion");

        // 2. Cancelar no debe enviar ninguna solicitud al servidor.
        await cancelar.ClickAsync();

        await Expect(dialogo).ToBeHiddenAsync();
        await Expect(filas).ToHaveCountAsync(2);

        Assert.Equal(0, enviosDeEliminacion);

        using (EopDbContext contexto = CrearContexto())
        {
            bool[] estados = esVenta
                ? await contexto.FacturasVenta
                    .OrderBy(f => f.NumeroCorrelativo)
                    .Select(f => f.Eliminada)
                    .ToArrayAsync()
                : await contexto.FacturasCompra
                    .OrderBy(f => f.NumeroCorrelativo)
                    .Select(f => f.Eliminada)
                    .ToArrayAsync();

            Assert.Equal(new[] { false, false }, estados);
        }

        // 3. Volver a abrir y confirmar la eliminación.
        await eliminar.ClickAsync();

        await Expect(cancelar).ToBeFocusedAsync();

        await dialogo.GetByRole(
            AriaRole.Button,
            new() { Name = "Eliminar factura", Exact = true })
            .ClickAsync();

        await Expect(pagina.GetByText(
            $"La factura de {nombreCategoria} se eliminó correctamente."))
            .ToBeVisibleAsync();

        await Expect(filas).ToHaveCountAsync(1);

        await Expect(filas.First).ToContainTextAsync($"{prefijo}-0001");

        await Expect(filas.First).Not.ToContainTextAsync($"{prefijo}-0002");

        Assert.Equal(1, enviosDeEliminacion);

        // 4. Comprobar que solo se modificó la factura seleccionada.
        using (EopDbContext contexto = CrearContexto())
        {
            bool[] estados = esVenta
                ? await contexto.FacturasVenta
                    .OrderBy(f => f.NumeroCorrelativo)
                    .Select(f => f.Eliminada)
                    .ToArrayAsync()
                : await contexto.FacturasCompra
                    .OrderBy(f => f.NumeroCorrelativo)
                    .Select(f => f.Eliminada)
                    .ToArrayAsync();

            Assert.Equal(new[] { false, true }, estados);
        }

        Assert.Empty(App.Azure.Pedidos);

        await AplicacionEnNavegador.CapturarAsync(
            pagina, $"s5-t28-{nombreCategoria}-eliminada");
    }


    private async Task PrepararDatosAsync()
    {
        using EopDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync();

        var cliente = new Cliente
        {
            Nombre = "Cliente Navegador S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var responsable = new Usuario
        {
            NombreCompleto = "Ana Responsable",
            CorreoCorporativo = "ana@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        contexto.AddRange(cliente, responsable);
        contexto.AddRange(
            DatosDePruebaProveedores.CrearProveedor("Eléctrica del Sur", "215521750017"),
            DatosDePruebaProveedores.CrearProveedor("Fivisa", "214873040018"));
        await contexto.SaveChangesAsync();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261222-OBRA-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra de prueba",
            ClienteId = cliente.Id,
            TipoProyectoId = (await contexto.TiposProyecto.FirstAsync()).Id,
            ResponsableId = responsable.Id,
            FechaInicio = new DateOnly(2026, 12, 20),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 19, 15, 0, 0)
        };
        proyecto.IncorporarParticipante(responsable.Id);
        contexto.Proyectos.Add(proyecto);
        await contexto.SaveChangesAsync();
        _proyectoId = proyecto.Id;
    }

    private EopDbContext CrearContexto() => new(
        new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);
}
