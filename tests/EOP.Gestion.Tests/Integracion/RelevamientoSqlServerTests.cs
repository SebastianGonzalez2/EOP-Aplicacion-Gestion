using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S6-T01 (US-004, RF-06): recorrido completo del relevamiento escrito contra SQL Server real, con el
// mismo borrador temporal y «Guardar borrador» que usan los conceptos.
public class RelevamientoSqlServerTests : IAsyncLifetime
{
    private const string MensajeAplicado = "El relevamiento se modificó en el borrador.";
    private const string MensajeGuardado = "El borrador se guardó correctamente.";

    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private int _presupuestoId;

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
            Nombre = "Cliente Relevamiento S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var responsable = new Usuario
        {
            NombreCompleto = "Operador Inicial",
            CorreoCorporativo = "inicial-relevamiento@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };
        contexto.AddRange(cliente, responsable, tipoProyecto);
        await contexto.SaveChangesAsync();

        var presupuesto = new Presupuesto
        {
            Codigo = "PRES-20261229-RELEVAMIENTO-0001",
            NumeroCorrelativo = 1,
            NombreProyecto = "Proyecto Relevamiento",
            ClienteId = cliente.Id,
            TipoProyectoId = tipoProyecto.Id,
            PlazoVigenciaDias = 30,
            ResponsableId = responsable.Id,
            Estado = EstadoPresupuesto.Borrador,
            FechaCreacion = new DateTime(2026, 12, 29, 12, 0, 0)
        };
        contexto.Add(presupuesto);
        await contexto.SaveChangesAsync();

        _presupuestoId = presupuesto.Id;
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

    [FactConSqlServer]
    public async Task Texto_NoSePersisteHastaGuardarBorradorYDespuesSeRecupera()
    {
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador);
        const string texto = "Relevamiento en planta:\n- 4 luminarias\n- Tablero <principal> & \"secundario\"";

        HttpResponseMessage aplicado = await ActualizarAsync(navegador, texto);

        Assert.Equal(HttpStatusCode.Redirect, aplicado.StatusCode);
        Assert.Empty(await RelevamientosGuardadosAsync());

        string pantalla = await LeerPaginaAsync(navegador);
        Assert.Contains(MensajeAplicado, pantalla);
        Assert.Contains("Tenés cambios sin guardar", pantalla);
        Assert.Equal(texto, TextoDelPanel(pantalla));

        await GuardarBorradorAsync(navegador);

        Relevamiento guardado = Assert.Single(await RelevamientosGuardadosAsync());
        Assert.Equal(_presupuestoId, guardado.PresupuestoId);
        Assert.Equal(texto, guardado.TextoActual);
        Assert.NotNull(guardado.FechaUltimaModificacion);
        Assert.Contains(MensajeGuardado, await LeerPaginaAsync(navegador));

        // Otra persona, en otra sesión, ve lo que quedó guardado.
        var supervisor = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor, responsable: false);
        Assert.Equal(texto, TextoDelPanel(await LeerPaginaAsync(supervisor)));
    }

    [FactConSqlServer]
    public async Task Modificar_ReutilizaLaMismaFila_YBorrarElTextoLoDejaVacio()
    {
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador);

        await ActualizarAsync(navegador, "Primera versión");
        await GuardarBorradorAsync(navegador);
        int idOriginal = Assert.Single(await RelevamientosGuardadosAsync()).Id;

        await ActualizarAsync(navegador, "Segunda versión");
        await GuardarBorradorAsync(navegador);

        Relevamiento modificado = Assert.Single(await RelevamientosGuardadosAsync());
        Assert.Equal(idOriginal, modificado.Id);
        Assert.Equal("Segunda versión", modificado.TextoActual);

        await ActualizarAsync(navegador, "   ");
        await GuardarBorradorAsync(navegador);

        Relevamiento vacio = Assert.Single(await RelevamientosGuardadosAsync());
        Assert.Null(vacio.TextoActual);
        Assert.Contains("Todavía no hay observaciones del relevamiento.", await LeerPaginaAsync(navegador));
    }

    [FactConSqlServer]
    public async Task CambiarSoloElRelevamiento_NoDesactualizaLaConfirmacionNiElPdf()
    {
        using (EopDbContext contexto = CrearContexto())
        {
            Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
            presupuesto.ConfirmarDatosEconomicos(
                1000m, 25m, 40m, new DateOnly(2026, 12, 29), DateTime.UtcNow);
            presupuesto.AsociarPdfComercial(
                "propuestas-comerciales/relevamiento.pdf", "Propuesta.pdf", DateTime.UtcNow);
            await contexto.SaveChangesAsync();
        }

        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador);

        await ActualizarAsync(navegador, "Observación agregada después de cargar el PDF");
        await GuardarBorradorAsync(navegador);

        Assert.Single(await RelevamientosGuardadosAsync());
        using EopDbContext lectura = CrearContexto();
        Presupuesto despues = await lectura.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
        Assert.False(despues.ConfirmacionDesactualizada);
        Assert.False(despues.PdfComercialDesactualizado);
    }

    [FactConSqlServer]
    public async Task DosUsuarios_ElSegundoNoPisaElRelevamientoGuardadoPorElPrimero()
    {
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var operador = await IniciarSesionAsync(fabrica, RolUsuario.Operador);
        var supervisor = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor, responsable: false);

        await ActualizarAsync(operador, "Texto del operador");
        await ActualizarAsync(supervisor, "Texto del supervisor");
        await GuardarBorradorAsync(operador);
        await GuardarBorradorAsync(supervisor);

        Assert.Equal("Texto del operador", Assert.Single(await RelevamientosGuardadosAsync()).TextoActual);

        // El segundo no pierde lo que escribió: sigue pendiente para que lo pueda revisar.
        string pantalla = await LeerPaginaAsync(supervisor);
        Assert.Equal("Texto del supervisor", TextoDelPanel(pantalla));
    }

    [FactConSqlServer]
    public async Task OperadorQueNoEsResponsable_PuedeLeerPeroNoEscribir()
    {
        await GuardarDirectamenteAsync("Observaciones existentes");
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, responsable: false);

        string pantalla = await LeerPaginaAsync(navegador);
        Assert.Equal("Observaciones existentes", TextoDelPanel(pantalla));
        Assert.DoesNotContain("Editar relevamiento", pantalla);

        // Con el token de otra pantalla propia, el servidor igual rechaza el envío directo.
        HttpResponseMessage respuesta = await navegador.PostAsync(
            $"/ConceptosPresupuesto/ActualizarRelevamiento/{_presupuestoId}",
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = await LeerTokenDeCierreDeSesionAsync(navegador),
                ["textoRelevamiento"] = "Intento sin permiso"
            });

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location?.ToString());
        Assert.Equal("Observaciones existentes", Assert.Single(await RelevamientosGuardadosAsync()).TextoActual);
    }

    [FactConSqlServer]
    public async Task SiElPresupuestoDejaDeSerEditable_NoSeAceptaElCambio()
    {
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador);
        EstadoFormulario estadoAntes = await LeerEstadoAsync(navegador);

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Presupuestos.Where(p => p.Id == _presupuestoId)
                .ExecuteUpdateAsync(c => c.SetProperty(p => p.Estado, EstadoPresupuesto.Aprobado));
        }

        HttpResponseMessage respuesta = await ActualizarAsync(navegador, "Tarde", estadoAntes);

        Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location?.ToString());
        Assert.Empty(await RelevamientosGuardadosAsync());
    }

    [FactConSqlServer]
    public async Task Descartar_QuitaElTextoPendienteYConservaElGuardado()
    {
        await GuardarDirectamenteAsync("Texto ya guardado");
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador);
        await ActualizarAsync(navegador, "Texto que se va a descartar");
        EstadoFormulario estado = await LeerEstadoAsync(navegador);

        await navegador.PostAsync(
            $"/ConceptosPresupuesto/DescartarCambios/{_presupuestoId}",
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = estado.Token,
                ["borradorId"] = estado.BorradorId,
                ["versionBorrador"] = estado.VersionBorrador
            });

        Assert.Equal("Texto ya guardado", TextoDelPanel(await LeerPaginaAsync(navegador)));
        Assert.Equal("Texto ya guardado", Assert.Single(await RelevamientosGuardadosAsync()).TextoActual);
    }

    [FactConSqlServer]
    public async Task EnvioDesactualizado_SeRechazaYElDialogoConservaLoEscrito()
    {
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador);
        EstadoFormulario pestanaVieja = await LeerEstadoAsync(navegador);
        await ActualizarAsync(navegador, "Escrito en la pestaña nueva");

        HttpResponseMessage respuesta = await ActualizarAsync(
            navegador, "Escrito en la pestaña vieja", pestanaVieja);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        string html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.Matches("id=\"modalRelevamiento\"[^>]*data-abrir-al-cargar=\"true\"", html);
        Assert.Matches("id=\"modalAgregarConcepto\"[^>]*data-abrir-al-cargar=\"false\"", html);
        Assert.Contains("Escrito en la pestaña vieja</textarea>", html);
        Assert.Equal("Escrito en la pestaña nueva", TextoDelPanel(html));
    }

    // ----- Ayudas -----

    private sealed record EstadoFormulario(
        string Token, string EsperabaCambiosPendientes, string BorradorId, string VersionBorrador,
        string HuellaEstadoBase);

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    private async Task<List<Relevamiento>> RelevamientosGuardadosAsync()
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.Relevamientos.AsNoTracking().ToListAsync();
    }

    private async Task GuardarDirectamenteAsync(string texto)
    {
        using EopDbContext contexto = CrearContexto();
        contexto.Relevamientos.Add(new Relevamiento { PresupuestoId = _presupuestoId, TextoActual = texto });
        await contexto.SaveChangesAsync();
    }

    private async Task<FabricaConEntraSimulado.Navegador> IniciarSesionAsync(
        FabricaConEntraSimulado fabrica, RolUsuario rol, bool responsable = true)
    {
        using EopDbContext contexto = CrearContexto();
        string objectId = Guid.NewGuid().ToString();
        string correo = $"{Guid.NewGuid():N}@eop.com.uy";
        int usuarioId = await fabrica.GuardarUsuarioAsync(correo, objectId, rol);

        if (responsable)
        {
            await contexto.Presupuestos.Where(p => p.Id == _presupuestoId)
                .ExecuteUpdateAsync(c => c.SetProperty(p => p.ResponsableId, usuarioId));
        }

        var navegador = fabrica.CrearNavegador();
        await navegador.IniciarSesionAsync(new Dictionary<string, object>
        {
            ["sub"] = objectId,
            ["oid"] = objectId,
            ["name"] = "Usuario de prueba",
            ["preferred_username"] = correo
        });
        Assert.True(navegador.TieneSesion);
        return navegador;
    }

    private async Task<string> LeerPaginaAsync(FabricaConEntraSimulado.Navegador navegador) =>
        WebUtility.HtmlDecode(
            await (await navegador.GetAsync($"/ConceptosPresupuesto/Index/{_presupuestoId}"))
                .Content.ReadAsStringAsync());

    // Lo que muestra el panel «Relevamiento», tal como se lee en la pantalla.
    private static string TextoDelPanel(string html) =>
        Regex.Match(html, "aria-label=\"Observaciones del relevamiento\">(.*?)</div>", RegexOptions.Singleline)
            .Groups[1].Value;

    private async Task<EstadoFormulario> LeerEstadoAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        string html = await LeerPaginaAsync(navegador);

        string Valor(string nombre) =>
            Regex.Match(html, $"name=\"{nombre}\"(?: type=\"hidden\")? value=\"([^\"]*)\"").Groups[1].Value;

        return new EstadoFormulario(
            Valor("__RequestVerificationToken"), Valor("esperabaCambiosPendientes"), Valor("borradorId"),
            Valor("versionBorrador"), Valor("huellaEstadoBase"));
    }

    // Quien solo consulta no tiene formularios del presupuesto: tomamos el token del cierre de sesión.
    private async Task<string> LeerTokenDeCierreDeSesionAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        string token = (await LeerEstadoAsync(navegador)).Token;
        Assert.NotEmpty(token);
        return token;
    }

    private async Task<HttpResponseMessage> ActualizarAsync(
        FabricaConEntraSimulado.Navegador navegador, string texto, EstadoFormulario? estadoCapturado = null)
    {
        EstadoFormulario estado = estadoCapturado ?? await LeerEstadoAsync(navegador);

        return await navegador.PostAsync(
            $"/ConceptosPresupuesto/ActualizarRelevamiento/{_presupuestoId}",
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = estado.Token,
                ["esperabaCambiosPendientes"] = estado.EsperabaCambiosPendientes,
                ["borradorId"] = estado.BorradorId,
                ["versionBorrador"] = estado.VersionBorrador,
                ["huellaEstadoBase"] = estado.HuellaEstadoBase,
                ["textoRelevamiento"] = texto
            });
    }

    private async Task GuardarBorradorAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        EstadoFormulario estado = await LeerEstadoAsync(navegador);

        await navegador.PostAsync(
            $"/ConceptosPresupuesto/GuardarBorrador/{_presupuestoId}",
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = estado.Token,
                ["esperabaCambiosPendientes"] = estado.EsperabaCambiosPendientes,
                ["borradorId"] = estado.BorradorId,
                ["versionBorrador"] = estado.VersionBorrador,
                ["huellaEstadoBase"] = estado.HuellaEstadoBase
            });
    }
}
