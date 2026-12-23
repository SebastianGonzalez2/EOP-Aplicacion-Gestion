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
        // La dirección cambia antes de que terminen de llegar los estilos y site.js, que es el que
        // abre la fila. Esperamos a que la página esté cargada para no mirarla ni tocarla antes.
        await pagina.WaitForLoadStateAsync(LoadState.Load);
        await Expect(fila).ToHaveCSSAsync("cursor", "pointer");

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
        // Las letras propias de la app llegan un poquito después que la página, y cuando
        // llegan la tabla reacomoda sus columnas. Por eso esperamos a que estén cargadas
        // y medimos los tres botones de una sola vez, como en una única foto. Si los
        // medimos de a uno, la tabla se puede mover entre medida y medida.
        double[] medidas = await fila.EvaluateAsync<double[]>(
            """
            async fila => {
                await document.fonts.ready;
                return [...fila.querySelectorAll('.acciones-fila a')].flatMap(boton => {
                    const caja = boton.getBoundingClientRect();
                    return [caja.x, caja.y, caja.width];
                });
            }
            """);

        // Tres botones (Aprobar, Rechazar y Solicitud de modificación), con x, y, ancho cada uno.
        Assert.Equal(9, medidas.Length);
        var (aprobar, rechazar, solicitud) = (medidas[0..3], medidas[3..6], medidas[6..9]);

        // Una debajo de la otra, alineadas a la izquierda y del mismo ancho.
        Assert.True(aprobar[1] < rechazar[1] && rechazar[1] < solicitud[1]);
        Assert.Equal(aprobar[0], rechazar[0], 0.5);
        Assert.Equal(aprobar[0], solicitud[0], 0.5);
        Assert.Equal(aprobar[2], rechazar[2], 0.5);
        Assert.Equal(aprobar[2], solicitud[2], 0.5);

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
