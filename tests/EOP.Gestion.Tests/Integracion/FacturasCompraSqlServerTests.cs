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

// S5-T15 (US-068): la tabla de facturas de compra y su clave fiscal, contra SQL Server real.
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

    private FacturaCompra CrearFactura(
        int correlativo,
        TipoComprobante tipo = TipoComprobante.EFactura,
        string numeroReal = "1234",
        decimal importe = 1500m,
        Moneda moneda = Moneda.UYU) =>
        new($"FC-{correlativo:D4}", correlativo, _proyectoId, _proveedorId, tipo, new DateOnly(2026, 12, 20),
            "A", numeroReal, importe, moneda, RutProveedor, null, null, "facturas/prueba.pdf", "factura.pdf");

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
