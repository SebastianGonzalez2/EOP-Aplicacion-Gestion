using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Proveedores;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Facturacion;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T02: resumen general de la ficha (US-028, RF-55), pedido por HTTP a la app entera.
public sealed class ResumenProyectoTests : IDisposable
{
    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Resumen_MuestraLasFechasYLosCuatroContadoresPorSeparado(string rol)
    {
        int proyectoId = CrearProyecto(1, participantes: 3);

        string ficha = await LeerFichaAsync(proyectoId, rol);

        Assert.Equal("3", Contador(ficha, "participantes"));
        // Sin nada cargado los tres contadores muestran cero.
        foreach (string nombre in new[] { "documentos", "facturas-venta", "facturas-compra" })
        {
            Assert.Equal("0", Contador(ficha, nombre));
        }

        string fechas = Regex.Match(ficha, "<dl[^>]*data-fechas-proyecto.*?</dl>", RegexOptions.Singleline).Value;
        Assert.Matches("<dt>Fecha de inicio</dt>\\s*<dd[^>]*>10/12/2026</dd>", fechas);
        Assert.Matches("<dt>Fecha estimada de finalización</dt>\\s*<dd[^>]*>20/01/2027</dd>", fechas);
        // Las fechas se muestran solo en el resumen, no repetidas en la información general.
        Assert.Single(Regex.Matches(ficha, "<dt>Fecha de inicio</dt>"));
        Assert.Single(Regex.Matches(ficha, "<dt>Fecha estimada de finalización</dt>"));
    }

    [Fact]
    public async Task Resumen_CuentaSoloLosParticipantesDelProyectoConsultado()
    {
        int conUno = CrearProyecto(1, participantes: 1);
        int conDos = CrearProyecto(2, participantes: 2);

        Assert.Equal("1", Contador(await LeerFichaAsync(conUno, "Administrador"), "participantes"));
        Assert.Equal("2", Contador(await LeerFichaAsync(conDos, "Administrador"), "participantes"));
    }

    // S5-T22 (US-036, RF-55): cada cantidad sale de lo activo del proyecto consultado.
    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task Resumen_CuentaSoloLoActivoDelProyectoConsultado(string rol)
    {
        int proyecto = CrearProyecto(1, participantes: 1);
        int otro = CrearProyecto(2, participantes: 1);
        GuardarDocumentos(proyecto, 4);
        GuardarDocumentos(otro, 1);
        GuardarFacturas(proyecto, ventas: [(1, false), (2, false), (3, true)], compras: [(1, false), (2, true)]);
        GuardarFacturas(otro, ventas: [(4, false)], compras: [(3, false), (4, false), (5, false)]);

        string ficha = await LeerFichaAsync(proyecto, rol);

        Assert.Equal("4", Contador(ficha, "documentos"));
        Assert.Equal("2", Contador(ficha, "facturas-venta"));
        Assert.Equal("1", Contador(ficha, "facturas-compra"));
    }

    // RF-78: eliminar una factura baja solo el contador de su categoría.
    [Theory]
    [InlineData(true, "1", "2")]
    [InlineData(false, "2", "1")]
    public async Task Resumen_AlEliminarUnaFactura_DisminuyeSoloSuContador(bool esVenta, string ventas, string compras)
    {
        int proyecto = CrearProyecto(1, participantes: 1);
        GuardarFacturas(proyecto, ventas: [(1, false), (2, false)], compras: [(1, false), (2, false)]);
        string antes = await LeerFichaAsync(proyecto, "Supervisor");

        using (IServiceScope alcance = _fabrica.Services.CreateScope())
        {
            EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
            var repositorio = new RepositorioEliminacionFacturas(contexto);
            int facturaId = esVenta ? contexto.FacturasVenta.First().Id : contexto.FacturasCompra.First().Id;

            Assert.True(esVenta
                ? await repositorio.MarcarVentaEliminadaAsync(proyecto, facturaId)
                : await repositorio.MarcarCompraEliminadaAsync(proyecto, facturaId));
        }

        string despues = await LeerFichaAsync(proyecto, "Supervisor");

        Assert.Equal(("2", "2"), (Contador(antes, "facturas-venta"), Contador(antes, "facturas-compra")));
        Assert.Equal((ventas, compras), (Contador(despues, "facturas-venta"), Contador(despues, "facturas-compra")));
    }

    private void GuardarDocumentos(int proyectoId, int cantidad)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
        int tipoDocumentoId = contexto.TiposDocumento.First().Id;

        contexto.DocumentosProyecto.AddRange(Enumerable.Range(1, cantidad).Select(numero => new DocumentoProyecto
        {
            ProyectoId = proyectoId,
            TipoDocumentoId = tipoDocumentoId,
            NombreArchivo = $"plano-{numero}.pdf",
            ReferenciaArchivo = $"documentos/{proyectoId}-{numero}.pdf",
            TamanioEnBytes = 100,
            FechaSubida = new DateTime(2026, 12, 8, 15, 0, 0),
            SubidoPorId = _fabrica.UsuarioActivoId
        }));
        contexto.SaveChanges();
    }

    private void GuardarFacturas(
        int proyectoId, (int Numero, bool Eliminada)[] ventas, (int Numero, bool Eliminada)[] compras)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();
        var fecha = new DateOnly(2026, 12, 1);

        Proveedor? proveedor = contexto.Proveedores.FirstOrDefault();

        if (proveedor == null)
        {
            proveedor = DatosDePruebaProveedores.CrearProveedor();
            contexto.Proveedores.Add(proveedor);
            contexto.SaveChanges();
        }

        foreach ((int numero, bool eliminada) in ventas)
        {
            var venta = new FacturaVenta(numero, proyectoId, _fabrica.ClienteActivoId, TipoComprobante.EFactura,
                fecha, "A", numero.ToString(), 100m, Moneda.UYU, "214873040018", "215521750017",
                null, null, "facturas/prueba.pdf", "prueba.pdf");
            contexto.FacturasVenta.Add(venta);
            contexto.Entry(venta).Property(f => f.Eliminada).CurrentValue = eliminada;
        }

        foreach ((int numero, bool eliminada) in compras)
        {
            var compra = new FacturaCompra(numero, proyectoId, proveedor.Id, TipoComprobante.EFactura,
                fecha, "A", numero.ToString(), 100m, Moneda.UYU, "215521750017",
                null, null, "facturas/prueba.pdf", "prueba.pdf");
            contexto.FacturasCompra.Add(compra);
            contexto.Entry(compra).Property(f => f.Eliminada).CurrentValue = eliminada;
        }

        contexto.SaveChanges();
    }

    // Devuelve lo que muestra un contador debajo de su etiqueta.
    private static string Contador(string ficha, string nombre) => Regex.Match(
        ficha,
        $"data-contador=\"{nombre}\"[^>]*>\\s*<div class=\"contador-etiqueta\">.*?</div>\\s*<[^>]+>([^<]*)<",
        RegexOptions.Singleline).Groups[1].Value;

    private async Task<string> LeerFichaAsync(int proyectoId, string rol)
    {
        using HttpClient cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);

        HttpResponseMessage respuesta = await cliente.GetAsync($"/Proyectos/Detalle/{proyectoId}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private int CrearProyecto(int numero, int participantes)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        List<Usuario> usuarios = Enumerable.Range(1, participantes)
            .Select(i => new Usuario
            {
                NombreCompleto = $"Participante {numero}-{i}",
                CorreoCorporativo =$"participante{numero}-{i}@ejemplo.com",
                Rol = RolUsuario.Operador,
                EntraObjectId = $"participante-{numero}-{i}",
                Activo = true
            })
            .ToList();
        contexto.Usuarios.AddRange(usuarios);
        contexto.SaveChanges();

        var proyecto = new Proyecto
        {
            Codigo = $"PRO-20261207-RESUMEN-000{numero}",
            NumeroCorrelativo = numero,
            Nombre = $"Obra {numero}",
            ClienteId = _fabrica.ClienteActivoId,
            TipoProyectoId = _fabrica.TipoProyectoId,
            ResponsableId = usuarios[0].Id,
            FechaInicio = new DateOnly(2026, 12, 10),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 7, 15, 0, 0)
        };
        usuarios.ForEach(usuario => proyecto.IncorporarParticipante(usuario.Id));

        contexto.Proyectos.Add(proyecto);
        contexto.SaveChanges();

        return proyecto.Id;
    }
}
