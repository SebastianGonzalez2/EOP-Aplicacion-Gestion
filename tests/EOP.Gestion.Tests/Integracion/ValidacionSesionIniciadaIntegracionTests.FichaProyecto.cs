using System.Net;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Integracion;

// S5-T29: las consultas de un proyecto con la autenticación real (RNF-4, RF-69 y RF-73). Las demás pruebas de
// la ficha usan un esquema simulado, que no pasa por la revisión del usuario en cada pedido.
public partial class ValidacionSesionIniciadaIntegracionTests
{
    private const string NombreProyectoReservado = "Obra reservada";

    private static string[] ConsultasDelProyecto(int id) =>
    [
        $"/Proyectos/Detalle/{id}",
        $"/Proyectos/Detalle/{id}?seccion=Presupuesto",
        $"/Proyectos/Detalle/{id}?seccion=Documentos",
        $"/Proyectos/Detalle/{id}?seccion=FacturasDeVenta",
        $"/Proyectos/Detalle/{id}?seccion=FacturasDeCompra",
        $"/Proyectos/Detalle/{id}?seccion=Participantes",
        $"/Proyectos/DescargarDocumento/{id}?documentoId=1",
        $"/Proyectos/VerDocumento/{id}?documentoId=1",
        $"/PdfFacturas/VerVenta/{id}?facturaId=1",
        $"/PdfFacturas/DescargarVenta/{id}?facturaId=1",
        $"/PdfFacturas/VerCompra/{id}?facturaId=1",
        $"/PdfFacturas/DescargarCompra/{id}?facturaId=1"
    ];

    [Fact]
    public async Task ConsultasDelProyecto_SinSesion_NoEntreganNada()
    {
        using var fabrica = new FabricaConSesionReal();
        int idJuan = await fabrica.GuardarUsuarioAsync(activo: true, entraObjectId: ObjectIdJuan);
        int proyectoId = await GuardarProyectoReservadoAsync(fabrica, idJuan);

        foreach (string ruta in ConsultasDelProyecto(proyectoId))
        {
            var respuesta = await CrearCliente(fabrica).GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
            Assert.DoesNotContain(NombreProyectoReservado, await respuesta.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData(RolUsuario.Operador)]
    [InlineData(RolUsuario.Supervisor)]
    [InlineData(RolUsuario.Administrador)]
    public async Task ConsultasDelProyecto_ConElUsuarioInactivadoDespuesDeEntrar_SeRechazan(RolUsuario rol)
    {
        using var fabrica = new FabricaConSesionReal();
        int idJuan = await fabrica.GuardarUsuarioAsync(activo: true, entraObjectId: ObjectIdJuan, rol: rol);
        int proyectoId = await GuardarProyectoReservadoAsync(fabrica, idJuan);
        string cookieDeSesion = await IniciarSesionYObtenerCookieAsync(fabrica);

        var antes = await PedirConCookieAsync(fabrica, $"/Proyectos/Detalle/{proyectoId}", cookieDeSesion);
        Assert.Equal(HttpStatusCode.OK, antes.StatusCode);
        Assert.Contains(NombreProyectoReservado, await antes.Content.ReadAsStringAsync());

        await fabrica.ModificarUsuarioAsync(idJuan, usuario => usuario.Activo = false);

        // La cookie es la misma en todos: ninguna consulta puede volver a aceptarla.
        foreach (string ruta in ConsultasDelProyecto(proyectoId))
        {
            var respuesta = await PedirConCookieAsync(fabrica, ruta, cookieDeSesion);

            await AssertAccesoRechazadoSinMostrarLaPantallaNiDatosDelUsuarioAsync(respuesta);
            Assert.DoesNotContain(NombreProyectoReservado, await respuesta.Content.ReadAsStringAsync());
        }
    }

    private static async Task<int> GuardarProyectoReservadoAsync(FabricaConSesionReal fabrica, int responsableId)
    {
        using var alcance = fabrica.Services.CreateScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<EopDbContext>();

        var cliente = new Cliente
        {
            Nombre = "Cliente reservado",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        contexto.Add(cliente);
        await contexto.SaveChangesAsync();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261207-RESERVADA-0001",
            NumeroCorrelativo = 1,
            Nombre = NombreProyectoReservado,
            ClienteId = cliente.Id,
            TipoProyectoId = 1,
            ResponsableId = responsableId,
            FechaInicio = new DateOnly(2026, 12, 10),
            FechaEstimadaFinalizacion = new DateOnly(2027, 1, 20),
            FechaCreacion = new DateTime(2026, 12, 7, 15, 0, 0)
        };
        proyecto.IncorporarParticipante(responsableId);
        contexto.Add(proyecto);
        await contexto.SaveChangesAsync();

        return proyecto.Id;
    }
}
