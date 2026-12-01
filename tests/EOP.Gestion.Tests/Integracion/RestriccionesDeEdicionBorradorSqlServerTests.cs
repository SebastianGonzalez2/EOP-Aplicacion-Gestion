using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S3-T27 (US-003, RF-005, RF-073): el estado, el rol y la responsabilidad se vuelven a comprobar en el
// servidor al guardar. Cada prueba arma un cambio pendiente cuando la edición estaba permitida, cambia
// la condición en la base y envía los formularios de la pantalla que quedó abierta.
public class RestriccionesDeEdicionBorradorSqlServerTests : IAsyncLifetime
{
    private const string ConceptoPendiente = "Pendiente antes del cambio";

    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private int _presupuestoId;
    private int _otroResponsableId;

    public async Task InitializeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync();

        var otroResponsable = new Usuario
        {
            NombreCompleto = "Otro responsable",
            CorreoCorporativo = "otro-responsable@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        var cliente = new Cliente
        {
            Nombre = "Cliente Permisos S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };
        contexto.AddRange(otroResponsable, cliente, tipoProyecto);
        await contexto.SaveChangesAsync();

        var presupuesto = new Presupuesto
        {
            Codigo = "PRES-20261130-PERMISOS-0001",
            NumeroCorrelativo = 1,
            NombreProyecto = "Proyecto Permisos",
            ClienteId = cliente.Id,
            TipoProyectoId = tipoProyecto.Id,
            ResponsableId = otroResponsable.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.Borrador,
            FechaCreacion = new DateTime(2026, 11, 30, 12, 0, 0)
        };
        contexto.Presupuestos.Add(presupuesto);
        await contexto.SaveChangesAsync();

        _presupuestoId = presupuesto.Id;
        _otroResponsableId = otroResponsable.Id;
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

    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public async Task EstadoNoEditable_RechazaAgregarYGuardarYQuedaSoloEnConsulta(EstadoPresupuesto estado)
    {
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var (navegador, _) = await IniciarSesionConCambioPendienteAsync(fabrica, RolUsuario.Administrador);
        string pantalla = await LeerPantallaAsync(navegador);

        await ModificarPresupuestoAsync(p => p.Estado = estado);

        AssertDenegado(await GuardarAsync(navegador, pantalla));
        AssertDenegado(await AgregarAsync(navegador, pantalla, "No debe entrar"));

        string consulta = await LeerPantallaAsync(navegador);
        Assert.Contains("no podés modificarlo", consulta);
        Assert.DoesNotContain("formulario-guardar-borrador", consulta);
        Assert.DoesNotContain("confirmarDescartarCambios", consulta);
        Assert.DoesNotContain("data-indicador-cambios-sin-guardar", consulta);
        Assert.DoesNotContain(ConceptoPendiente, consulta);

        await AssertNadaGuardadoAsync(estado);
    }

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, "pierde la responsabilidad")]
    [InlineData(RolUsuario.Supervisor, "pasa a Operador no Responsable")]
    [InlineData(RolUsuario.Administrador, "queda inactivo")]
    public async Task CambioDePermisosConElPresupuestoAbierto_NoPermiteGuardar(RolUsuario rolInicial, string cambio)
    {
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        var (navegador, usuarioId) = await IniciarSesionConCambioPendienteAsync(fabrica, rolInicial);
        string pantalla = await LeerPantallaAsync(navegador);

        if (cambio == "pierde la responsabilidad")
        {
            await ModificarPresupuestoAsync(p => p.ResponsableId = _otroResponsableId);
        }
        else if (cambio == "pasa a Operador no Responsable")
        {
            await fabrica.ModificarUsuarioAsync(usuarioId, u => u.Rol = RolUsuario.Operador);
        }
        else
        {
            await fabrica.ModificarUsuarioAsync(usuarioId, u => u.Activo = false);
        }

        HttpResponseMessage respuesta = await GuardarAsync(navegador, pantalla);

        // Un usuario inactivo pierde la sesión y vuelve a Microsoft; uno sin permiso va a "acceso denegado".
        if (cambio == "queda inactivo")
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.StartsWith(fabrica.Entra.BaseDelTenant, respuesta.Headers.Location!.ToString());
            Assert.False(navegador.TieneSesion);
        }
        else
        {
            AssertDenegado(respuesta);
        }

        await AssertNadaGuardadoAsync(EstadoPresupuesto.Borrador);
    }

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    private async Task<(FabricaConEntraSimulado.Navegador Navegador, int UsuarioId)> IniciarSesionConCambioPendienteAsync(
        FabricaConEntraSimulado fabrica, RolUsuario rol)
    {
        string objectId = Guid.NewGuid().ToString();
        string correo = $"{Guid.NewGuid():N}@eop.com.uy";
        int usuarioId = await fabrica.GuardarUsuarioAsync(correo, objectId, rol);

        // Solo el Operador necesita ser Responsable para editar (RF-073).
        if (rol == RolUsuario.Operador)
        {
            await ModificarPresupuestoAsync(p => p.ResponsableId = usuarioId);
        }

        var navegador = fabrica.CrearNavegador();
        await navegador.IniciarSesionAsync(new Dictionary<string, object>
        {
            ["sub"] = objectId,
            ["oid"] = objectId,
            ["name"] = "Usuario de prueba",
            ["preferred_username"] = correo
        });

        HttpResponseMessage alta = await AgregarAsync(navegador, await LeerPantallaAsync(navegador), ConceptoPendiente);
        Assert.Equal(HttpStatusCode.Redirect, alta.StatusCode);
        Assert.Contains(ConceptoPendiente, await LeerPantallaAsync(navegador));

        return (navegador, usuarioId);
    }

    private async Task ModificarPresupuestoAsync(Action<Presupuesto> cambio)
    {
        using EopDbContext contexto = CrearContexto();
        cambio(await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId));
        await contexto.SaveChangesAsync();
    }

    private async Task<string> LeerPantallaAsync(FabricaConEntraSimulado.Navegador navegador)
    {
        HttpResponseMessage respuesta = await navegador.GetAsync($"/ConceptosPresupuesto/Index/{_presupuestoId}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static Dictionary<string, string> CamposOcultos(string pantalla)
    {
        string Valor(string nombre) => Regex.Match(pantalla, $"name=\"{nombre}\" value=\"([^\"]*)\"").Groups[1].Value;

        return new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] =
                Regex.Match(pantalla, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value,
            ["esperabaCambiosPendientes"] = Valor("esperabaCambiosPendientes"),
            ["borradorId"] = Valor("borradorId"),
            ["versionBorrador"] = Valor("versionBorrador"),
            ["huellaEstadoBase"] = Valor("huellaEstadoBase")
        };
    }

    private Task<HttpResponseMessage> GuardarAsync(FabricaConEntraSimulado.Navegador navegador, string pantalla) =>
        navegador.PostAsync($"/ConceptosPresupuesto/GuardarBorrador/{_presupuestoId}", CamposOcultos(pantalla));

    private Task<HttpResponseMessage> AgregarAsync(FabricaConEntraSimulado.Navegador navegador, string pantalla, string descripcion) =>
        navegador.PostAsync(
            $"/ConceptosPresupuesto/Agregar/{_presupuestoId}",
            new Dictionary<string, string>(CamposOcultos(pantalla))
            {
                ["Entrada.TipoId"] = TipoConcepto.ManoDeObraId.ToString(),
                ["Entrada.Descripcion"] = descripcion,
                ["Entrada.Importe"] = "1500",
                ["Entrada.Moneda"] = "UYU"
            });

    private static void AssertDenegado(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
    }

    private async Task AssertNadaGuardadoAsync(EstadoPresupuesto estadoEsperado)
    {
        using EopDbContext contexto = CrearContexto();
        Assert.Empty(await contexto.ConceptosPresupuesto.ToListAsync());
        Assert.Equal(estadoEsperado, (await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId)).Estado);
    }
}
