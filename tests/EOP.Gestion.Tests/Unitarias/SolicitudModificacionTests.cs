using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T22 (US-019, RF-35 y RF-44): qué pasa con un presupuesto después de registrar la Solicitud de
// modificación del cliente. Se exige un PDF nuevo antes de volver a revisión interna, y la
// confirmación económica se repite solo si se guardaron modificaciones económicas.
public class SolicitudModificacionTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 13);
    private static readonly DateTime FechaConfirmacion = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime FechaCargaPdf = new(2026, 12, 12, 13, 0, 0, DateTimeKind.Utc);

    private static Presupuesto CrearPresupuestoEnSolicitudDeModificacion()
    {
        var presupuesto = new Presupuesto
        {
            Id = 1,
            ResponsableId = 10,
            NombreProyecto = "Instalación eléctrica",
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.ParaRevisionInterna
        };

        presupuesto.ConfirmarDatosEconomicos(4000m, 100m, 40m, new DateOnly(2026, 12, 11), FechaConfirmacion);
        presupuesto.AsociarPdfComercial("propuestas-comerciales/prueba.pdf", "Propuesta comercial.pdf", FechaCargaPdf);
        presupuesto.RegistrarEnvio(MedioEnvioPresupuesto.WhatsApp, Hoy, Hoy);
        presupuesto.RegistrarRespuesta(RespuestaClientePresupuesto.SolicitudDeModificacion, null);

        return presupuesto;
    }

    [Fact]
    public void SinPdfActualizado_NoPuedeVolverARevisionInterna()
    {
        Presupuesto presupuesto = CrearPresupuestoEnSolicitudDeModificacion();

        Assert.Equal(
            EstadoEnviarARevisionInterna.SinPdfVigente,
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    [Fact]
    public void ElPdfSeConservaPeroNoEstaVigenteTrasLaSolicitud()
    {
        Presupuesto presupuesto = CrearPresupuestoEnSolicitudDeModificacion();

        Assert.True(presupuesto.TienePdfComercial);
        Assert.True(presupuesto.PdfComercialDesactualizado);
        Assert.False(presupuesto.PdfComercialVigente);
        Assert.Equal("propuestas-comerciales/prueba.pdf", presupuesto.ReferenciaPdfComercial);
    }

    [Fact]
    public void SinModificacionesEconomicas_AlcanzaConCargarUnPdfNuevo()
    {
        Presupuesto presupuesto = CrearPresupuestoEnSolicitudDeModificacion();

        // No se guardó nada económico: la confirmación existente sigue vigente.
        Assert.False(presupuesto.ConfirmacionDesactualizada);

        presupuesto.AsociarPdfComercial("propuestas-comerciales/nuevo.pdf", "Propuesta comercial.pdf", FechaCargaPdf.AddDays(2));

        Assert.True(presupuesto.PdfComercialVigente);
        Assert.Null(ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    [Fact]
    public void ConModificacionesEconomicas_ExigeReconfirmarYCargarUnPdfNuevo()
    {
        Presupuesto presupuesto = CrearPresupuestoEnSolicitudDeModificacion();

        // Guardar cambios en los conceptos: la confirmación y el PDF quedan desactualizados.
        presupuesto.MarcarConfirmacionDesactualizada();
        presupuesto.MarcarPdfComercialDesactualizado();

        Assert.Equal(
            EstadoEnviarARevisionInterna.ConfirmacionDesactualizada,
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));

        // Reconfirmar no devuelve la vigencia al PDF: falta cargar uno actualizado.
        presupuesto.ConfirmarDatosEconomicos(4500m, 112.5m, 40m, new DateOnly(2026, 12, 11), FechaConfirmacion.AddDays(1));

        Assert.Equal(
            EstadoEnviarARevisionInterna.SinPdfVigente,
            ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));

        presupuesto.AsociarPdfComercial("propuestas-comerciales/nuevo.pdf", "Propuesta comercial.pdf", FechaCargaPdf.AddDays(2));

        Assert.Null(ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    [Fact]
    public void VolverARevisionInternaDesdeLaSolicitudCambiaElEstado()
    {
        Presupuesto presupuesto = CrearPresupuestoEnSolicitudDeModificacion();
        presupuesto.AsociarPdfComercial("propuestas-comerciales/nuevo.pdf", "Propuesta comercial.pdf", FechaCargaPdf.AddDays(2));

        presupuesto.PasarARevisionInterna();

        Assert.Equal(EstadoPresupuesto.ParaRevisionInterna, presupuesto.Estado);
    }

    [Fact]
    public void LaSolicitudNoSePuedeRegistrarDosVeces()
    {
        Presupuesto presupuesto = CrearPresupuestoEnSolicitudDeModificacion();

        Assert.Throws<InvalidOperationException>(() =>
            presupuesto.RegistrarRespuesta(RespuestaClientePresupuesto.SolicitudDeModificacion, null));

        Assert.Equal(EstadoPresupuesto.SolicitudDeModificacionDelCliente, presupuesto.Estado);
    }

    [Fact]
    public void ReconfirmarConLosMismosValoresNoReviveElPdfDesactualizadoPorLaSolicitud()
    {
        Presupuesto presupuesto = CrearPresupuestoEnSolicitudDeModificacion();

        presupuesto.ConfirmarDatosEconomicos(4000m, 100m, 40m, new DateOnly(2026, 12, 11), FechaConfirmacion.AddDays(1));

        Assert.True(presupuesto.PdfComercialDesactualizado);
        Assert.False(presupuesto.PdfComercialVigente);
    }
}
