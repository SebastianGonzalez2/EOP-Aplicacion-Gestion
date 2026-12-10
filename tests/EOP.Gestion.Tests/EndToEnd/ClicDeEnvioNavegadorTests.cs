using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;

namespace EOP.Gestion.Tests.EndToEnd;

// Corregir un campo con error y apretar el botón sin salir antes del campo: el clic tiene que llegar
// al botón aunque al perder el foco se borre el mensaje. La ventana es alta para que la página no
// tenga desplazamiento vertical que disimule si el botón se mueve.
public sealed class ClicDeEnvioNavegadorTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private AplicacionEnNavegador? _aplicacion;
    private int _materialId;

    public async Task InitializeAsync()
    {
        if (RequisitosEnNavegador.MotivoParaOmitir != null)
        {
            return;
        }

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.MigrateAsync();

            var asociado = DatosDePruebaProveedores.CrearProveedor("Proveedor A", "215521750017");
            var disponible = DatosDePruebaProveedores.CrearProveedor("Proveedor B", "210000000019");
            var cable = new Material { Nombre = "Cable de cobre", Unidad = UnidadMedida.Metro };
            contexto.AddRange(asociado, disponible, cable);
            await contexto.SaveChangesAsync();

            contexto.Add(new MaterialProveedor
            {
                MaterialId = cable.Id,
                ProveedorId = asociado.Id,
                PrecioUnitario = 100m,
                Moneda = Moneda.UYU,
                FechaUltimaActualizacion = new DateTime(2026, 11, 1, 10, 0, 0)
            });
            await contexto.SaveChangesAsync();

            _materialId = cable.Id;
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

    // Se envía el formulario vacío para que aparezcan los errores y después se completa solo lo
    // indicado: lo demás sigue mal, así que la página no cambia y se puede mirar dónde cayó el clic.
    [TheoryEnNavegador]
    [InlineData("/Clientes/Registrar", "#NumeroNacionalWhatsApp=99123456")]
    [InlineData("/Usuarios/Registrar", "#NombreCompleto=Ana Prueba")]
    [InlineData("/Presupuestos/Crear", "#NombreProyecto=Planta")]
    [InlineData("/Proyectos/Crear", "#Nombre=Planta")]
    [InlineData("/Materiales/Registrar", "#Moneda=UYU", "#PrecioUnitario=10")]
    [InlineData("/Materiales/AgregarProveedor?materialId={material}", "#Moneda=UYU", "#PrecioUnitario=10")]
    public Task AlCorregirUnCampo_ElPrimerClicLlegaAlBoton(string ruta, params string[] correcciones) =>
        ComprobarAsync(ruta, vaciar: [], correcciones);

    // La edición llega completa, así que primero se borran dos datos para provocar los errores.
    [FactEnNavegador]
    public Task AlCorregirUnCampoEnLaEdicion_ElPrimerClicLlegaAlBoton() =>
        ComprobarAsync(
            "/Materiales/Editar?materialId={material}",
            vaciar: ["#Nombre", "#Referencias_0__PrecioUnitario"],
            correcciones: ["#Nombre=Cable"]);

    private async Task ComprobarAsync(string ruta, string[] vaciar, string[] correcciones)
    {
        var (_, objectId) = await _aplicacion!.CrearUsuarioAsync(RolUsuario.Administrador);
        IBrowserContext navegador = await _aplicacion.AbrirNavegadorAsync(objectId, 1366, 2000);
        IPage pagina = await _aplicacion.IniciarSesionAsync(navegador);

        await pagina.GotoAsync(ruta.Replace("{material}", _materialId.ToString()));
        foreach (string campo in vaciar)
        {
            await pagina.FillAsync(campo, "");
        }

        ILocator boton = pagina.Locator("form.panel button.btn-primary[type=submit]");
        await boton.ClickAsync();
        await Assertions.Expect(pagina.Locator(".field-validation-error").First).ToBeVisibleAsync();

        foreach (string correccion in correcciones)
        {
            string[] partes = correccion.Split('=');
            ILocator campo = pagina.Locator(partes[0]);
            await campo.FocusAsync();

            if (await campo.EvaluateAsync<bool>("e => e.tagName === 'SELECT'"))
            {
                await campo.SelectOptionAsync(partes[1]);
            }
            else
            {
                await campo.FillAsync(partes[1]);
            }
        }

        await pagina.EvaluateAsync("""
            () => document.addEventListener('click',
                e => window.clicEnElBoton = e.target.closest('button.btn-primary') !== null, true)
            """);
        await boton.ClickAsync();

        Assert.True(await pagina.EvaluateAsync<bool>("() => window.clicEnElBoton === true"),
            "El botón se movió al apretarlo y el clic cayó afuera.");
    }

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);
}
