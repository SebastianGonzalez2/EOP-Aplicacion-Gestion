using System.Net;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T16 (US-017, RF-02, RF-32, RF-44, RF-73): enviar el presupuesto a revisión interna.
// Se prueba contra SQL Server real, con el almacenamiento simulado de S4-T14.
public partial class ConfirmarDatosSqlServerTests
{
    private static string RutaEnviarARevision(int presupuestoId) =>
        $"/ConceptosPresupuesto/EnviarARevisionInterna/{presupuestoId}";

    private async Task<HttpResponseMessage> EnviarARevisionInternaAsync(
        FabricaConEntraSimulado.Navegador navegador)
    {
        var formulario = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await navegador.ObtenerTokenAntifalsificacionAsync()
        };

        return await navegador.PostAsync(RutaEnviarARevision(_presupuestoId), formulario);
    }

    // Envía a revisión y devuelve la página a la que redirige la aplicación (ya con su mensaje).
    private async Task<string> EnviarARevisionYLeerPaginaAsync(
        FabricaConEntraSimulado.Navegador navegador)
    {
        using HttpResponseMessage respuesta = await EnviarARevisionInternaAsync(navegador);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        return await LeerPaginaAsync(navegador, respuesta.Headers.Location!.ToString());
    }

    private static bool BotonDeRevisionHabilitado(string pagina)
    {
        Match boton = Regex.Match(
            pagina, "<button[^>]*id=\"boton-enviar-revision-interna\"[^>]*>", RegexOptions.Singleline);

        Assert.True(boton.Success, "La pantalla no tiene el botón «Enviar a revisión interna».");

        return !boton.Value.Contains("disabled");
    }

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Administrador, false, EstadoPresupuesto.Borrador)]
    [InlineData(RolUsuario.Supervisor, false, EstadoPresupuesto.Borrador)]
    [InlineData(RolUsuario.Operador, true, EstadoPresupuesto.Borrador)]
    [InlineData(RolUsuario.Administrador, false, EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    [InlineData(RolUsuario.Supervisor, false, EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    [InlineData(RolUsuario.Operador, true, EstadoPresupuesto.SolicitudDeModificacionDelCliente)]
    public async Task EnviarARevision_UsuarioAutorizadoConPdfVigente_PasaAParaRevisionInterna(
        RolUsuario rol, bool esResponsable, EstadoPresupuesto estadoInicial)
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica, rol, esResponsable);

        await CambiarEstadoAsync(estadoInicial);

        string pagina = await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId));

        Assert.True(BotonDeRevisionHabilitado(pagina));

        Presupuesto antes = await LeerPresupuestoAsync(_presupuestoId);
        string conceptosAntes = await FotoDeLosConceptosAsync();
        string catalogoAntes = await FotoDelCatalogoAsync();

        pagina = await EnviarARevisionYLeerPaginaAsync(navegador);

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);

        // Solo cambia el estado: nada se envía al cliente ni se toca el contenido del presupuesto.
        Assert.Equal(EstadoPresupuesto.ParaRevisionInterna, despues.Estado);
        Assert.Equal(
            FotoSinPdfComercial(antes).Replace($"\"Estado\":{(int)estadoInicial}", "\"Estado\":2"),
            FotoSinPdfComercial(despues));
        Assert.Equal(antes.ReferenciaPdfComercial, despues.ReferenciaPdfComercial);
        Assert.True(despues.PdfComercialVigente);
        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
        Assert.Equal(catalogoAntes, await FotoDelCatalogoAsync());

        Assert.Contains(
            "El presupuesto pasó a revisión interna. Todavía no se envió nada al cliente.", pagina);
        Assert.Contains("id=\"estado-revision-interna\"", pagina);
        Assert.DoesNotContain("id=\"formulario-revision-interna\"", pagina);
    }

    [FactConSqlServer]
    public async Task EnviarARevision_OperadorNoResponsable_AccesoDenegadoYSinCambios()
    {
        await using var fabrica = CrearFabricaPdf();

        await IniciarConPdfVigenteAsync(fabrica);

        var operador = await IniciarSesionAsync(fabrica, RolUsuario.Operador);

        string antes = await FotoDelPresupuestoAsync();

        // Acceso directo por URL: no hay botón en la pantalla, pero el servidor también lo rechaza.
        using HttpResponseMessage respuesta = await EnviarARevisionInternaAsync(operador);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(EstadoPresupuesto.Borrador, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    [FactConSqlServer]
    public async Task EnviarARevision_SinPdf_NoSeCompletaYConservaElEstado()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Supervisor);

        await ConfirmarDesdeElResumenAsync(navegador);

        string pagina = await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId));

        Assert.False(BotonDeRevisionHabilitado(pagina));
        Assert.Contains("tiene que haber una propuesta comercial PDF vigente", pagina);

        string antes = await FotoDelPresupuestoAsync();

        // Aunque el botón esté deshabilitado, mandar la solicitud a mano tampoco funciona.
        pagina = await EnviarARevisionYLeerPaginaAsync(navegador);

        Assert.Contains("tiene que haber una propuesta comercial PDF vigente", pagina);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(EstadoPresupuesto.Borrador, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    [FactConSqlServer]
    public async Task EnviarARevision_SinDatosConfirmados_NoSeCompletaYConservaElEstado()
    {
        await using var fabrica = CrearFabricaPdf();

        PublicarCotizacion();

        var navegador = await IniciarSesionAsync(fabrica, RolUsuario.Administrador);

        string antes = await FotoDelPresupuestoAsync();

        string pagina = await EnviarARevisionYLeerPaginaAsync(navegador);

        Assert.Contains("Primero tenés que confirmar los datos del presupuesto.", pagina);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task EnviarARevision_ConPdfDesactualizado_SeRechazaHastaCargarUnoNuevo()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        // Se guardan cambios: la confirmación y el PDF quedan desactualizados.
        await GuardarModificacionTecnicaAsync(navegador);

        string antes = await FotoDelPresupuestoAsync();

        string pagina = await EnviarARevisionYLeerPaginaAsync(navegador);

        Assert.Contains(
            "Confirmá nuevamente los datos del presupuesto antes de enviarlo a revisión interna.", pagina);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());

        // Confirmar de nuevo no alcanza: el PDF sigue siendo el viejo.
        await ConfirmarNuevamenteAsync(navegador);

        Assert.False((await LeerPresupuestoAsync(_presupuestoId)).PdfComercialVigente);

        pagina = await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId));
        Assert.False(BotonDeRevisionHabilitado(pagina));

        antes = await FotoDelPresupuestoAsync();

        pagina = await EnviarARevisionYLeerPaginaAsync(navegador);

        Assert.Contains("tiene que haber una propuesta comercial PDF vigente", pagina);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(EstadoPresupuesto.Borrador, (await LeerPresupuestoAsync(_presupuestoId)).Estado);

        // Con un PDF actualizado, ya se puede enviar.
        await LeerDestinoDelEnvioAsync(navegador, "Nueva.pdf", PdfDePrueba.Crear());

        pagina = await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId));
        Assert.True(BotonDeRevisionHabilitado(pagina));

        pagina = await EnviarARevisionYLeerPaginaAsync(navegador);

        Assert.Contains("El presupuesto pasó a revisión interna.", pagina);
        Assert.Equal(
            EstadoPresupuesto.ParaRevisionInterna, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    [TheoryConSqlServer]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna)]
    [InlineData(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)]
    [InlineData(EstadoPresupuesto.Aprobado)]
    [InlineData(EstadoPresupuesto.Rechazado)]
    [InlineData(EstadoPresupuesto.Vencido)]
    [InlineData(EstadoPresupuesto.Cancelado)]
    public async Task EnviarARevision_EstadoNoPermitido_SeRechazaYConservaElEstado(EstadoPresupuesto estado)
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        await CambiarEstadoAsync(estado);

        string antes = await FotoDelPresupuestoAsync();

        string pagina = await LeerPaginaAsync(navegador, RutaDocumentos(_presupuestoId));

        Assert.DoesNotContain("id=\"formulario-revision-interna\"", pagina);

        pagina = await EnviarARevisionYLeerPaginaAsync(navegador);

        Assert.Contains(
            "Solo se puede enviar a revisión interna un presupuesto en Borrador o en Solicitud de modificación del cliente.",
            pagina);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(estado, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    [FactConSqlServer]
    public async Task EnviarARevision_SinTokenAntifalsificacion_SeRechaza()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        using HttpResponseMessage respuesta = await navegador.PostAsync(
            RutaEnviarARevision(_presupuestoId), new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(EstadoPresupuesto.Borrador, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    [FactConSqlServer]
    public async Task EnviarARevision_CuandoFallaSqlServer_ConservaElEstadoAnterior()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        // Cualquier cambio de estado a Para revisión interna va a fallar en la base.
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.ExecuteSqlRawAsync(
                "ALTER TABLE Presupuestos ADD CONSTRAINT CK_Prueba_SinRevision CHECK (Estado = 1)");
        }

        string antes = await FotoDelPresupuestoAsync();

        string pagina = await EnviarARevisionYLeerPaginaAsync(navegador);

        Assert.Contains("No se pudo enviar el presupuesto a revisión interna por un error inesperado.", pagina);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
        Assert.Equal(EstadoPresupuesto.Borrador, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    // ----- El repositorio vuelve a comprobar todo dentro de la transacción -----

    private async Task<EstadoEnviarARevisionInterna> EnviarDesdeElRepositorioAsync(Usuario usuario)
    {
        using EopDbContext contexto = CrearContexto();

        return await new RepositorioPresupuestos(contexto)
            .EnviarARevisionInternaSiCumpleAsync(_presupuestoId, usuario);
    }

    private async Task<Usuario> LeerUsuarioDeLaSesionAsync(RolUsuario rol)
    {
        // El último usuario creado por IniciarSesionAsync es el de esta sesión.
        using EopDbContext contexto = CrearContexto();

        return await contexto.Usuarios.AsNoTracking()
            .Where(u => u.Rol == rol)
            .OrderByDescending(u => u.Id)
            .FirstAsync();
    }

    [FactConSqlServer]
    public async Task Repositorio_SiElPdfSeDesactualizaAntesDeGuardar_NoCambiaElEstado()
    {
        await using var fabrica = CrearFabricaPdf();

        await IniciarConPdfVigenteAsync(fabrica);

        Usuario administrador = await LeerUsuarioDeLaSesionAsync(RolUsuario.Administrador);

        // Es lo que pasa si otra persona guarda cambios justo después de que el caso de uso leyó el presupuesto.
        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Presupuestos
                .Where(p => p.Id == _presupuestoId)
                .ExecuteUpdateAsync(c => c.SetProperty(p => p.PdfComercialDesactualizado, true));
        }

        string antes = await FotoDelPresupuestoAsync();

        Assert.Equal(
            EstadoEnviarARevisionInterna.SinPdfVigente,
            await EnviarDesdeElRepositorioAsync(administrador));

        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task Repositorio_SiElEstadoCambioAntesDeGuardar_NoCambiaElEstado()
    {
        await using var fabrica = CrearFabricaPdf();

        await IniciarConPdfVigenteAsync(fabrica);

        Usuario administrador = await LeerUsuarioDeLaSesionAsync(RolUsuario.Administrador);

        await CambiarEstadoAsync(EstadoPresupuesto.Cancelado);

        Assert.Equal(
            EstadoEnviarARevisionInterna.EstadoNoPermitido,
            await EnviarDesdeElRepositorioAsync(administrador));

        Assert.Equal(EstadoPresupuesto.Cancelado, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    [FactConSqlServer]
    public async Task Repositorio_SiElUsuarioFueInactivadoAntesDeGuardar_NoCambiaElEstado()
    {
        await using var fabrica = CrearFabricaPdf();

        await IniciarConPdfVigenteAsync(fabrica);

        Usuario administrador = await LeerUsuarioDeLaSesionAsync(RolUsuario.Administrador);

        await fabrica.ModificarUsuarioAsync(administrador.Id, usuario => usuario.Activo = false);

        // Le pasamos el usuario como estaba cuando empezó la solicitud (activo).
        Assert.Equal(
            EstadoEnviarARevisionInterna.AccesoNoPermitido,
            await EnviarDesdeElRepositorioAsync(administrador));

        Assert.Equal(EstadoPresupuesto.Borrador, (await LeerPresupuestoAsync(_presupuestoId)).Estado);
    }

    [FactConSqlServer]
    public async Task Repositorio_ConTodoEnOrden_SoloCambiaElEstado()
    {
        await using var fabrica = CrearFabricaPdf();

        await IniciarConPdfVigenteAsync(fabrica);

        Usuario administrador = await LeerUsuarioDeLaSesionAsync(RolUsuario.Administrador);

        Presupuesto antes = await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(
            EstadoEnviarARevisionInterna.Enviado,
            await EnviarDesdeElRepositorioAsync(administrador));

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(EstadoPresupuesto.ParaRevisionInterna, despues.Estado);
        Assert.Equal(antes.ReferenciaPdfComercial, despues.ReferenciaPdfComercial);
        Assert.Equal(antes.TotalUYUConfirmado, despues.TotalUYUConfirmado);
        Assert.Equal(antes.FechaConfirmacion, despues.FechaConfirmacion);

        // Una segunda solicitud ya no encuentra el presupuesto en un estado de partida.
        Assert.Equal(
            EstadoEnviarARevisionInterna.EstadoNoPermitido,
            await EnviarDesdeElRepositorioAsync(administrador));
    }
}
