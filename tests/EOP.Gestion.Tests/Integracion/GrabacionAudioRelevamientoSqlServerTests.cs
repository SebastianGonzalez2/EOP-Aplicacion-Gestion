using System.Net;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S6-T02 (US-004, RF-07, RNF-4): el grabador de audio se muestra únicamente cuando el servidor
// autoriza la edición del presupuesto (rol, responsabilidad y estado editable).
public class GrabacionAudioRelevamientoSqlServerTests : IAsyncLifetime
{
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
            Nombre = "Cliente Audio S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente-audio@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var responsable = new Usuario
        {
            NombreCompleto = "Operador Inicial",
            CorreoCorporativo = "inicial-audio@eop.com.uy",
            Rol = RolUsuario.Operador,
            Activo = true
        };
        var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };
        contexto.AddRange(cliente, responsable, tipoProyecto);
        await contexto.SaveChangesAsync();

        var presupuesto = new Presupuesto
        {
            Codigo = "PRES-20261229-AUDIO-0001",
            NumeroCorrelativo = 1,
            NombreProyecto = "Proyecto Audio",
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

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Operador, true)]
    [InlineData(RolUsuario.Supervisor, false)]
    [InlineData(RolUsuario.Administrador, false)]
    public async Task UsuariosAutorizados_EnEstadoEditable_VenElGrabadorConLimiteDe25Mb(
        RolUsuario rol, bool responsable)
    {
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        FabricaConEntraSimulado.Navegador navegador = await IniciarSesionAsync(fabrica, rol, responsable);

        HttpResponseMessage respuesta = await navegador.GetAsync($"/ConceptosPresupuesto/Index/{_presupuestoId}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        string html = await respuesta.Content.ReadAsStringAsync();
        Assert.Contains("id=\"boton-grabar-audio\"", html);
        Assert.Contains("id=\"grabador-audio-relevamiento\"", html);
        Assert.Contains($"data-tamanio-maximo-bytes=\"{ReglasAudioRelevamiento.TamanioMaximoEnBytes}\"", html);
        Assert.Contains("grabacion-audio-relevamiento.js", html);
    }

    [FactConSqlServer]
    public async Task OperadorNoResponsable_NoVeElGrabadorNiCargaElScript()
    {
        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        FabricaConEntraSimulado.Navegador navegador = await IniciarSesionAsync(fabrica, RolUsuario.Operador, responsable: false);

        HttpResponseMessage respuesta = await navegador.GetAsync($"/ConceptosPresupuesto/Index/{_presupuestoId}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        string html = await respuesta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("id=\"boton-grabar-audio\"", html);
        Assert.DoesNotContain("id=\"grabador-audio-relevamiento\"", html);
        Assert.DoesNotContain("grabacion-audio-relevamiento.js", html);
    }

    [FactConSqlServer]
    public async Task PresupuestoNoEditable_NoMuestraElGrabadorNiParaAdministrador()
    {
        using (EopDbContext contexto = CrearContexto())
        {
            Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
            presupuesto.Estado = EstadoPresupuesto.Aprobado;
            await contexto.SaveChangesAsync();
        }

        await using var fabrica = new FabricaConEntraSimulado(_cadenaConexion);
        FabricaConEntraSimulado.Navegador navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador, responsable: false);

        HttpResponseMessage respuesta = await navegador.GetAsync($"/ConceptosPresupuesto/Index/{_presupuestoId}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        string html = await respuesta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("id=\"boton-grabar-audio\"", html);
        Assert.DoesNotContain("id=\"grabador-audio-relevamiento\"", html);
        Assert.DoesNotContain("grabacion-audio-relevamiento.js", html);
    }

    private EopDbContext CrearContexto()
    {
        var opciones = new DbContextOptionsBuilder<EopDbContext>()
            .UseSqlServer(_cadenaConexion)
            .Options;

        return new EopDbContext(opciones);
    }

    private async Task<FabricaConEntraSimulado.Navegador> IniciarSesionAsync(
        FabricaConEntraSimulado fabrica, RolUsuario rol, bool responsable)
    {
        string objectId = Guid.NewGuid().ToString();
        string correo = $"audio-{Guid.NewGuid():N}@eop.com.uy";
        int usuarioId = await fabrica.GuardarUsuarioAsync(correo, objectId, rol);

        if (responsable)
        {
            using EopDbContext contexto = CrearContexto();
            await contexto.Presupuestos
                .Where(p => p.Id == _presupuestoId)
                .ExecuteUpdateAsync(c => c.SetProperty(p => p.ResponsableId, usuarioId));
        }

        FabricaConEntraSimulado.Navegador navegador = fabrica.CrearNavegador();
        await navegador.IniciarSesionAsync(new Dictionary<string, object>
        {
            ["sub"] = objectId,
            ["oid"] = objectId,
            ["name"] = $"Usuario {rol}",
            ["preferred_username"] = correo
        });
        Assert.True(navegador.TieneSesion);

        return navegador;
    }
}
