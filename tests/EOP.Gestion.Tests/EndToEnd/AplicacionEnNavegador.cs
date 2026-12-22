using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Infrastructure.Integraciones.DatosUruguay;
using EOP.Gestion.Tests.Compartido;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace EOP.Gestion.Tests.EndToEnd;

// La app real escuchando por HTTPS en un puerto local, manejada por un navegador real (Playwright).
// Solo se sustituye lo externo: Microsoft Entra ID (ProveedorEntraSimulado, atendido en la misma
// dirección), datosUruguay, Azure Blob Storage y la base (SQL Server de prueba). El navegador no puede salir de localhost.
internal sealed class AplicacionEnNavegador : IAsyncDisposable
{
    private const string RutaAutorizacion = "/entra-simulado/authorize";
    private const string RutaCierre = "/entra-simulado/logout";
    private const string CookieDeUsuario = "eop-usuario-e2e";

    private readonly ConcurrentDictionary<string, Dictionary<string, object>> _usuarios = new();
    private readonly X509Certificate2 _certificado = CrearCertificado();
    private FabricaConEntraSimulado _fabrica = null!;
    private IPlaywright _playwright = null!;
    private IBrowser _navegador = null!;

    private AplicacionEnNavegador(string urlBase) => UrlBase = urlBase;

    public string UrlBase { get; }

    public ProveedorDatosUruguaySimulado DatosUruguay { get; } = new();

    public AzureBlobSimulado Azure { get; } = new();

    // Excepciones de JavaScript de cualquier página: ninguna prueba debería producir una.
    public ConcurrentQueue<string> ErroresDeScript { get; } = new();

    public static async Task<AplicacionEnNavegador> IniciarAsync(string cadenaSqlServer)
    {
        int puerto = BuscarPuertoLibre();
        var app = new AplicacionEnNavegador($"https://localhost:{puerto}");

        app._fabrica = new FabricaConEntraSimulado(cadenaSqlServer, servicios =>
        {
            servicios.AddHttpClient<ClienteDatosUruguay>().ConfigurePrimaryHttpMessageHandler(() => app.DatosUruguay);
            servicios.AddSingleton<IServicioAlmacenamiento>(_ => app.Azure.CrearServicio());
            servicios.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration!.AuthorizationEndpoint = app.UrlBase + RutaAutorizacion;
                opciones.Configuration.EndSessionEndpoint = app.UrlBase + RutaCierre;
            });
            servicios.AddSingleton<IStartupFilter>(new PantallasDeEntraSimulado(app));
        });
        app._fabrica.Entra.UrlDeLaApp = app.UrlBase;
        app._fabrica.UseKestrel(opciones => opciones.ListenLocalhost(puerto, escucha => escucha.UseHttps(app._certificado)));
        app._fabrica.StartServer();

        app._playwright = await Playwright.CreateAsync();
        app._navegador = await app._playwright.Chromium.LaunchAsync(new() { Channel = NavegadorDePrueba.Canal });
        Assertions.SetDefaultExpectTimeout(15_000);

        return app;
    }

    public async Task<(int Id, string ObjectId)> CrearUsuarioAsync(RolUsuario rol)
    {
        string objectId = Guid.NewGuid().ToString();
        string correo = $"{Guid.NewGuid():N}@eop.com.uy";
        int id = await _fabrica.GuardarUsuarioAsync(correo, objectId, rol);

        _usuarios[objectId] = new Dictionary<string, object>
        {
            ["sub"] = objectId,
            ["oid"] = objectId,
            ["name"] = $"{rol} de prueba",
            ["preferred_username"] = correo
        };

        return (id, objectId);
    }

    // Un contexto es un navegador independiente: sus pestañas comparten cookies entre sí.
    public async Task<IBrowserContext> AbrirNavegadorAsync(string objectId, int ancho = 1366, int alto = 900)
    {
        IBrowserContext contexto = await _navegador.NewContextAsync(new()
        {
            BaseURL = UrlBase,
            IgnoreHTTPSErrors = true,
            Locale = "es-UY",
            ViewportSize = new() { Width = ancho, Height = alto }
        });

        await contexto.RouteAsync(url => !url.StartsWith(UrlBase, StringComparison.Ordinal), ruta => ruta.AbortAsync());
        await contexto.AddCookiesAsync([new() { Name = CookieDeUsuario, Value = objectId, Url = UrlBase }]);
        contexto.Page += (_, pagina) => pagina.PageError += (_, error) => ErroresDeScript.Enqueue(error);

        return contexto;
    }

    // Entrar a cualquier pantalla sin sesión recorre el login completo y vuelve al inicio.
    public async Task<IPage> IniciarSesionAsync(IBrowserContext contexto)
    {
        IPage pagina = await contexto.NewPageAsync();
        await pagina.GotoAsync("/");
        await Assertions.Expect(pagina.Locator(".usuario-boton")).ToBeVisibleAsync();
        return pagina;
    }

    // Capturas para la evidencia de QA: solo se escriben si se indica una carpeta.
    public static async Task CapturarAsync(IPage pagina, string nombre)
    {
        string? carpeta = Environment.GetEnvironmentVariable("EOP_EVIDENCIAS_DIR");
        if (!string.IsNullOrWhiteSpace(carpeta))
        {
            await pagina.ScreenshotAsync(new()
            {
                Path = Path.Combine(carpeta, nombre + ".png"),
                Animations = ScreenshotAnimations.Disabled
            });
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _navegador.CloseAsync();
        _playwright.Dispose();
        await _fabrica.DisposeAsync();
        _certificado.Dispose();
    }

    private static int BuscarPuertoLibre()
    {
        using var escucha = new TcpListener(IPAddress.Loopback, 0);
        escucha.Start();
        return ((IPEndPoint)escucha.LocalEndpoint).Port;
    }

    // Certificado autofirmado que vive solo mientras dura la prueba; el navegador de prueba lo acepta.
    private static X509Certificate2 CrearCertificado()
    {
        using var clave = RSA.Create(2048);
        var pedido = new CertificateRequest("CN=localhost", clave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var nombres = new SubjectAlternativeNameBuilder();
        nombres.AddDnsName("localhost");
        pedido.CertificateExtensions.Add(nombres.Build());

        using X509Certificate2 temporal = pedido.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        // En Windows, HTTPS no acepta una clave solo en memoria: se vuelve a cargar desde PFX.
        return X509CertificateLoader.LoadPkcs12(temporal.Export(X509ContentType.Pfx), null);
    }

    // Hace de las pantallas de Microsoft: "autentica" al usuario elegido por el navegador de prueba y
    // devuelve el código por form_post, igual que el Entra ID real.
    private sealed class PantallasDeEntraSimulado(AplicacionEnNavegador aplicacion) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> siguiente) => constructor =>
        {
            // Fuera de Development y sin publicar, MapStaticAssets responde vacío: los archivos de
            // wwwroot se sirven directamente desde la carpeta del proyecto.
            constructor.UseStaticFiles();

            constructor.Use(async (HttpContext http, RequestDelegate continuar) =>
            {
                if (http.Request.Path == RutaAutorizacion)
                {
                    var consulta = http.Request.Query;
                    string codigo = aplicacion._fabrica.Entra.EmitirCodigo(
                        consulta["nonce"]!, consulta["code_challenge"]!, aplicacion._usuarios[http.Request.Cookies[CookieDeUsuario]!]);

                    http.Response.ContentType = "text/html; charset=utf-8";
                    await http.Response.WriteAsync($"""
                        <form method="post" action="{WebUtility.HtmlEncode(consulta["redirect_uri"])}">
                            <input type="hidden" name="code" value="{codigo}">
                            <input type="hidden" name="state" value="{WebUtility.HtmlEncode(consulta["state"])}">
                        </form>
                        <script>document.forms[0].submit()</script>
                        """);
                }
                else if (http.Request.Path == RutaCierre)
                {
                    string destino = http.Request.Query["post_logout_redirect_uri"]!;
                    string estado = Uri.EscapeDataString(http.Request.Query["state"].ToString());
                    http.Response.Redirect($"{destino}?state={estado}");
                }
                else
                {
                    await continuar(http);
                }
            });

            siguiente(constructor);
        };
    }
}

// Navegador instalado que usan las pruebas. Se prefiere Edge (viene con Windows) para no descargar nada.
internal static class NavegadorDePrueba
{
    private static readonly Lazy<string?> CanalDetectado = new(() => Task.Run(DetectarAsync).GetAwaiter().GetResult());

    public static string? Canal => CanalDetectado.Value;

    private static async Task<string?> DetectarAsync()
    {
        foreach (string canal in new[] { "msedge", "chrome", "chromium" })
        {
            try
            {
                using IPlaywright playwright = await Playwright.CreateAsync();
                await using IBrowser navegador = await playwright.Chromium.LaunchAsync(new() { Channel = canal });
                return canal;
            }
            catch (PlaywrightException)
            {
                // Ese navegador no está instalado: probamos el siguiente.
            }
        }

        return null;
    }
}

// Como [Fact], pero la prueba figura como "omitida" si falta SQL Server o un navegador compatible.
public sealed class FactEnNavegadorAttribute : FactAttribute
{
    public FactEnNavegadorAttribute() => Skip = RequisitosEnNavegador.MotivoParaOmitir;
}

public sealed class TheoryEnNavegadorAttribute : TheoryAttribute
{
    public TheoryEnNavegadorAttribute() => Skip = RequisitosEnNavegador.MotivoParaOmitir;
}

internal static class RequisitosEnNavegador
{
    public static string? MotivoParaOmitir
    {
        get
        {
            if (!ServidorSqlDePrueba.EstaDisponible)
            {
                return ServidorSqlDePrueba.MotivoParaOmitir;
            }

            return NavegadorDePrueba.Canal == null ? "No hay un navegador compatible (Edge o Chrome) para Playwright." : null;
        }
    }
}
