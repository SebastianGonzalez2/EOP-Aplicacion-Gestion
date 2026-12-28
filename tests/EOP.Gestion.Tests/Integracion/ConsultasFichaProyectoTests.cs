using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using EOP.Gestion.WebApp.ViewModels.Proyectos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T29: ficha y consultas del proyecto (US-028, US-034 y US-036; RF-54, RF-55, RF-60, RF-73 y RF-82),
// pedidas por HTTP a la app entera. Hay dos proyectos con datos en todas las secciones y nombres que no se
// repiten, para que cualquier mezcla entre ellos se note.
public sealed class ConsultasFichaProyectoTests : IDisposable
{
    private const string Identidad = "quien-consulta";

    private readonly FormularioCrearProyectoTests.FabricaDePrueba _fabrica = new();
    private readonly Obra _alfa;
    private readonly Obra _zulu;

    public ConsultasFichaProyectoTests()
    {
        _fabrica.Azure.Responder = _ => AzureBlobSimulado.RespuestaConArchivo([1, 2, 3], "application/pdf");

        // Quien consulta no es Responsable ni participante de ninguno de los dos.
        Guardar(contexto =>
        {
            contexto.Usuarios.Single(u => u.Id == _fabrica.UsuarioActivoId).EntraObjectId = Identidad;
        });

        _alfa = CrearObra("Alfa", numero: 1, rut: "215521750033", tipoProyectoId: 1,
            EstadoProyecto.EnEjecucion, MedioEnvioPresupuesto.WhatsApp,
            // Las 01:30 UTC del 8 son las 22:30 del 7 en Uruguay.
            creadoUtc: new DateTime(2026, 12, 8, 1, 30, 0));
        _zulu = CrearObra("Zulu", numero: 2, rut: "215521750041", tipoProyectoId: 2,
            EstadoProyecto.EnPausa, MedioEnvioPresupuesto.CorreoElectronico,
            creadoUtc: new DateTime(2026, 11, 15, 15, 0, 0));
    }

    public void Dispose() => _fabrica.Dispose();

    [Theory]
    [InlineData("Operador")]
    [InlineData("Supervisor")]
    [InlineData("Administrador")]
    public async Task InformacionGeneral_EsLaDelProyectoElegido(string rol)
    {
        string alfa = await LeerFichaAsync(_alfa.ProyectoId, SeccionFichaProyecto.Resumen, rol);
        string zulu = await LeerFichaAsync(_zulu.ProyectoId, SeccionFichaProyecto.Resumen, rol);

        ComprobarGenerales(alfa, "Alfa", "Obra", "En ejecución", "07/12/2026", "WhatsApp");
        ComprobarGenerales(zulu, "Zulu", "Eficiencia energética", "En pausa", "15/11/2026", "Correo electrónico");
    }

    // RF-54: un cliente o un responsable inactivados siguen figurando en sus proyectos.
    [Fact]
    public async Task InformacionGeneral_ConElClienteYElResponsableInactivos_LosSigueMostrando()
    {
        Guardar(contexto =>
        {
            Proyecto proyecto = contexto.Proyectos.Single(p => p.Id == _alfa.ProyectoId);
            contexto.Clientes.Single(c => c.Id == proyecto.ClienteId).Activo = false;
            contexto.Usuarios.Single(u => u.Id == proyecto.ResponsableId).Activo = false;
        });

        string ficha = await LeerFichaAsync(_alfa.ProyectoId, SeccionFichaProyecto.Resumen);

        ComprobarGenerales(ficha, "Alfa", "Obra", "En ejecución", "07/12/2026", "WhatsApp");
    }

    // RF-55: cada contador coincide con lo que se ve al entrar a su sección.
    [Theory]
    [InlineData("Alfa")]
    [InlineData("Zulu")]
    public async Task Contadores_CoincidenConLoQueMuestraCadaSeccion(string nombre)
    {
        Obra obra = nombre == "Alfa" ? _alfa : _zulu;
        string resumen = await LeerFichaAsync(obra.ProyectoId, SeccionFichaProyecto.Resumen);

        var secciones = new (string Contador, SeccionFichaProyecto Seccion, string Elemento, int Cantidad)[]
        {
            ("documentos", SeccionFichaProyecto.Documentos, "<td class=\"col-principal", obra.Documentos),
            ("facturas-venta", SeccionFichaProyecto.FacturasDeVenta, "<td class=\"num fw-semibold\">FV-", obra.Ventas),
            ("facturas-compra", SeccionFichaProyecto.FacturasDeCompra, "<td class=\"num fw-semibold\">FC-", obra.Compras),
            ("participantes", SeccionFichaProyecto.Participantes, "<li ", obra.Participantes)
        };

        foreach (var (contador, seccion, elemento, cantidad) in secciones)
        {
            string contenido = Contenido(await LeerFichaAsync(obra.ProyectoId, seccion));

            Assert.Equal(cantidad.ToString(), Contador(resumen, contador));
            Assert.Equal(cantidad, Regex.Matches(contenido, Regex.Escape(elemento)).Count);
        }
    }

    [Theory]
    [InlineData(SeccionFichaProyecto.Resumen, "Obra Alfa")]
    [InlineData(SeccionFichaProyecto.Presupuesto, "PRES-20261201-ALFA-0001")]
    [InlineData(SeccionFichaProyecto.Documentos, "documento-Alfa-1.pdf")]
    [InlineData(SeccionFichaProyecto.FacturasDeVenta, "FV-0101")]
    [InlineData(SeccionFichaProyecto.FacturasDeCompra, "Proveedor Alfa")]
    [InlineData(SeccionFichaProyecto.Cronograma, "Obra Alfa")]
    [InlineData(SeccionFichaProyecto.Participantes, "Participante Alfa")]
    [InlineData(SeccionFichaProyecto.ResumenEconomico, "Obra Alfa")]
    public async Task CadaSeccion_MuestraSoloDatosDeEseProyecto(SeccionFichaProyecto seccion, string datoPropio)
    {
        foreach (string rol in new[] { "Operador", "Supervisor", "Administrador" })
        {
            // La página completa, con los diálogos de confirmación incluidos.
            string ficha = await LeerFichaAsync(_alfa.ProyectoId, seccion, rol);

            Assert.Contains(datoPropio, ficha);
            ComprobarSinDatosDeZulu(ficha);
        }
    }

    // RF-56: cada proyecto lista a los suyos, también a quien después se inactivó.
    [Fact]
    public async Task Participantes_SonLosDelProyectoAunqueEstenInactivos()
    {
        string alfa = Contenido(await LeerFichaAsync(_alfa.ProyectoId, SeccionFichaProyecto.Participantes));
        string zulu = Contenido(await LeerFichaAsync(_zulu.ProyectoId, SeccionFichaProyecto.Participantes));

        Assert.Equal(["Participante Alfa", "Responsable Alfa"], Elementos(alfa));
        Assert.Equal(["Ayudante Zulu", "Participante Zulu", "Responsable Zulu"], Elementos(zulu));
    }

    // RNF-4: el proyecto lo decide la ruta. Lo que se agregue a mano en la consulta no lo cambia.
    [Theory]
    [InlineData(SeccionFichaProyecto.Resumen)]
    [InlineData(SeccionFichaProyecto.Presupuesto)]
    [InlineData(SeccionFichaProyecto.Documentos)]
    [InlineData(SeccionFichaProyecto.FacturasDeVenta)]
    [InlineData(SeccionFichaProyecto.FacturasDeCompra)]
    [InlineData(SeccionFichaProyecto.Participantes)]
    public async Task IdentificadoresAgregadosALaDireccion_NoTraenDatosDeOtroProyecto(SeccionFichaProyecto seccion)
    {
        int otro = _zulu.ProyectoId;

        string ficha = await LeerHtmlAsync(
            $"/Proyectos/Detalle/{_alfa.ProyectoId}?seccion={seccion}&id={otro}&proyectoId={otro}" +
            $"&ProyectoId={otro}&Proyecto.Id={otro}&presupuestoId={_zulu.PresupuestoId}");

        Assert.Contains("Obra Alfa", ficha);
        ComprobarSinDatosDeZulu(ficha);
    }

    // Cada archivo se abre desde su proyecto; pedirlo desde otro responde como si no existiera.
    [Fact]
    public async Task ArchivosDeOtroProyecto_NoSeEntreganAunqueSeManipuleLaDireccion()
    {
        using HttpClient cliente = CrearCliente("Administrador");

        foreach (string ruta in RutasDeArchivos(_zulu.ProyectoId, _zulu))
        {
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(ruta)).StatusCode);
        }

        _fabrica.Azure.Pedidos.Clear();

        foreach (string ruta in RutasDeArchivos(_alfa.ProyectoId, _zulu))
        {
            Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await cliente.GetAsync($"{ruta}&id={_zulu.ProyectoId}&proyectoId={_zulu.ProyectoId}")).StatusCode);
        }

        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/0")]
    [InlineData("/-1")]
    [InlineData("/999")]
    [InlineData("/abc")]
    [InlineData("/2147483648")]
    [InlineData("/1%20OR%201=1")]
    public async Task ConsultasConUnProyectoInvalido_DanNoEncontrado(string id)
    {
        using HttpClient cliente = CrearCliente("Administrador");
        string[] rutas =
        [
            $"/Proyectos/Detalle{id}",
            $"/Proyectos/Detalle{id}?seccion=Documentos",
            $"/Proyectos/DescargarDocumento{id}?documentoId={_alfa.DocumentoId}",
            $"/Proyectos/VerDocumento{id}?documentoId={_alfa.DocumentoId}",
            $"/PdfFacturas/VerVenta{id}?facturaId={_alfa.VentaId}",
            $"/PdfFacturas/DescargarCompra{id}?facturaId={_alfa.CompraId}"
        ];

        foreach (string ruta in rutas)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(ruta)).StatusCode);
        }

        Assert.Empty(_fabrica.Azure.Pedidos);
    }

    private static void ComprobarGenerales(
        string ficha, string nombre, string tipo, string estado, string fechaCreacion, string medio)
    {
        Assert.Contains($"<h1>Obra {nombre}</h1>", ficha);
        Assert.Contains($"PRO-20261207-{nombre.ToUpperInvariant()}-", ficha);
        Assert.Matches($"<span class=\"estado [^\"]*\"[^>]*>\\s*(<[^>]*></[^>]*>)?\\s*{estado}\\s*</span>", ficha);

        var datos = new (string Etiqueta, string Valor)[]
        {
            ("Cliente", $"Cliente {nombre}"),
            ("Tipo de proyecto", tipo),
            ("Responsable", $"Responsable {nombre}"),
            ("Fecha de creación", fechaCreacion),
            ("Medio de comunicación", medio)
        };

        foreach (var (etiqueta, valor) in datos)
        {
            Assert.Matches($"<dt>{etiqueta}</dt>\\s*<dd[^>]*>(<i [^>]*></i>)?{valor}</dd>", ficha);
        }
    }

    // Los nombres, códigos y archivos del segundo proyecto. Las facturas suyas van del 0201 en adelante.
    private static void ComprobarSinDatosDeZulu(string ficha)
    {
        Assert.DoesNotContain("zulu", ficha, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("FV-02", ficha);
        Assert.DoesNotContain("FC-02", ficha);
    }

    private static string Contenido(string ficha) =>
        Regex.Match(ficha, "<div class=\"p-4\" data-seccion=.*?</section>", RegexOptions.Singleline).Value;

    private static string Contador(string ficha, string nombre) => Regex.Match(
        ficha,
        $"data-contador=\"{nombre}\"[^>]*>\\s*<div class=\"contador-etiqueta\">.*?</div>\\s*<[^>]+>([^<]*)<",
        RegexOptions.Singleline).Groups[1].Value;

    private static string[] Elementos(string contenido) =>
        Regex.Matches(contenido, "<li[^>]*>(.*?)</li>").Select(elemento => elemento.Groups[1].Value).ToArray();

    private static string[] RutasDeArchivos(int proyectoId, Obra archivos) =>
    [
        $"/Proyectos/DescargarDocumento/{proyectoId}?documentoId={archivos.DocumentoId}",
        $"/Proyectos/VerDocumento/{proyectoId}?documentoId={archivos.DocumentoId}",
        $"/PdfFacturas/VerVenta/{proyectoId}?facturaId={archivos.VentaId}",
        $"/PdfFacturas/DescargarVenta/{proyectoId}?facturaId={archivos.VentaId}",
        $"/PdfFacturas/VerCompra/{proyectoId}?facturaId={archivos.CompraId}",
        $"/PdfFacturas/DescargarCompra/{proyectoId}?facturaId={archivos.CompraId}"
    ];

    private Task<string> LeerFichaAsync(int proyectoId, SeccionFichaProyecto seccion, string rol = "Operador") =>
        LeerHtmlAsync($"/Proyectos/Detalle/{proyectoId}?seccion={seccion}", rol);

    private async Task<string> LeerHtmlAsync(string ruta, string rol = "Operador")
    {
        using HttpClient cliente = CrearCliente(rol);

        HttpResponseMessage respuesta = await cliente.GetAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private HttpClient CrearCliente(string rol)
    {
        HttpClient cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoRol, rol);
        cliente.DefaultRequestHeaders.Add(FormularioCrearProyectoTests.EsquemaDePrueba.EncabezadoIdentidad, Identidad);

        return cliente;
    }

    // Un proyecto con algo en cada sección. Alfa tiene menos de todo que Zulu, así ningún contador coincide.
    private Obra CrearObra(
        string nombre, int numero, string rut, int tipoProyectoId, EstadoProyecto estado,
        MedioEnvioPresupuesto medio, DateTime creadoUtc)
    {
        int clienteId = _fabrica.AgregarCliente($"Cliente {nombre}", rut, $"+5989912345{numero}", activo: true);
        int documentos = numero;
        int ventas = numero + 1;
        int compras = numero;

        var responsable = NuevoUsuario($"Responsable {nombre}", activo: true);
        var participantes = new List<Usuario> { responsable, NuevoUsuario($"Participante {nombre}", activo: false) };
        if (numero == 2)
        {
            participantes.Add(NuevoUsuario($"Ayudante {nombre}", activo: true));
        }

        Guardar(contexto => contexto.Usuarios.AddRange(participantes));

        var proyecto = new Proyecto
        {
            Codigo = $"PRO-20261207-{nombre.ToUpperInvariant()}-{numero:0000}",
            NumeroCorrelativo = numero,
            Nombre = $"Obra {nombre}",
            ClienteId = clienteId,
            TipoProyectoId = tipoProyectoId,
            ResponsableId = responsable.Id,
            Estado = estado,
            FechaInicio = new DateOnly(2026, 12, 10),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = creadoUtc
        };
        participantes.ForEach(usuario => proyecto.IncorporarParticipante(usuario.Id));
        Guardar(contexto => contexto.Proyectos.Add(proyecto));

        var presupuesto = new Presupuesto
        {
            Codigo = $"PRES-20261201-{nombre.ToUpperInvariant()}-{numero:0000}",
            NumeroCorrelativo = numero,
            NombreProyecto = proyecto.Nombre,
            ClienteId = clienteId,
            TipoProyectoId = tipoProyectoId,
            ResponsableId = responsable.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.Aprobado,
            FechaCreacion = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc)
        };
        Guardar(contexto =>
        {
            contexto.Presupuestos.Add(presupuesto);
            contexto.Entry(presupuesto).Property(p => p.ProyectoId).CurrentValue = proyecto.Id;
            contexto.Entry(presupuesto).Property(p => p.MedioEnvio).CurrentValue = medio;
            contexto.Entry(presupuesto).Property(p => p.FechaEnvio).CurrentValue = new DateOnly(2026, 11, 2);
            contexto.Entry(presupuesto).Property(p => p.FechaVencimiento).CurrentValue = new DateOnly(2026, 12, 2);
        });

        List<DocumentoProyecto> documentosGuardados = Enumerable.Range(1, documentos)
            .Select(i => new DocumentoProyecto
            {
                ProyectoId = proyecto.Id,
                TipoDocumentoId = 1,
                NombreArchivo = $"documento-{nombre}-{i}.pdf",
                ReferenciaArchivo = $"documentos-proyecto/{Guid.NewGuid():N}.pdf",
                TamanioEnBytes = 100,
                FechaSubida = new DateTime(2026, 12, 8, 15, 0, 0),
                SubidoPorId = responsable.Id
            })
            .ToList();
        Guardar(contexto => contexto.DocumentosProyecto.AddRange(documentosGuardados));

        var proveedor = DatosDePruebaProveedores.CrearProveedor($"Proveedor {nombre}", rut);
        Guardar(contexto => contexto.Proveedores.Add(proveedor));

        var fecha = new DateOnly(2026, 12, 1);
        List<FacturaVenta> facturasVenta = Enumerable.Range(1, ventas)
            .Select(i => new FacturaVenta(numero * 100 + i, proyecto.Id, clienteId, TipoComprobante.EFactura,
                fecha, "A", (numero * 100 + i).ToString(), 100m, Moneda.UYU, "214873040018", rut,
                null, null, $"facturas-venta/{Guid.NewGuid():N}.pdf", $"venta-{nombre}.pdf"))
            .ToList();
        List<FacturaCompra> facturasCompra = Enumerable.Range(1, compras)
            .Select(i => new FacturaCompra(numero * 100 + i, proyecto.Id, proveedor.Id, TipoComprobante.EFactura,
                fecha, "A", (numero * 100 + i).ToString(), 100m, Moneda.UYU, "215521750017",
                null, null, $"facturas-compra/{Guid.NewGuid():N}.pdf", $"compra-{nombre}.pdf"))
            .ToList();
        Guardar(contexto =>
        {
            contexto.FacturasVenta.AddRange(facturasVenta);
            contexto.FacturasCompra.AddRange(facturasCompra);
        });

        return new Obra(proyecto.Id, presupuesto.Id, documentosGuardados[0].Id, facturasVenta[0].Id,
            facturasCompra[0].Id, documentos, ventas, compras, participantes.Count);
    }

    private static Usuario NuevoUsuario(string nombre, bool activo) => new()
    {
        NombreCompleto = nombre,
        CorreoCorporativo = nombre.Replace(' ', '.').ToLowerInvariant() + "@eop.com.uy",
        Rol = RolUsuario.Operador,
        Activo = activo
    };

    private void Guardar(Action<EopDbContext> cambiar)
    {
        using IServiceScope alcance = _fabrica.Services.CreateScope();
        EopDbContext contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        cambiar(contexto);
        contexto.SaveChanges();
    }

    private sealed record Obra(
        int ProyectoId, int PresupuestoId, int DocumentoId, int VentaId, int CompraId,
        int Documentos, int Ventas, int Compras, int Participantes);
}
