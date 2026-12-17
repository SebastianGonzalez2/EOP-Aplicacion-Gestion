using System.Text.RegularExpressions;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// US-001 (RF-03): en el listado de presupuestos toda la fila abre el presupuesto,
// y las acciones de la fila van apiladas en una columna.
public partial class GuardadoYEdicionNavegadorTests
{
    [FactEnNavegador]
    public async Task Listado_ClicEnCualquierParteDeLaFila_AbreElPresupuesto()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await IrAMenuAsync(pagina, "Presupuestos");

        ILocator fila = FilaDelListado(pagina, CodigoSegundo);
        Assert.Equal("pointer", await fila.EvaluateAsync<string>("fila => getComputedStyle(fila).cursor"));

        // Clic sobre el nombre del proyecto, que no es un enlace: lo resuelve la fila.
        await fila.GetByText("Proyecto Segundo").ClickAsync();

        await Expect(pagina).ToHaveURLAsync(new Regex($"/ConceptosPresupuesto/Index/{_segundo}$"));
        await Expect(pagina.Locator(".breadcrumb [aria-current=page]")).ToHaveTextAsync(CodigoSegundo);
    }

    [FactEnNavegador]
    public async Task Listado_AccionesDeLaFila_EstanApiladasYHacenSuPropiaAccion()
    {
        await PonerEnviadoAsync(_segundo);
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Supervisor);
        await IrAMenuAsync(pagina, "Presupuestos");

        ILocator fila = FilaDelListado(pagina, CodigoSegundo);
        LocatorBoundingBoxResult aprobar = (await fila.GetByRole(AriaRole.Link, new() { Name = "Aprobar" }).BoundingBoxAsync())!;
        LocatorBoundingBoxResult rechazar = (await fila.GetByRole(AriaRole.Link, new() { Name = "Rechazar" }).BoundingBoxAsync())!;
        LocatorBoundingBoxResult solicitud = (await fila.GetByRole(AriaRole.Link, new() { Name = "Solicitud de modificación" }).BoundingBoxAsync())!;

        // Una debajo de la otra, alineadas a la izquierda y del mismo ancho.
        Assert.True(aprobar.Y < rechazar.Y && rechazar.Y < solicitud.Y);
        Assert.Equal(aprobar.X, rechazar.X, 0.5);
        Assert.Equal(aprobar.X, solicitud.X, 0.5);
        Assert.Equal(aprobar.Width, rechazar.Width, 0.5);
        Assert.Equal(aprobar.Width, solicitud.Width, 0.5);

        // Ya no hace falta la flecha para abrir el presupuesto.
        await Expect(fila.Locator(".bi-chevron-right")).ToHaveCountAsync(0);

        // El clic en un botón hace la acción del botón y no abre el presupuesto.
        await fila.GetByRole(AriaRole.Link, new() { Name = "Rechazar" }).ClickAsync();
        await Expect(pagina).ToHaveURLAsync(new Regex($"/ConceptosPresupuesto/RegistrarRespuesta/{_segundo}"));
    }

    private static ILocator FilaDelListado(IPage pagina, string codigo) =>
        pagina.Locator("table tbody tr").Filter(new() { HasText = codigo });

    private async Task PonerEnviadoAsync(int presupuestoId)
    {
        using EopDbContext contexto = CrearContexto();
        Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == presupuestoId);
        presupuesto.Estado = EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente;
        await contexto.SaveChangesAsync();
    }
}
