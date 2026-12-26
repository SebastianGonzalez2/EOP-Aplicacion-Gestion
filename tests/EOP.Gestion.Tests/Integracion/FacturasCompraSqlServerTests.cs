using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proveedores;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Facturacion;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S5-T15 y S5-T16 (US-068): tabla, clave fiscal, correlativo y guardado de las facturas de compra, contra SQL Server real.
public class FacturasCompraSqlServerTests : IAsyncLifetime
{
    private const string RutProveedor = "215521750017";

    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private int _proveedorId;
    private int _proyectoId;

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
            Rut = "214873040018",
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
        Proveedor proveedor = DatosDePruebaProveedores.CrearProveedor(rut: RutProveedor);
        contexto.AddRange(cliente, responsable, proveedor);
        await contexto.SaveChangesAsync();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261220-OBRA-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra de prueba",
            ClienteId = cliente.Id,
            ResponsableId = responsable.Id,
            TipoProyectoId = (await contexto.TiposProyecto.FirstAsync()).Id,
            FechaInicio = new DateOnly(2026, 12, 20),
            FechaEstimadaFinalizacion = new DateOnly(2027, 2, 20),
            FechaCreacion = new DateTime(2026, 12, 20, 15, 0, 0)
        };
        contexto.Proyectos.Add(proyecto);
        await contexto.SaveChangesAsync();

        _proveedorId = proveedor.Id;
        _proyectoId = proyecto.Id;
    }

    public async Task DisposeAsync()
    {
        if (ServidorSqlDePrueba.EstaDisponible)
        {
            using EopDbContext contexto = CrearContexto();
            await contexto.Database.EnsureDeletedAsync();
        }
    }

    [FactConSqlServer]
    public async Task ComprobanteActivoRepetido_LoRechazaElIndiceAunqueCambieElFormato()
    {
        await GuardarAsync(CrearFactura(1, numeroReal: "12.34"));

        var excepcion = await Assert.ThrowsAsync<DbUpdateException>(
            () => GuardarAsync(CrearFactura(2, numeroReal: "1-234")));

        Assert.True(IndicesUnicos.RepitioElIndice(excepcion, IndicesUnicos.FacturasCompraComprobanteActivo));
    }

    [FactConSqlServer]
    public async Task ComprobanteEliminado_NoCuentaComoDuplicadoYPermiteUnNuevoRegistro()
    {
        await GuardarAsync(CrearFactura(1), eliminada: true);

        Assert.False(await ExisteAsync());

        await GuardarAsync(CrearFactura(2));

        Assert.True(await ExisteAsync());
    }

    [FactConSqlServer]
    public async Task ConsultaDeDuplicados_ComparaLaClaveFiscalCompleta()
    {
        await GuardarAsync(CrearFactura(1));

        Assert.True(await ExisteAsync());
        Assert.False(await ExisteAsync(rut: "214873040018"));
        Assert.False(await ExisteAsync(tipo: TipoComprobante.ETicket));
        Assert.False(await ExisteAsync(serie: "B"));
        Assert.False(await ExisteAsync(numeroReal: "01234"));
    }

    [FactConSqlServer]
    public async Task ConsultaDeDuplicados_UsaElRutHistoricoAunqueCambieElDelProveedor()
    {
        await GuardarAsync(CrearFactura(1));

        using (EopDbContext contexto = CrearContexto())
        {
            (await contexto.Proveedores.SingleAsync(p => p.Id == _proveedorId)).Rut = "210000010014";
            await contexto.SaveChangesAsync();
        }

        Assert.True(await ExisteAsync());
        Assert.False(await ExisteAsync(rut: "210000010014"));
    }

    [TheoryConSqlServer]
    [InlineData(0, 1, 111, "CK_FacturasCompra_ImportePositivo")]
    [InlineData(-5, 1, 111, "CK_FacturasCompra_ImportePositivo")]
    [InlineData(100, 3, 111, "CK_FacturasCompra_")]
    [InlineData(100, 1, 999, "CK_FacturasCompra_TipoComprobanteValido")]
    [InlineData(100, 2, 111, "CK_FacturasCompra_CotizacionCompleta")]
    public async Task DatosInvalidos_LosRechazaLaBase(int importe, int moneda, int tipo, string restriccion)
    {
        FacturaCompra factura = CrearFactura(1, (TipoComprobante)tipo, importe: importe, moneda: (Moneda)moneda);

        var excepcion = await Assert.ThrowsAsync<DbUpdateException>(() => GuardarAsync(factura));

        Assert.Contains(restriccion, excepcion.GetBaseException().Message);
    }

    // S5-T27: comprobamos la conservación de los datos
    // económicos e históricos de las notas de ambas categorías.
    [TheoryConSqlServer]
    [InlineData(TipoComprobante.NotaCreditoEFactura, Moneda.UYU)]
    [InlineData(TipoComprobante.NotaCreditoEFactura, Moneda.USD)]
    [InlineData(TipoComprobante.NotaCreditoETicket, Moneda.UYU)]
    [InlineData(TipoComprobante.NotaCreditoETicket, Moneda.USD)]
    [InlineData(TipoComprobante.NotaDebitoEFactura, Moneda.UYU)]
    [InlineData(TipoComprobante.NotaDebitoEFactura, Moneda.USD)]
    [InlineData(TipoComprobante.NotaDebitoETicket, Moneda.UYU)]
    [InlineData(TipoComprobante.NotaDebitoETicket, Moneda.USD)]
    public async Task NotasDeCreditoYDebito_ConservanImportesYCotizaciones(
        TipoComprobante tipo,
        Moneda moneda)
    {
        // Usamos diez decimales para comprobar que la base
        // conserva la precisión completa del importe.
        const decimal importe = 1234.5678901234m;
        const decimal cotizacion = 40.1234567891m;

        // El comprobante es del domingo 20 y la cotización
        // corresponde a la publicación del viernes 18.
        var fechaEmision = new DateOnly(2026, 12, 20);
        var fechaCotizacion = new DateOnly(2026, 12, 18);

        using EopDbContext contexto = CrearContexto();

        int clienteId = await contexto.Proyectos
            .Where(p => p.Id == _proyectoId)
            .Select(p => p.ClienteId)
            .SingleAsync();

        string rutCliente = await contexto.Clientes
            .Where(c => c.Id == clienteId)
            .Select(c => c.Rut)
            .SingleAsync();

        var repositorioCompras =
            new RepositorioFacturasCompra(contexto);

        var repositorioVentas =
            new RepositorioFacturasVenta(contexto);

        // Las compras requieren cotización en ambas monedas.
        FacturaCompra compra = CrearFactura(
            correlativo: 1,
            tipo: tipo,
            numeroReal: "1234",
            importe: importe,
            moneda: moneda,
            cotizacion: cotizacion,
            fechaCotizacion: fechaCotizacion);

        Assert.True(
            await repositorioCompras.AgregarAsync(compra));

        // Utilizamos deliberadamente la misma clave fiscal
        // para comprobar que una compra no bloquea una venta.
        Assert.False(
            await repositorioVentas.ExisteComprobanteActivoAsync(
                RutProveedor,
                tipo,
                "A",
                "1234"));

        decimal? cotizacionVenta =
            moneda == Moneda.USD ? cotizacion : null;

        DateOnly? fechaCotizacionVenta =
            moneda == Moneda.USD ? fechaCotizacion : null;

        var venta = new FacturaVenta(
            1,
            _proyectoId,
            clienteId,
            tipo,
            fechaEmision,
            "A",
            "1234",
            importe,
            moneda,
            RutProveedor,
            rutCliente,
            cotizacionVenta,
            fechaCotizacionVenta,
            "facturas-venta/prueba.pdf",
            "factura.pdf");

        Assert.True(
            await repositorioVentas.AgregarAsync(venta));

        // Volvemos a consultar desde otro contexto para verificar
        // los valores efectivamente persistidos en SQL Server.
        using EopDbContext lectura = CrearContexto();

        FacturaCompra compraGuardada =
            await lectura.FacturasCompra.SingleAsync();

        FacturaVenta ventaGuardada =
            await lectura.FacturasVenta.SingleAsync();

        // Los comprobantes conservan su tipo e importe original.
        Assert.Equal(tipo, compraGuardada.TipoComprobante);
        Assert.Equal(tipo, ventaGuardada.TipoComprobante);

        Assert.Equal(importe, compraGuardada.Importe);
        Assert.Equal(importe, ventaGuardada.Importe);

        Assert.Equal(moneda, compraGuardada.Moneda);
        Assert.Equal(moneda, ventaGuardada.Moneda);

        Assert.Equal(fechaEmision, compraGuardada.FechaEmision);
        Assert.Equal(fechaEmision, ventaGuardada.FechaEmision);

        // Verificamos el valor y la fecha histórica conservados.
        Assert.Equal(cotizacion, compraGuardada.CotizacionAplicada);
        Assert.Equal(
            fechaCotizacion,
            compraGuardada.FechaCotizacionAplicada);

        Assert.Equal(
            cotizacionVenta,
            ventaGuardada.CotizacionAplicada);

        Assert.Equal(
            fechaCotizacionVenta,
            ventaGuardada.FechaCotizacionAplicada);

        // Ambas categorías conservan códigos independientes.
        Assert.Equal("FC-0001", compraGuardada.Codigo);
        Assert.Equal("FV-0001", ventaGuardada.Codigo);

        Assert.False(compraGuardada.Eliminada);
        Assert.False(ventaGuardada.Eliminada);

        // La clave fiscal existe de forma independiente
        // en cada categoría.
        Assert.True(
            await new RepositorioFacturasCompra(lectura)
                .ExisteComprobanteActivoAsync(
                    RutProveedor,
                    tipo,
                    "A",
                    "1234"));

        Assert.True(
            await new RepositorioFacturasVenta(lectura)
                .ExisteComprobanteActivoAsync(
                    RutProveedor,
                    tipo,
                    "A",
                    "1234"));
    }

    // S5-T27: la base debe rechazar cotizaciones inválidas
    // tanto para facturas de compra como de venta.
    [TheoryConSqlServer]
    [InlineData(Moneda.USD, 0, -2)]
    [InlineData(Moneda.USD, -40, -2)]
    [InlineData(Moneda.USD, 40, 1)]
    [InlineData(Moneda.USD, 40, null)]
    [InlineData(Moneda.USD, null, -2)]
    [InlineData(Moneda.UYU, 0, -2)]
    [InlineData(Moneda.UYU, -40, -2)]
    [InlineData(Moneda.UYU, 40, 1)]
    [InlineData(Moneda.UYU, 40, null)]
    [InlineData(Moneda.UYU, null, -2)]
    public async Task CotizacionesInvalidas_SeRechazanEnAmbasCategorias(
        Moneda moneda,
        int? valorCotizacion,
        int? diferenciaDias)
    {
        var fechaEmision = new DateOnly(2026, 12, 20);

        decimal? cotizacion = valorCotizacion;

        DateOnly? fechaCotizacion =
            diferenciaDias.HasValue
                ? fechaEmision.AddDays(diferenciaDias.Value)
                : null;

        // Preparamos una compra con cotización inválida.
        FacturaCompra compra = CrearFactura(
            correlativo: 1,
            moneda: moneda,
            cotizacion: cotizacion,
            fechaCotizacion: fechaCotizacion);

        // Verificamos que SQL Server rechace la compra.
        using (EopDbContext contextoCompra = CrearContexto())
        {
            var repositorio =
                new RepositorioFacturasCompra(contextoCompra);

            DbUpdateException excepcion =
                await Assert.ThrowsAsync<DbUpdateException>(
                    () => repositorio.AgregarAsync(compra));

            Assert.Contains(
                "CK_FacturasCompra_CotizacionCompleta",
                excepcion.GetBaseException().Message);
        }

        // Realizamos la misma comprobación para una venta.
        using (EopDbContext contextoVenta = CrearContexto())
        {
            int clienteId = await contextoVenta.Proyectos
                .Where(p => p.Id == _proyectoId)
                .Select(p => p.ClienteId)
                .SingleAsync();

            string rutCliente = await contextoVenta.Clientes
                .Where(c => c.Id == clienteId)
                .Select(c => c.Rut)
                .SingleAsync();

            var venta = new FacturaVenta(
                1,
                _proyectoId,
                clienteId,
                TipoComprobante.EFactura,
                fechaEmision,
                "A",
                "1234",
                1500m,
                moneda,
                RutProveedor,
                rutCliente,
                cotizacion,
                fechaCotizacion,
                "facturas-venta/prueba.pdf",
                "factura.pdf");

            var repositorio =
                new RepositorioFacturasVenta(contextoVenta);

            DbUpdateException excepcion =
                await Assert.ThrowsAsync<DbUpdateException>(
                    () => repositorio.AgregarAsync(venta));

            Assert.Contains(
                "CK_FacturasVenta_CotizacionCompleta",
                excepcion.GetBaseException().Message);
        }

        // Ninguna de las operaciones inválidas debe dejar
        // una factura registrada en la base de datos.
        using EopDbContext lectura = CrearContexto();

        Assert.Equal(
            0,
            await lectura.FacturasCompra.CountAsync());

        Assert.Equal(
            0,
            await lectura.FacturasVenta.CountAsync());
    }

    [FactConSqlServer]
    public async Task DuplicadoActivo_SeRechazaAunqueCambienDatosEconomicosYProyecto()
    {
        using EopDbContext contexto = CrearContexto();

        Proyecto proyectoOriginal = await contexto.Proyectos
            .SingleAsync(p => p.Id == _proyectoId);

        // Creamos otro proyecto para comprobar que la clave
        // fiscal es global dentro de cada categoría.
        var otroProyecto = new Proyecto
        {
            Codigo = "PRO-20261220-OTRA OBRA-0002",
            NumeroCorrelativo = 2,
            Nombre = "Otra obra de prueba",
            ClienteId = proyectoOriginal.ClienteId,
            ResponsableId = proyectoOriginal.ResponsableId,
            TipoProyectoId = proyectoOriginal.TipoProyectoId,
            FechaInicio = proyectoOriginal.FechaInicio,
            FechaEstimadaFinalizacion =
                proyectoOriginal.FechaEstimadaFinalizacion,
            FechaCreacion = proyectoOriginal.FechaCreacion
        };

        contexto.Proyectos.Add(otroProyecto);
        await contexto.SaveChangesAsync();

        string rutCliente = await contexto.Clientes
            .Where(c => c.Id == proyectoOriginal.ClienteId)
            .Select(c => c.Rut)
            .SingleAsync();

        var fechaEmision = new DateOnly(2026, 12, 20);
        var fechaCotizacion = new DateOnly(2026, 12, 18);

        var repositorioCompras =
            new RepositorioFacturasCompra(contexto);

        var repositorioVentas =
            new RepositorioFacturasVenta(contexto);

        // Registramos los comprobantes originales.
        FacturaCompra compraOriginal = CrearFactura(
            correlativo: 1,
            importe: 1500m,
            moneda: Moneda.UYU,
            cotizacion: 40.5m,
            fechaCotizacion: fechaCotizacion);

        var ventaOriginal = new FacturaVenta(
            1,
            proyectoOriginal.Id,
            proyectoOriginal.ClienteId,
            TipoComprobante.EFactura,
            fechaEmision,
            "A",
            "1234",
            1500m,
            Moneda.UYU,
            RutProveedor,
            rutCliente,
            null,
            null,
            "facturas-venta/original.pdf",
            "original.pdf");

        Assert.True(
            await repositorioCompras.AgregarAsync(compraOriginal));

        Assert.True(
            await repositorioVentas.AgregarAsync(ventaOriginal));

        // Intentamos registrar el mismo comprobante con otro
        // proyecto, fecha, importe, moneda y formato del número.
        var compraDuplicada = new FacturaCompra(
            2,
            otroProyecto.Id,
            _proveedorId,
            TipoComprobante.EFactura,
            fechaEmision.AddDays(1),
            "a-",
            "12.34",
            2000m,
            Moneda.USD,
            RutProveedor,
            40.5m,
            fechaCotizacion,
            "facturas-compra/duplicado.pdf",
            "duplicado.pdf");

        var ventaDuplicada = new FacturaVenta(
            2,
            otroProyecto.Id,
            otroProyecto.ClienteId,
            TipoComprobante.EFactura,
            fechaEmision.AddDays(1),
            "a-",
            "12.34",
            2000m,
            Moneda.USD,
            RutProveedor,
            rutCliente,
            40.5m,
            fechaCotizacion,
            "facturas-venta/duplicado.pdf",
            "duplicado.pdf");

        // Los índices únicos deben impedir ambos registros.
        Assert.False(
            await repositorioCompras.AgregarAsync(compraDuplicada));

        Assert.False(
            await repositorioVentas.AgregarAsync(ventaDuplicada));

        // Solo deben conservarse los comprobantes originales.
        using EopDbContext lectura = CrearContexto();

        FacturaCompra compraGuardada =
            await lectura.FacturasCompra.SingleAsync();

        FacturaVenta ventaGuardada =
            await lectura.FacturasVenta.SingleAsync();

        Assert.Equal(_proyectoId, compraGuardada.ProyectoId);
        Assert.Equal(_proyectoId, ventaGuardada.ProyectoId);

        Assert.Equal(1500m, compraGuardada.Importe);
        Assert.Equal(1500m, ventaGuardada.Importe);

        Assert.Equal(Moneda.UYU, compraGuardada.Moneda);
        Assert.Equal(Moneda.UYU, ventaGuardada.Moneda);

        Assert.Equal("FC-0001", compraGuardada.Codigo);
        Assert.Equal("FV-0001", ventaGuardada.Codigo);
    }


    // ---------- Guardado (S5-T16) ----------

    [FactConSqlServer]
    public async Task Agregar_ConservaLosDatosYElRutHistorico()
    {
        var fechaCotizacion = new DateOnly(2026, 12, 18);
        Assert.True(await AgregarAsync(CrearFactura(1, moneda: Moneda.USD, cotizacion: 40.123456m, fechaCotizacion: fechaCotizacion)));

        using (EopDbContext contexto = CrearContexto())
        {
            (await contexto.Proveedores.SingleAsync(p => p.Id == _proveedorId)).Rut = "210000010014";
            await contexto.SaveChangesAsync();
        }

        using EopDbContext lectura = CrearContexto();
        FacturaCompra guardada = await lectura.FacturasCompra.SingleAsync();
        Assert.Equal(("FC-0001", 1), (guardada.Codigo, guardada.NumeroCorrelativo));
        Assert.Equal((_proyectoId, _proveedorId), (guardada.ProyectoId, guardada.ProveedorId));
        Assert.Equal(RutProveedor, guardada.RutEmisor);
        Assert.Equal((1500m, Moneda.USD), (guardada.Importe, guardada.Moneda));
        Assert.Equal((40.123456m, fechaCotizacion), (guardada.CotizacionAplicada, guardada.FechaCotizacionAplicada));
        Assert.Equal(("facturas/prueba.pdf", "factura.pdf"), (guardada.ReferenciaPdf, guardada.NombrePdf));
        Assert.False(guardada.Eliminada);
    }

    [FactConSqlServer]
    public async Task Agregar_ElMismoComprobanteALaVez_GuardaUnoSolo()
    {
        bool[] resultados = await Task.WhenAll(
            Enumerable.Range(1, 5).Select(correlativo => AgregarAsync(CrearFactura(correlativo))));

        Assert.Single(resultados, guardada => guardada);
        using EopDbContext contexto = CrearContexto();
        Assert.Equal(1, await contexto.FacturasCompra.CountAsync());
    }

    [FactConSqlServer]
    public async Task Agregar_OtroError_NoSeInformaComoDuplicado() =>
        await Assert.ThrowsAsync<DbUpdateException>(() => AgregarAsync(CrearFactura(1, importe: 0)));

    [FactConSqlServer]
    public async Task ExisteCorrelativo_DistingueLoGuardadoAunDespuesDeUnGuardadoFallido()
    {
        await GuardarAsync(CrearFactura(1));
        using EopDbContext contexto = CrearContexto();
        var repositorio = new RepositorioFacturasCompra(contexto);
        await Assert.ThrowsAsync<DbUpdateException>(() => repositorio.AgregarAsync(CrearFactura(2, numeroReal: "5678", importe: 0)));

        Assert.True(await repositorio.ExisteCorrelativoAsync(1));
        Assert.False(await repositorio.ExisteCorrelativoAsync(2));
    }

    [FactConSqlServer]
    public async Task Correlativo_PasaDel9999YNoAfectaALasVentas()
    {
        using EopDbContext contexto = CrearContexto();
        var compras = new RepositorioFacturasCompra(contexto);

        Assert.Equal(1, await compras.ObtenerSiguienteCorrelativoAsync());

        await contexto.Database.ExecuteSqlRawAsync("ALTER SEQUENCE [SecuenciaFacturasCompra] RESTART WITH 9999");

        Assert.Equal(9999, await compras.ObtenerSiguienteCorrelativoAsync());
        Assert.Equal(10000, await compras.ObtenerSiguienteCorrelativoAsync());
        Assert.Equal(1, await new RepositorioFacturasVenta(contexto).ObtenerSiguienteCorrelativoAsync());
    }

    [FactConSqlServer]
    public async Task Correlativo_PedidosSimultaneos_NoSeRepite()
    {
        int[] correlativos = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            using EopDbContext contexto = CrearContexto();
            return await new RepositorioFacturasCompra(contexto).ObtenerSiguienteCorrelativoAsync();
        }));

        Assert.Equal(Enumerable.Range(1, 10), correlativos.Order());
    }

    // ---------- Eliminación lógica (S5-T19, US-049) ----------

    [FactConSqlServer]
    public async Task Eliminar_ConservaElRegistroYPermiteReingresarElComprobanteConOtroCodigo()
    {
        FacturaCompra original = CrearFactura(1, moneda: Moneda.USD, cotizacion: 40.5m, fechaCotizacion: new DateOnly(2026, 12, 18));
        await GuardarAsync(original);

        Assert.True(await EliminarAsync(original.Id));
        Assert.False(await ExisteAsync());
        Assert.True(await AgregarAsync(CrearFactura(2)));

        using EopDbContext contexto = CrearContexto();
        FacturaCompra[] facturas = await contexto.FacturasCompra.OrderBy(f => f.Id).ToArrayAsync();
        Assert.Equal([("FC-0001", true), ("FC-0002", false)], facturas.Select(f => (f.Codigo, f.Eliminada)));

        // Salvo la marca, la fila eliminada queda idéntica a la original.
        contexto.Entry(facturas[0]).Property(f => f.Eliminada).CurrentValue = false;
        Assert.Equivalent(original, facturas[0], strict: true);
    }

    [FactConSqlServer]
    public async Task Eliminar_InexistenteOYaEliminada_DevuelveFalseSinTocarLasDemas()
    {
        FacturaCompra yaEliminada = CrearFactura(1);
        await GuardarAsync(yaEliminada, eliminada: true);
        await GuardarAsync(CrearFactura(2));

        Assert.False(await EliminarAsync(yaEliminada.Id));
        Assert.False(await EliminarAsync(999999));
        Assert.True(await ExisteAsync());
    }

    [FactConSqlServer]
    public async Task Eliminar_LaMismaFacturaALaVez_SoloUnoLoLogra()
    {
        FacturaCompra factura = CrearFactura(1);
        await GuardarAsync(factura);

        bool[] resultados = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => EliminarAsync(factura.Id)));

        Assert.Single(resultados, seElimino => seElimino);
    }

    [FactConSqlServer]
    public async Task Eliminar_DesdeOtroProyecto_NoTocaLaFactura()
    {
        FacturaCompra factura = CrearFactura(1);
        await GuardarAsync(factura);

        Assert.False(await EliminarAsync(factura.Id, _proyectoId + 1));
        Assert.True(await ExisteAsync());
    }

    private async Task<bool> EliminarAsync(int facturaId, int? proyectoId = null)
    {
        using EopDbContext contexto = CrearContexto();
        return await new RepositorioEliminacionFacturas(contexto)
            .MarcarCompraEliminadaAsync(proyectoId ?? _proyectoId, facturaId);
    }

    private async Task<bool> AgregarAsync(FacturaCompra factura)
    {
        using EopDbContext contexto = CrearContexto();
        return await new RepositorioFacturasCompra(contexto).AgregarAsync(factura);
    }

    private FacturaCompra CrearFactura(
        int correlativo,
        TipoComprobante tipo = TipoComprobante.EFactura,
        string numeroReal = "1234",
        decimal importe = 1500m,
        Moneda moneda = Moneda.UYU,
        decimal? cotizacion = null,
        DateOnly? fechaCotizacion = null) =>
        new(correlativo, _proyectoId, _proveedorId, tipo, new DateOnly(2026, 12, 20),
            "A", numeroReal, importe, moneda, RutProveedor, cotizacion, fechaCotizacion, "facturas/prueba.pdf", "factura.pdf");

    private async Task GuardarAsync(FacturaCompra factura, bool eliminada = false)
    {
        using EopDbContext contexto = CrearContexto();
        contexto.FacturasCompra.Add(factura);
        contexto.Entry(factura).Property(f => f.Eliminada).CurrentValue = eliminada;
        await contexto.SaveChangesAsync();
    }

    private async Task<bool> ExisteAsync(
        string rut = RutProveedor,
        TipoComprobante tipo = TipoComprobante.EFactura,
        string serie = "A",
        string numeroReal = "1234")
    {
        using EopDbContext contexto = CrearContexto();
        return await new RepositorioFacturasCompra(contexto).ExisteComprobanteActivoAsync(rut, tipo, serie, numeroReal);
    }

    private EopDbContext CrearContexto() => new(
        new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);
}
