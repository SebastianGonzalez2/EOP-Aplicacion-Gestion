using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// S4-T31 (US-025, US-026, US-028 y US-030): recorridos de la gestión inicial de proyectos en un
// navegador real y contra SQL Server, con la secuencia de códigos y los scripts de las pantallas.
public sealed class GestionProyectosNavegadorTests : IAsyncLifetime
{
    private const string NombreCliente = "Cliente Navegador S.A.";
    private const string NombreClienteInactivo = "Cliente Dado de Baja S.A.";

    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private AplicacionEnNavegador? _aplicacion;
    private int _clienteId;
    private int _tipoProyectoId;

    private AplicacionEnNavegador App => _aplicacion!;

    public async Task InitializeAsync()
    {
        if (RequisitosEnNavegador.MotivoParaOmitir != null)
        {
            return;
        }

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.MigrateAsync();

            var cliente = CrearCliente(NombreCliente, "215521750017", activo: true);
            contexto.AddRange(cliente, CrearCliente(NombreClienteInactivo, "210000000019", activo: false));
            await contexto.SaveChangesAsync();

            _clienteId = cliente.Id;
            _tipoProyectoId = (await contexto.TiposProyecto.SingleAsync(t => t.Nombre == "Obra")).Id;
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
    public async Task Supervisor_CreaUnProyecto_LoLocalizaEnElListadoYLeCambiaElEstado()
    {
        int responsableId = await CrearUsuarioAsync(RolUsuario.Operador, "Ana Responsable");
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);

        await pagina.GotoAsync("/Proyectos");
        await Expect(pagina.Locator(".sin-resultados")).ToContainTextAsync("Todavía no hay proyectos registrados");
        await ClicYEsperarPaginaAsync(pagina.GetByRole(AriaRole.Link, new() { Name = "Nuevo proyecto" }));

        await pagina.FillAsync("#Nombre", "Auditoría planta");

        // El buscador no ofrece clientes inactivos y elegir uno lo deja marcado sin enviar el formulario.
        await pagina.FillAsync("#busqueda-cliente", "S.A.");
        await pagina.PressAsync("#busqueda-cliente", "Enter");
        await Expect(pagina.Locator("[data-elegir-cliente]")).ToHaveCountAsync(1);
        await pagina.Locator("[data-elegir-cliente]").ClickAsync();
        await Expect(pagina.Locator("#ClienteId")).ToHaveValueAsync(_clienteId.ToString());

        await pagina.SelectOptionAsync("#TipoProyectoId", _tipoProyectoId.ToString());
        await pagina.SelectOptionAsync("#ResponsableId", responsableId.ToString());
        await pagina.FillAsync("#FechaInicio", "2027-01-11");
        await pagina.FillAsync("#FechaEstimadaFinalizacion", "2027-01-10");
        await ClicYEsperarPaginaAsync(pagina.Locator("[data-boton-crear]"));

        // El rechazo lo hace el servidor y conserva lo cargado.
        await Expect(pagina.Locator("[data-valmsg-for='FechaEstimadaFinalizacion']"))
            .ToContainTextAsync("no puede ser anterior a la fecha de inicio");
        await Expect(pagina.Locator("#Nombre")).ToHaveValueAsync("Auditoría planta");
        Assert.Empty(await LeerProyectosAsync());

        await pagina.FillAsync("#FechaEstimadaFinalizacion", "2027-01-11");
        await ClicYEsperarPaginaAsync(pagina.Locator("[data-boton-crear]"));
        await Expect(pagina).ToHaveURLAsync(new Regex("/Proyectos/Detalle/\\d+$"));

        Proyecto creado = Assert.Single(await LeerProyectosAsync());
        string dia = ZonaHorariaUruguay.ConvertirUtcALocal(creado.FechaCreacion).ToString("yyyyMMdd");
        Assert.Equal($"PRO-{dia}-AUDITORÍA PLANTA-0001", creado.Codigo);
        Assert.Equal(EstadoProyecto.PendienteDeInicio, creado.Estado);
        Assert.Equal(responsableId, Assert.Single(creado.Participantes).UsuarioId);

        await Expect(pagina.Locator(".encabezado")).ToContainTextAsync(creado.Codigo);
        await Expect(pagina.Locator(".encabezado .estado")).ToHaveTextAsync("Pendiente de inicio");
        await ClicYEsperarPaginaAsync(PestanaDeLaFicha(pagina, "Participantes"));
        await Expect(pagina.Locator("[data-participantes] li")).ToHaveTextAsync(["Ana Responsable"]);

        await pagina.GotoAsync("/Proyectos");
        await pagina.FillAsync("#f-nombre", "planta");
        await pagina.SelectOptionAsync("#f-cliente", _clienteId.ToString());
        await pagina.SelectOptionAsync("#f-estado", ((int)EstadoProyecto.PendienteDeInicio).ToString());
        await pagina.SelectOptionAsync("#f-tipo", _tipoProyectoId.ToString());
        await pagina.SelectOptionAsync("#f-responsable", responsableId.ToString());
        ILocator buscar = pagina.GetByRole(AriaRole.Button, new() { Name = "Buscar", Exact = true });
        await ClicYEsperarPaginaAsync(buscar);
        await Expect(pagina.Locator("tbody tr")).ToHaveCountAsync(1);

        await pagina.SelectOptionAsync("#f-estado", ((int)EstadoProyecto.Cancelado).ToString());
        await ClicYEsperarPaginaAsync(buscar);
        await Expect(pagina.Locator(".sin-resultados")).ToContainTextAsync("No hay proyectos que cumplan estos filtros");
        await ClicYEsperarPaginaAsync(
            pagina.Locator(".sin-resultados").GetByRole(AriaRole.Link, new() { Name = "Limpiar filtros" }));
        await ClicYEsperarPaginaAsync(pagina.GetByRole(AriaRole.Link, new() { Name = "Auditoría planta" }));

        // Cancelar el diálogo no cambia nada.
        ILocator dialogo = pagina.Locator("#modal-cambiar-estado");
        await pagina.GetByRole(AriaRole.Button, new() { Name = "Cambiar estado" }).ClickAsync();
        await Expect(dialogo.Locator("[data-boton-cancelar]")).ToBeFocusedAsync();
        await pagina.SelectOptionAsync("#nuevo-estado", ((int)EstadoProyecto.Cancelado).ToString());
        await dialogo.Locator("[data-boton-cancelar]").ClickAsync();
        await Expect(dialogo).ToBeHiddenAsync();
        Assert.Equal(EstadoProyecto.PendienteDeInicio, Assert.Single(await LeerProyectosAsync()).Estado);

        await pagina.GetByRole(AriaRole.Button, new() { Name = "Cambiar estado" }).ClickAsync();
        await pagina.SelectOptionAsync("#nuevo-estado", ((int)EstadoProyecto.EnEjecucion).ToString());
        await ClicYEsperarPaginaAsync(dialogo.Locator("[data-boton-confirmar]"));

        await Expect(pagina.Locator(".encabezado .estado")).ToHaveTextAsync("En ejecución");
        Assert.Equal(EstadoProyecto.EnEjecucion, Assert.Single(await LeerProyectosAsync()).Estado);
    }

    // La ventana es alta a propósito: así la página no tiene desplazamiento vertical y, si algo se
    // mueve mientras se aprieta el botón, el clic cae afuera. Con una ventana más baja, que esto pase
    // o no depende de las fuentes de cada sistema operativo.
    [FactEnNavegador]
    public async Task Alta_AlCorregirUnDatoRechazado_UnSoloClicCreaElProyecto()
    {
        int responsableId = await CrearUsuarioAsync(RolUsuario.Operador, "Ana Responsable");
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor, alto: 1600);

        await pagina.GotoAsync("/Proyectos/Crear");
        await pagina.FillAsync("#Nombre", "Auditoría planta");
        await pagina.SelectOptionAsync("#ClienteId", _clienteId.ToString());
        await pagina.SelectOptionAsync("#TipoProyectoId", _tipoProyectoId.ToString());
        await pagina.SelectOptionAsync("#ResponsableId", responsableId.ToString());
        await pagina.FillAsync("#FechaInicio", "2027-01-11");
        await pagina.FillAsync("#FechaEstimadaFinalizacion", "2027-01-10");
        await ClicYEsperarPaginaAsync(pagina.Locator("[data-boton-crear]"));
        await Expect(pagina.Locator("[data-valmsg-for='FechaEstimadaFinalizacion']"))
            .ToContainTextAsync("no puede ser anterior a la fecha de inicio");

        // El foco queda en el campo corregido y se aprieta el botón directamente, como haría una persona.
        await pagina.FillAsync("#FechaEstimadaFinalizacion", "2027-01-11");
        await ClicYEsperarPaginaAsync(pagina.Locator("[data-boton-crear]"));

        await Expect(pagina).ToHaveURLAsync(new Regex("/Proyectos/Detalle/\\d+$"));
        Assert.Single(await LeerProyectosAsync());
    }

    [TheoryEnNavegador]
    [InlineData(375, 812)]
    [InlineData(768, 1024)]
    public async Task OperadorResponsable_EnPantallasChicas_ConsultaYCambiaElEstadoSinDesplazarLaPagina(int ancho, int alto)
    {
        var (operadorId, pagina) = await EntrarComoAsync(RolUsuario.Operador, ancho, alto);
        // El nombre más largo admitido, sin espacios, es el peor caso para el diseño.
        string nombre = new('M', 200);
        int proyectoId = await GuardarProyectoAsync(nombre, operadorId);

        await pagina.GotoAsync("/Proyectos");
        await Expect(pagina.GetByRole(AriaRole.Link, new() { Name = "Nuevo proyecto" })).ToHaveCountAsync(0);
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "listado");

        await ClicYEsperarPaginaAsync(pagina.GetByRole(AriaRole.Link, new() { Name = nombre }));
        await Expect(pagina).ToHaveURLAsync(new Regex($"/Proyectos/Detalle/{proyectoId}$"));
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "ficha");

        await pagina.GetByRole(AriaRole.Button, new() { Name = "Cambiar estado" }).ClickAsync();
        await pagina.SelectOptionAsync("#nuevo-estado", ((int)EstadoProyecto.EnPausa).ToString());
        await ClicYEsperarPaginaAsync(pagina.Locator("[data-boton-confirmar]"));

        await Expect(pagina.Locator(".encabezado .estado")).ToHaveTextAsync("En pausa");
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "ficha con el aviso de cambio");
    }

    [TheoryEnNavegador]
    [InlineData(375, 812)]
    [InlineData(768, 1024)]
    public async Task Alta_EnPantallasChicas_ConElNombreMasLargo_NoDesplazaLaPagina(int ancho, int alto)
    {
        int responsableId = await CrearUsuarioAsync(RolUsuario.Operador, "Ana Responsable");
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Administrador, ancho, alto);

        await pagina.GotoAsync("/Proyectos/Crear");
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "formulario");

        await pagina.FillAsync("#Nombre", new string('M', 200));
        await pagina.SelectOptionAsync("#ClienteId", _clienteId.ToString());
        await pagina.SelectOptionAsync("#TipoProyectoId", _tipoProyectoId.ToString());
        await pagina.SelectOptionAsync("#ResponsableId", responsableId.ToString());
        await pagina.FillAsync("#FechaInicio", "2027-01-11");
        await pagina.FillAsync("#FechaEstimadaFinalizacion", "2027-02-11");
        await ClicYEsperarPaginaAsync(pagina.Locator("[data-boton-crear]"));

        // El aviso de éxito muestra el código completo, que incluye el nombre.
        await Expect(pagina.Locator(".mensaje-exito")).ToContainTextAsync("El proyecto se creó correctamente.");
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "ficha recién creada");
    }

    // S4-T25 (US-027): el formulario que nace de un presupuesto valida en el servidor y no guarda nada.
    [TheoryEnNavegador]
    [InlineData(375, 812)]
    [InlineData(1366, 900)]
    public async Task CreacionDerivada_CancelarNoGuardaNadaYConfirmarCreaElProyectoYAprueba(int ancho, int alto)
    {
        int responsableId = await CrearUsuarioAsync(RolUsuario.Operador, "Ana Responsable");
        int presupuestoId = await GuardarPresupuestoPendienteAsync(new string('M', 200), responsableId);
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor, ancho, alto);

        await pagina.GotoAsync($"/Proyectos/CrearDesdePresupuesto/{presupuestoId}");
        await Expect(pagina.Locator(".datos-generales")).ToContainTextAsync(NombreCliente);
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "creacion-derivada");

        await pagina.SelectOptionAsync("#ResponsableId", responsableId.ToString());
        await pagina.FillAsync("#FechaInicio", "2027-01-11");
        await pagina.FillAsync("#FechaEstimadaFinalizacion", "2027-01-10");
        await ClicYEsperarPaginaAsync(pagina.Locator("[data-boton-crear]"));
        await Expect(pagina.Locator("[data-valmsg-for='FechaEstimadaFinalizacion']"))
            .ToContainTextAsync("no puede ser anterior a la fecha de inicio");

        await ClicYEsperarPaginaAsync(pagina.GetByRole(AriaRole.Link, new() { Name = "Cancelar" }));
        await Expect(pagina).ToHaveURLAsync(new Regex("/Presupuestos$"));
        Assert.Empty(await LeerProyectosAsync());
        using EopDbContext contexto = CrearContexto();
        Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync();
        Assert.Equal(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, presupuesto.Estado);
        Assert.Null(presupuesto.ProyectoId);

        await pagina.GotoAsync($"/Proyectos/CrearDesdePresupuesto/{presupuestoId}");
        await pagina.SelectOptionAsync("#ResponsableId", responsableId.ToString());
        await pagina.FillAsync("#FechaInicio", "2027-01-11");
        await pagina.FillAsync("#FechaEstimadaFinalizacion", "2027-01-11");
        await ClicYEsperarPaginaAsync(pagina.Locator("[data-boton-crear]"));

        await Expect(pagina).ToHaveURLAsync(new Regex("/Proyectos/Detalle/\\d+$"));
        Proyecto creado = Assert.Single(await LeerProyectosAsync());
        await Expect(pagina.Locator(".encabezado")).ToContainTextAsync(creado.Codigo);
        await Expect(pagina.Locator(".encabezado .estado")).ToHaveTextAsync("Pendiente de inicio");
        await ClicYEsperarPaginaAsync(PestanaDeLaFicha(pagina, "Participantes"));
        await Expect(pagina.Locator("[data-participantes] li")).ToHaveTextAsync(["Ana Responsable"]);
        await Expect(pagina.Locator(".datos-generales")).ToContainTextAsync("Correo electrónico");
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "creacion-derivada-ficha");
        await contexto.Entry(presupuesto).ReloadAsync();
        Assert.Equal((EstadoPresupuesto.Aprobado, (int?)creado.Id), (presupuesto.Estado, presupuesto.ProyectoId));

        // S5-T03: en un celular la pestaña elegida queda a la vista aunque sea la última.
        await pagina.SetViewportSizeAsync(375, 812);
        await pagina.GotoAsync($"/Proyectos/Detalle/{creado.Id}?seccion=ResumenEconomico");
        // Se mira contra la barra y no contra la pantalla: en el celular las pestañas quedan más abajo.
        await pagina.WaitForFunctionAsync(@"() => {
            const pestana = document.querySelector('.pestana.activa').getBoundingClientRect();
            const barra = document.querySelector('.pestanas').getBoundingClientRect();
            return pestana.left >= barra.left - 1 && pestana.right <= barra.right + 1;
        }");
        await pagina.Locator("[data-seccion]").ScrollIntoViewIfNeededAsync();
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "ficha-resumen-economico");

        // Desde un contador del resumen se llega a su sección, y desde Presupuesto al presupuesto.
        await ClicYEsperarPaginaAsync(PestanaDeLaFicha(pagina, "Resumen"));
        await pagina.Locator("[data-seccion]").ScrollIntoViewIfNeededAsync();
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "ficha-resumen");
        await ClicYEsperarPaginaAsync(pagina.Locator("[data-contador='documentos']"));
        await Expect(pagina.Locator(".pestana.activa")).ToHaveTextAsync("Documentos");
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "ficha-documentos");

        // S5-T04: sin elegir nada el navegador frena el envío; con archivo y tipo llega al servidor.
        ILocator botonCargar = pagina.Locator("[data-boton-cargar]");
        await botonCargar.ClickAsync();
        await Expect(pagina.Locator("#formulario-cargar-documento")).ToContainTextAsync("Seleccioná un tipo de documento.");
        await Expect(botonCargar).ToBeEnabledAsync();
        await pagina.GetByLabel("Tipo de documento").SelectOptionAsync(new SelectOptionValue { Label = "Plano" });
        // S5-T05: el navegador avisa apenas se elige un archivo que no sirve y no deja enviarlo.
        ILocator campoArchivo = pagina.GetByLabel("Archivo");
        ILocator errorDelArchivo = pagina.Locator("[data-valmsg-for='Archivo']");
        await campoArchivo.SetInputFilesAsync(
            new FilePayload { Name = "programa.exe", MimeType = "application/octet-stream", Buffer = [1, 2, 3] });
        await Expect(errorDelArchivo).ToContainTextAsync("El formato del archivo no está admitido.");
        string archivoEnorme = Path.Combine(Path.GetTempPath(), $"eop-{Guid.NewGuid():N}.pdf");
        using (FileStream escritura = File.Create(archivoEnorme))
        {
            escritura.SetLength(100 * 1024 * 1024 + 1);
        }

        try
        {
            await campoArchivo.SetInputFilesAsync(archivoEnorme);
            await Expect(errorDelArchivo).ToHaveTextAsync("El archivo supera el tamaño máximo de 100 MB.");
            await botonCargar.ClickAsync();
            await Expect(botonCargar).ToBeEnabledAsync();
        }
        finally
        {
            await campoArchivo.SetInputFilesAsync(Array.Empty<string>());
            File.Delete(archivoEnorme);
        }

        await campoArchivo.SetInputFilesAsync(
            new FilePayload { Name = "plano.pdf", MimeType = "application/pdf", Buffer = [1, 2, 3] });
        await Expect(errorDelArchivo).ToBeEmptyAsync();
        await ClicYEsperarPaginaAsync(botonCargar);
        await Expect(pagina.Locator(".avisos-flotantes")).ToContainTextAsync("El documento se cargó correctamente.");
        // S5-T06: quedó en el almacenamiento y asociado a este proyecto.
        DocumentoProyecto documento = await contexto.DocumentosProyecto.AsNoTracking().SingleAsync();
        Assert.Equal((creado.Id, "plano.pdf", 3L), (documento.ProyectoId, documento.NombreArchivo, documento.TamanioEnBytes));
        Assert.EndsWith("/documentos-eop/" + documento.ReferenciaArchivo, Assert.Single(App.Azure.Pedidos).Direccion.AbsolutePath);
        await ClicYEsperarPaginaAsync(PestanaDeLaFicha(pagina, "Presupuesto"));
        await ComprobarSinDesplazamientoHorizontalAsync(pagina, "ficha-presupuesto");
        await ClicYEsperarPaginaAsync(pagina.GetByRole(AriaRole.Link, new() { Name = "Abrir presupuesto" }));
        await Expect(pagina).ToHaveURLAsync(new Regex($"/ConceptosPresupuesto/Index/{presupuestoId}$"));
    }

    // S5-T29 (RF-54, RF-55 y RNF-14): con los textos más largos que admite la base y sin espacios donde
    // cortar, ninguna sección de la ficha desborda la pantalla.
    [TheoryEnNavegador]
    [InlineData(375, 812)]
    [InlineData(768, 1024)]
    [InlineData(1366, 900)]
    public async Task Ficha_ConTextosLargos_NingunaSeccionSeDesplazaHorizontalmente(int ancho, int alto)
    {
        int responsableId = await CrearUsuarioAsync(RolUsuario.Operador, new string('R', 150));
        int proyectoId = await GuardarProyectoAsync(new string('M', 200), responsableId);
        await CargarFichaConTextosLargosAsync(proyectoId, responsableId);
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor, ancho, alto);
        await pagina.GotoAsync($"/Proyectos/Detalle/{proyectoId}");

        // Se entra a cada sección por su pestaña, en el orden en que se ven.
        string[] pestanas =
        [
            "Resumen", "Presupuesto", "Documentos", "Facturas de venta", "Facturas de compra",
            "Cronograma", "Participantes", "Resumen económico"
        ];
        foreach (string pestana in pestanas)
        {
            await ClicYEsperarPaginaAsync(PestanaDeLaFicha(pagina, pestana));
            await Expect(pagina.Locator(".pestana.activa")).ToHaveTextAsync(pestana);
            await ComprobarSinDesplazamientoHorizontalAsync(pagina, "ficha-textos-largos-" + pestana);
        }

        // Y los contadores, calculados en SQL Server, coinciden con lo cargado.
        await ClicYEsperarPaginaAsync(PestanaDeLaFicha(pagina, "Resumen"));
        await Expect(pagina.Locator(".contador-valor")).ToHaveTextAsync(["1", "1", "1", "1"]);
    }

    // ---------- Ayudas ----------

    // Un documento, una factura de cada categoría y el nombre del cliente, todos al largo máximo.
    private async Task CargarFichaConTextosLargosAsync(int proyectoId, int usuarioId)
    {
        using EopDbContext contexto = CrearContexto();
        await contexto.Clientes.Where(c => c.Id == _clienteId)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.Nombre, new string('C', 200)));

        var proveedor = DatosDePruebaProveedores.CrearProveedor(new string('P', 200));
        contexto.Proveedores.Add(proveedor);
        contexto.DocumentosProyecto.Add(new DocumentoProyecto
        {
            ProyectoId = proyectoId,
            TipoDocumentoId = 1,
            NombreArchivo = new string('D', 251) + ".pdf",
            ReferenciaArchivo = $"documentos-proyecto/{Guid.NewGuid():N}.pdf",
            TamanioEnBytes = 100,
            FechaSubida = new DateTime(2026, 12, 8, 15, 0, 0),
            SubidoPorId = usuarioId
        });
        await contexto.SaveChangesAsync();

        var fecha = new DateOnly(2026, 12, 1);
        contexto.FacturasVenta.Add(new FacturaVenta(1, proyectoId, _clienteId, TipoComprobante.NotaCreditoEFactura,
            fecha, new string('S', 200), new string('9', 200), 123456789012.12m, Moneda.UYU,
            "214873040018", "215521750017", null, null, $"facturas-venta/{Guid.NewGuid():N}.pdf", "venta.pdf"));
        contexto.FacturasCompra.Add(new FacturaCompra(1, proyectoId, proveedor.Id, TipoComprobante.NotaCreditoEFactura,
            fecha, new string('S', 200), new string('9', 200), 123456789012.12m, Moneda.UYU,
            "215521750017", null, null, $"facturas-compra/{Guid.NewGuid():N}.pdf", "compra.pdf"));
        await contexto.SaveChangesAsync();
    }

    private static ILocator PestanaDeLaFicha(IPage pagina, string nombre) =>
        pagina.GetByRole(AriaRole.Navigation, new() { Name = "Secciones del proyecto" })
            .GetByRole(AriaRole.Link, new() { Name = nombre, Exact = true });

    private async Task<int> GuardarPresupuestoPendienteAsync(string nombre, int responsableId)
    {
        var presupuesto = new Presupuesto
        {
            Codigo = $"PRES-20261201-{nombre}-0001",
            NumeroCorrelativo = 1,
            NombreProyecto = nombre,
            ClienteId = _clienteId,
            TipoProyectoId = _tipoProyectoId,
            ResponsableId = responsableId,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente,
            FechaCreacion = new DateTime(2026, 12, 1, 15, 0, 0)
        };

        using EopDbContext contexto = CrearContexto();
        contexto.Presupuestos.Add(presupuesto);

        // Un presupuesto pendiente de respuesta ya tiene su envío registrado.
        contexto.Entry(presupuesto).Property(p => p.MedioEnvio).CurrentValue = MedioEnvioPresupuesto.CorreoElectronico;
        contexto.Entry(presupuesto).Property(p => p.FechaEnvio).CurrentValue = new DateOnly(2026, 12, 2);
        contexto.Entry(presupuesto).Property(p => p.FechaVencimiento).CurrentValue = new DateOnly(2027, 1, 1);
        await contexto.SaveChangesAsync();

        return presupuesto.Id;
    }

    // Espera a que la página siguiente termine de cargar. El contenido aparece antes que los estilos
    // y los scripts, y actuar en ese intervalo hace que un clic se pierda o que una medida no sirva.
    private static async Task ClicYEsperarPaginaAsync(ILocator elemento)
    {
        var carga = new TaskCompletionSource();
        void AlCargar(object? origen, IPage pagina) => carga.TrySetResult();

        elemento.Page.Load += AlCargar;
        await elemento.ClickAsync();
        await carga.Task.WaitAsync(TimeSpan.FromSeconds(30));
        elemento.Page.Load -= AlCargar;
    }

    private static async Task ComprobarSinDesplazamientoHorizontalAsync(IPage pagina, string pantalla)
    {
        int sobrante = await pagina.EvaluateAsync<int>(
            "() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

        await AplicacionEnNavegador.CapturarAsync(pagina, $"proyectos-{pagina.ViewportSize!.Width}-{pantalla}");
        Assert.True(sobrante <= 0, $"La pantalla «{pantalla}» se desplaza horizontalmente {sobrante} px.");
    }

    private static Cliente CrearCliente(string nombre, string rut, bool activo) => new()
    {
        Nombre = nombre,
        Rut = rut,
        CorreoContacto = "cliente@ejemplo.com",
        NumeroWhatsApp = "+59899123456",
        Activo = activo
    };

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    private async Task<(int Id, IPage Pagina)> EntrarComoAsync(RolUsuario rol, int ancho = 1366, int alto = 900)
    {
        var (id, objectId) = await App.CrearUsuarioAsync(rol);
        IBrowserContext navegador = await App.AbrirNavegadorAsync(objectId, ancho, alto);

        return (id, await App.IniciarSesionAsync(navegador));
    }

    private async Task<int> CrearUsuarioAsync(RolUsuario rol, string nombre)
    {
        var (id, _) = await App.CrearUsuarioAsync(rol);

        using EopDbContext contexto = CrearContexto();
        await contexto.Usuarios.Where(u => u.Id == id)
            .ExecuteUpdateAsync(c => c.SetProperty(u => u.NombreCompleto, nombre));

        return id;
    }

    private async Task<int> GuardarProyectoAsync(string nombre, int responsableId)
    {
        var proyecto = new Proyecto
        {
            Codigo = $"PRO-20261207-{nombre}-0001",
            NumeroCorrelativo = 1,
            Nombre = nombre,
            ClienteId = _clienteId,
            TipoProyectoId = _tipoProyectoId,
            ResponsableId = responsableId,
            FechaInicio = new DateOnly(2027, 1, 11),
            FechaEstimadaFinalizacion = new DateOnly(2027, 2, 11),
            FechaCreacion = new DateTime(2026, 12, 7, 15, 0, 0)
        };
        proyecto.IncorporarParticipante(responsableId);

        using EopDbContext contexto = CrearContexto();
        contexto.Proyectos.Add(proyecto);
        await contexto.SaveChangesAsync();

        return proyecto.Id;
    }

    private async Task<List<Proyecto>> LeerProyectosAsync()
    {
        using EopDbContext contexto = CrearContexto();

        return await contexto.Proyectos.AsNoTracking().Include(p => p.Participantes).ToListAsync();
    }
}
