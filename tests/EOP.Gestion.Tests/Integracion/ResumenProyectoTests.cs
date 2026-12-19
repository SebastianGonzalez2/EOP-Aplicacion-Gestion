using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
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
        // Todavía no hay de dónde contarlos: se avisa y no se muestra ningún número.
        foreach (string nombre in new[] { "documentos", "facturas-venta", "facturas-compra" })
        {
            Assert.Equal("Todavía no disponible", Contador(ficha, nombre));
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
