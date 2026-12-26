using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Facturacion;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

public class FacturasVentaSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion =
        ServidorSqlDePrueba.CrearCadenaParaBaseNueva();

    private int _clienteId;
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
            Rut = "215521750017",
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

        var tipoProyecto = new TipoProyecto
        {
            Nombre = "Tipo de prueba"
        };

        contexto.AddRange(cliente, responsable, tipoProyecto);
        await contexto.SaveChangesAsync();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261220-OBRA-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra de prueba",
            ClienteId = cliente.Id,
            ResponsableId = responsable.Id,
            TipoProyectoId = tipoProyecto.Id,
            FechaInicio = new DateOnly(2026, 12, 20),
            FechaEstimadaFinalizacion = new DateOnly(2027, 2, 20),
            FechaCreacion = new DateTime(2026, 12, 20, 15, 0, 0)
        };

        contexto.Proyectos.Add(proyecto);
        await contexto.SaveChangesAsync();

        _clienteId = cliente.Id;
        _proyectoId = proyecto.Id;
    }

    public async Task DisposeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.EnsureDeletedAsync();
    }

    private EopDbContext CrearContexto()
    {
        return new EopDbContext(
            new DbContextOptionsBuilder<EopDbContext>()
                .UseSqlServer(_cadenaConexion)
                .Options);
    }

    private FacturaVenta CrearFactura(
        int correlativo = 1,
        TipoComprobante tipo = TipoComprobante.EFactura,
        decimal importe = 1500,
        Moneda moneda = Moneda.UYU,
        string numeroReal = "1234",
        string referenciaPdf = "facturas/prueba.pdf",
        int? proyectoId = null,
        decimal? cotizacion = null,
        DateOnly? fechaCotizacion = null)
    {
        return new FacturaVenta(
            correlativo,
            proyectoId ?? _proyectoId,
            _clienteId,
            tipo,
            new DateOnly(2026, 12, 20),
            "A",
            numeroReal,
            importe,
            moneda,
            "215521750025",
            "215521750017",
            cotizacion,
            fechaCotizacion,
            referenciaPdf,
            "factura.pdf");
    }

    private async Task GuardarAsync(FacturaVenta factura)
    {
        using EopDbContext contexto = CrearContexto();

        contexto.FacturasVenta.Add(factura);
        await contexto.SaveChangesAsync();
    }

    private async Task ComprobarRechazoAsync(
        FacturaVenta factura,
        string restriccionEsperada)
    {
        DbUpdateException excepcion =
            await Assert.ThrowsAsync<DbUpdateException>(
                () => GuardarAsync(factura));

        Assert.Contains(
            restriccionEsperada,
            excepcion.GetBaseException().Message);
    }

    [FactConSqlServer]
    public async Task FacturaValida_ConservaSusDatos()
    {
        FacturaVenta factura = CrearFactura();

        await GuardarAsync(factura);

        using EopDbContext contexto = CrearContexto();

        FacturaVenta guardada =
            await contexto.FacturasVenta.SingleAsync();

        Assert.Equal("FV-0001", guardada.Codigo);
        Assert.Equal(1, guardada.NumeroCorrelativo);
        Assert.Equal(_proyectoId, guardada.ProyectoId);
        Assert.Equal(_clienteId, guardada.ClienteId);
        Assert.Equal("215521750017", guardada.RutReceptor);
        Assert.Equal(1500m, guardada.Importe);
        Assert.Equal(Moneda.UYU, guardada.Moneda);
        Assert.Equal("facturas/prueba.pdf", guardada.ReferenciaPdf);
        Assert.False(guardada.Eliminada);
    }

    [TheoryConSqlServer]
    [InlineData(TipoComprobante.EFactura)]
    [InlineData(TipoComprobante.ETicket)]
    [InlineData(TipoComprobante.NotaCreditoEFactura)]
    [InlineData(TipoComprobante.NotaCreditoETicket)]
    [InlineData(TipoComprobante.NotaDebitoEFactura)]
    [InlineData(TipoComprobante.NotaDebitoETicket)]
    public async Task LosSeisTiposDeComprobante_SePuedenGuardar(
        TipoComprobante tipo)
    {
        await GuardarAsync(CrearFactura(tipo: tipo));

        using EopDbContext contexto = CrearContexto();

        FacturaVenta factura =
            await contexto.FacturasVenta.SingleAsync();

        Assert.Equal(tipo, factura.TipoComprobante);
    }

    [FactConSqlServer]
    public async Task TipoInvalido_LoRechazaLaBase()
    {
        FacturaVenta factura =
            CrearFactura(tipo: (TipoComprobante)999);

        await ComprobarRechazoAsync(
            factura,
            "CK_FacturasVenta_TipoComprobanteValido");
    }

    [TheoryConSqlServer]
    [InlineData(0)]
    [InlineData(-100)]
    public async Task ImporteNoPositivo_LoRechazaLaBase(int importe)
    {
        await ComprobarRechazoAsync(
            CrearFactura(importe: importe),
            "CK_FacturasVenta_ImportePositivo");
    }

    [FactConSqlServer]
    public async Task ComprobanteActivoDuplicado_LoRechazaLaBase()
    {
        await GuardarAsync(CrearFactura());

        await ComprobarRechazoAsync(
            CrearFactura(correlativo: 2),
            "IX_FacturasVenta_ComprobanteActivo");
    }

    [FactConSqlServer]
    public async Task ComprobanteEliminado_PermiteUnNuevoRegistro()
    {
        await GuardarAsync(CrearFactura());

        using (EopDbContext contexto = CrearContexto())
        {
            FacturaVenta factura =
                await contexto.FacturasVenta.SingleAsync();

            // Simulamos la marca de eliminación lógica
            // para probar el índice filtrado.
            contexto.Entry(factura)
                .Property(f => f.Eliminada)
                .CurrentValue = true;

            await contexto.SaveChangesAsync();
        }

        await GuardarAsync(CrearFactura(correlativo: 2));

        using EopDbContext contextoLectura = CrearContexto();

        Assert.Equal(
            2,
            await contextoLectura.FacturasVenta.CountAsync());

        Assert.Equal(
            1,
            await contextoLectura.FacturasVenta.CountAsync(
                f => !f.Eliminada));
    }

    // S5-T19 (US-049)
    [FactConSqlServer]
    public async Task Eliminar_ConservaElRegistroYPermiteReingresarElComprobanteConOtroCodigo()
    {
        FacturaVenta original = CrearFactura();
        await GuardarAsync(original);

        using (EopDbContext contexto = CrearContexto())
        {
            var eliminacion = new RepositorioEliminacionFacturas(contexto);

            Assert.False(await eliminacion.MarcarVentaEliminadaAsync(original.ProyectoId, 999999));
            Assert.False(await eliminacion.MarcarVentaEliminadaAsync(original.ProyectoId + 1, original.Id));
            Assert.True(await eliminacion.MarcarVentaEliminadaAsync(original.ProyectoId, original.Id));
            Assert.False(await eliminacion.MarcarVentaEliminadaAsync(original.ProyectoId, original.Id));
            Assert.False(await new RepositorioFacturasVenta(contexto).ExisteComprobanteActivoAsync(
                original.RutEmisor, original.TipoComprobante, original.Serie, original.NumeroReal));
        }

        await GuardarAsync(CrearFactura(correlativo: 2));

        using EopDbContext lectura = CrearContexto();
        FacturaVenta[] facturas = await lectura.FacturasVenta.OrderBy(f => f.Id).ToArrayAsync();
        Assert.Equal([("FV-0001", true), ("FV-0002", false)], facturas.Select(f => (f.Codigo, f.Eliminada)));

        // Salvo la marca, la fila eliminada queda idéntica a la original.
        lectura.Entry(facturas[0]).Property(f => f.Eliminada).CurrentValue = false;
        Assert.Equivalent(original, facturas[0], strict: true);
    }

    [FactConSqlServer]
    public async Task FacturaSinPdf_LoRechazaLaBase()
    {
        await ComprobarRechazoAsync(
            CrearFactura(referenciaPdf: ""),
            "CK_FacturasVenta_PdfObligatorio");
    }

    [FactConSqlServer]
    public async Task ProyectoInexistente_LoRechazaLaClaveForanea()
    {
        await ComprobarRechazoAsync(
            CrearFactura(proyectoId: 999999),
            "FK_FacturasVenta_Proyectos_ProyectoId");
    }

    [FactConSqlServer]
    public async Task FacturaEnUsdSinCotizacion_LoRechazaLaBase()
    {
        await ComprobarRechazoAsync(
            CrearFactura(moneda: Moneda.USD),
            "CK_FacturasVenta_CotizacionCompleta");
    }

    [FactConSqlServer]
    public async Task FacturaEnUsd_ConservaCotizacionHistorica()
    {
        var fecha = new DateOnly(2026, 12, 18);

        await GuardarAsync(CrearFactura(
            moneda: Moneda.USD,
            cotizacion: 40.123456m,
            fechaCotizacion: fecha));

        using EopDbContext contexto = CrearContexto();

        FacturaVenta guardada =
            await contexto.FacturasVenta.SingleAsync();

        Assert.Equal(40.123456m, guardada.CotizacionAplicada);
        Assert.Equal(fecha, guardada.FechaCotizacionAplicada);
        Assert.Equal(Moneda.USD, guardada.Moneda);
    }

    [FactConSqlServer]
    public async Task NumeroNormalizado_SeGuardaSinSeparadores()
    {
        await GuardarAsync(CrearFactura(numeroReal: "12.34"));

        using EopDbContext contexto = CrearContexto();

        FacturaVenta guardada =
            await contexto.FacturasVenta.SingleAsync();

        Assert.Equal("1234", guardada.NumeroReal);
    }

    [FactConSqlServer]
    public async Task ComprobanteNormalizadoDuplicado_LoRechazaElIndice()
    {
        await GuardarAsync(CrearFactura(numeroReal: "12.34"));

        await ComprobarRechazoAsync(
            CrearFactura(
                correlativo: 2,
                numeroReal: "1-234"),
            "IX_FacturasVenta_ComprobanteActivo");
    }

    [FactConSqlServer]
    public async Task ConsultaDuplicados_ConsideraLaIdentificacionCompleta()
    {
        await GuardarAsync(CrearFactura());

        using EopDbContext contexto = CrearContexto();

        var repositorio = new RepositorioFacturasVenta(contexto);

        Assert.True(await repositorio.ExisteComprobanteActivoAsync(
            "215521750025",
            TipoComprobante.EFactura,
            "A",
            "1234"));

        Assert.False(await repositorio.ExisteComprobanteActivoAsync(
            "215521750025",
            TipoComprobante.ETicket,
            "A",
            "1234"));

        Assert.False(await repositorio.ExisteComprobanteActivoAsync(
            "215521750025",
            TipoComprobante.EFactura,
            "B",
            "1234"));
    }


    [FactConSqlServer]
    public async Task Agregar_ConservaElRutHistoricoDelCliente()
    {
        var fechaCotizacion = new DateOnly(2026, 12, 18);

        using (EopDbContext contexto = CrearContexto())
        {
            var repositorio = new RepositorioFacturasVenta(contexto);

            FacturaVenta factura = CrearFactura(
                moneda: Moneda.USD,
                cotizacion: 40.123456m,
                fechaCotizacion: fechaCotizacion);

            Assert.True(await repositorio.AgregarAsync(factura));
        }

        // Modificamos el RUT actual del cliente.
        using (EopDbContext contexto = CrearContexto())
        {
            Cliente cliente = await contexto.Clientes.SingleAsync(
                c => c.Id == _clienteId);

            cliente.Rut = "210000010014";

            await contexto.SaveChangesAsync();
        }

        using EopDbContext lectura = CrearContexto();

        FacturaVenta guardada =
            await lectura.FacturasVenta.SingleAsync();

        Assert.Equal("FV-0001", guardada.Codigo);
        Assert.Equal(_proyectoId, guardada.ProyectoId);
        Assert.Equal(_clienteId, guardada.ClienteId);

        // La factura conserva el RUT original.
        Assert.Equal("215521750017", guardada.RutReceptor);

        Assert.Equal(1500m, guardada.Importe);
        Assert.Equal(Moneda.USD, guardada.Moneda);
        Assert.Equal(40.123456m, guardada.CotizacionAplicada);
        Assert.Equal(fechaCotizacion, guardada.FechaCotizacionAplicada);
        Assert.Equal("facturas/prueba.pdf", guardada.ReferenciaPdf);
    }

    [FactConSqlServer]
    public async Task Agregar_ComprobantesSimultaneos_GuardaSoloUno()
    {
        bool[] resultados = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(async _ =>
            {
                using EopDbContext contexto = CrearContexto();

                var repositorio =
                    new RepositorioFacturasVenta(contexto);

                int correlativo =
                    await repositorio.ObtenerSiguienteCorrelativoAsync();

                return await repositorio.AgregarAsync(
                    CrearFactura(correlativo));
            }));

        Assert.Single(resultados, guardada => guardada);

        using EopDbContext lectura = CrearContexto();

        Assert.Equal(
            1,
            await lectura.FacturasVenta.CountAsync());
    }

    [FactConSqlServer]
    public async Task Agregar_OtroError_NoSeInformaComoDuplicado()
    {
        using EopDbContext contexto = CrearContexto();

        var repositorio = new RepositorioFacturasVenta(contexto);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => repositorio.AgregarAsync(
                CrearFactura(importe: 0)));
    }

    [FactConSqlServer]
    public async Task Agregar_DuplicadoNoImpideGuardarOtraFactura()
    {
        using EopDbContext contexto = CrearContexto();

        var repositorio = new RepositorioFacturasVenta(contexto);

        Assert.True(await repositorio.AgregarAsync(
            CrearFactura(correlativo: 1)));

        Assert.False(await repositorio.AgregarAsync(
            CrearFactura(correlativo: 2)));

        Assert.True(await repositorio.AgregarAsync(
            CrearFactura(
                correlativo: 3,
                numeroReal: "5678")));

        Assert.Equal(
            2,
            await contexto.FacturasVenta.CountAsync());
    }

    [FactConSqlServer]
    public async Task ExisteCorrelativo_DistingueLoRegistrado()
    {
        await GuardarAsync(CrearFactura(correlativo: 1));

        using EopDbContext contexto = CrearContexto();

        var repositorio = new RepositorioFacturasVenta(contexto);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => repositorio.AgregarAsync(
                CrearFactura(
                    correlativo: 2,
                    numeroReal: "5678",
                    importe: 0)));

        Assert.True(
            await repositorio.ExisteCorrelativoAsync(1));

        Assert.False(
            await repositorio.ExisteCorrelativoAsync(2));
    }

    [FactConSqlServer]
    public async Task Secuencia_PedidosSimultaneos_NoRepiteCorrelativos()
    {
        int[] correlativos = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(async _ =>
            {
                using EopDbContext contexto = CrearContexto();

                var repositorio =
                    new RepositorioFacturasVenta(contexto);

                return await repositorio
                    .ObtenerSiguienteCorrelativoAsync();
            }));

        Assert.Equal(
            Enumerable.Range(1, 10),
            correlativos.Order());
    }

    [FactConSqlServer]
    public async Task SecuenciaDeVentas_NoModificaLaDeCompras()
    {
        using EopDbContext contexto = CrearContexto();

        var ventas = new RepositorioFacturasVenta(contexto);

        var compras = new RepositorioFacturasCompra(contexto);

        Assert.Equal(
            1,
            await ventas.ObtenerSiguienteCorrelativoAsync());

        Assert.Equal(
            2,
            await ventas.ObtenerSiguienteCorrelativoAsync());

        Assert.Equal(
            1,
            await compras.ObtenerSiguienteCorrelativoAsync());
    }


    [FactConSqlServer]
    public async Task Secuencia_EntregaCorrelativosConsecutivos()
    {
        using EopDbContext contexto = CrearContexto();

        var repositorio = new RepositorioFacturasVenta(contexto);

        int primero =
            await repositorio.ObtenerSiguienteCorrelativoAsync();

        int segundo =
            await repositorio.ObtenerSiguienteCorrelativoAsync();

        Assert.Equal(1, primero);
        Assert.Equal(2, segundo);
    }

    [FactConSqlServer]
    public async Task Secuencia_PermiteSuperarEl9999()
    {
        using EopDbContext contexto = CrearContexto();

        await contexto.Database.ExecuteSqlRawAsync(
            "ALTER SEQUENCE [SecuenciaFacturasVenta] RESTART WITH 9999");

        var repositorio = new RepositorioFacturasVenta(contexto);

        int primero =
            await repositorio.ObtenerSiguienteCorrelativoAsync();

        int segundo =
            await repositorio.ObtenerSiguienteCorrelativoAsync();

        Assert.Equal(9999, primero);
        Assert.Equal(10000, segundo);

        Assert.Equal("FV-9999", CrearFactura(primero).Codigo);
        Assert.Equal("FV-10000", CrearFactura(segundo).Codigo);
    }
}