using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Infrastructure.Integraciones.DatosUruguay;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EOP.Gestion.Tests.Integracion;

public partial class ConfirmarDatosSqlServerTests
{
    private readonly AlmacenamientoPdfDePrueba _almacenamientoPdf = new();

    // S4-T14: utilizamos SQL Server real de prueba,
    // pero sustituimos Azure por un almacenamiento controlado.
    private FabricaConEntraSimulado CrearFabricaPdf()
    {
        return new FabricaConEntraSimulado(
            _cadenaConexion,
            servicios =>
            {
                servicios.AddHttpClient<ClienteDatosUruguay>()
                    .ConfigurePrimaryHttpMessageHandler(() => _datosUruguay);

                servicios.RemoveAll<IServicioAlmacenamiento>();

                servicios.AddSingleton<IServicioAlmacenamiento>(
                    _almacenamientoPdf);
            });
    }

    [FactConSqlServer]
    public async Task ValidarPdf_OperadorResponsable_GuardaYAsocia()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Operador, esResponsable: true);

        await ConfirmarDesdeElResumenAsync(navegador);

        Presupuesto antes = await LeerPresupuestoAsync(_presupuestoId);

        string conceptosAntes = await FotoDeLosConceptosAsync();
        string catalogoAntes = await FotoDelCatalogoAsync();

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.Contains("id=\"formulario-pdf\"", pagina);

        byte[] pdf = PdfDePrueba.Crear();

        DateTime antesDeCargar = DateTime.UtcNow;

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", pdf);

        DateTime despuesDeCargar = DateTime.UtcNow;

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        pagina = await LeerPaginaAsync(
            navegador, respuesta.Headers.Location!.ToString());

        Assert.Contains(
            "La propuesta comercial se guardó correctamente.",
            pagina);

        Presupuesto guardado =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.True(guardado.TienePdfComercial);

        Assert.Equal(
            _almacenamientoPdf.Referencia,
            guardado.ReferenciaPdfComercial);

        Assert.Equal(
            "Pres. 20261130 - Proyecto Confirmación.pdf",
            guardado.NombrePdfComercial);

        // Comprobamos que el almacenamiento recibió exactamente
        // los mismos bytes que envió el usuario.
        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
        Assert.Equal(pdf, _almacenamientoPdf.ContenidoGuardado);
        Assert.Equal("application/pdf", _almacenamientoPdf.TipoContenido);
        Assert.Equal("propuestas-comerciales", _almacenamientoPdf.Carpeta);

        // El documento aparece en la pantalla, pero no su referencia privada.
        Assert.Contains(guardado.NombrePdfComercial!, pagina);
        Assert.DoesNotContain(_almacenamientoPdf.Referencia, pagina);

        // S4-T15: el PDF queda vigente y se ofrece sustituirlo.
        Assert.False(guardado.PdfComercialDesactualizado);
        Assert.True(guardado.PdfComercialVigente);
        Assert.Contains(">Vigente<", pagina);

        // Decisión de S4-T29 (RF-34): queda anotada la fecha de carga, en UTC.
        Assert.NotNull(guardado.FechaCargaPdfComercial);
        Assert.InRange(guardado.FechaCargaPdfComercial.Value, antesDeCargar, despuesDeCargar);
        Assert.Contains("Sustituir PDF", pagina);

        // El almacenamiento no modifica los datos técnicos ni económicos.
        Assert.Equal(
            FotoSinPdfComercial(antes),
            FotoSinPdfComercial(guardado));

        Assert.Equal(conceptosAntes, await FotoDeLosConceptosAsync());
        Assert.Equal(catalogoAntes, await FotoDelCatalogoAsync());
    }

    [FactConSqlServer]
    public async Task ValidarPdf_ArchivoIncorrecto_SeRechaza()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Supervisor);

        await ConfirmarDesdeElResumenAsync(navegador);

        byte[] archivoIncorrecto = Encoding.UTF8.GetBytes(
            "Este archivo no es un PDF.");

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", archivoIncorrecto);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        string pagina = await LeerPaginaAsync(
            navegador, respuesta.Headers.Location!.ToString());

        Assert.Contains(
            "El archivo seleccionado no tiene un formato PDF válido.",
            pagina);

        await ComprobarQueNoSeGuardoPdfAsync();
    }

    [FactConSqlServer]
    public async Task ValidarPdf_OperadorNoResponsable_AccesoDenegado()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabricaPdf();

        var supervisor = await IniciarSesionAsync(
            fabrica, RolUsuario.Supervisor);

        await ConfirmarDesdeElResumenAsync(supervisor);

        var operador = await IniciarSesionAsync(
            fabrica, RolUsuario.Operador);

        using var respuesta = await EnviarPdfAsync(
            operador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        Assert.Contains(
            "/Cuenta/AccesoDenegado",
            respuesta.Headers.Location!.ToString());

        await ComprobarQueNoSeGuardoPdfAsync();
    }

    [FactConSqlServer]
    public async Task ValidarPdf_PresupuestoAprobado_AccesoDenegado()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Administrador);

        await ConfirmarDesdeElResumenAsync(navegador);

        await CambiarEstadoAsync(EstadoPresupuesto.Aprobado);

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.DoesNotContain("id=\"formulario-pdf\"", pagina);

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        Assert.Contains(
            "/Cuenta/AccesoDenegado",
            respuesta.Headers.Location!.ToString());

        await ComprobarQueNoSeGuardoPdfAsync();
    }

    [FactConSqlServer]
    public async Task ValidarPdf_SinConfirmacion_NoPermiteValidar()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Supervisor);

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        Assert.Equal(
            RutaResumen(_presupuestoId),
            respuesta.Headers.Location!.ToString());

        await ComprobarQueNoSeGuardoPdfAsync();
    }

    [FactConSqlServer]
    public async Task ValidarPdf_ConfirmacionDesactualizada_SeRechaza()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Operador, esResponsable: true);

        await ConfirmarDesdeElResumenAsync(navegador);

        await AgregarTrasladoPendienteAsync(navegador);

        await GuardarBorradorAsync(navegador);

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.DoesNotContain("id=\"formulario-pdf\"", pagina);

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        pagina = await LeerPaginaAsync(
            navegador, respuesta.Headers.Location!.ToString());

        Assert.Contains(
            "Confirmá nuevamente los datos del presupuesto antes de cargar el PDF.",
            pagina);

        await ComprobarQueNoSeGuardoPdfAsync();
    }

    // S4-T14: si Azure no está disponible, no debemos
    // guardar una referencia a un documento inexistente.
    [FactConSqlServer]
    public async Task ValidarPdf_AlmacenamientoNoDisponible_NoAsocia()
    {
        PublicarCotizacion();

        _almacenamientoPdf.DebeFallar = true;

        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Supervisor);

        await ConfirmarDesdeElResumenAsync(navegador);

        string antes = await FotoDelPresupuestoAsync();

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        string pagina = await LeerPaginaAsync(
            navegador, respuesta.Headers.Location!.ToString());

        Assert.Contains(
            "No se pudo guardar el PDF.",
            pagina);

        Assert.Contains("id=\"formulario-pdf\"", pagina);

        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
        Assert.Null(_almacenamientoPdf.ContenidoGuardado);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.Null(presupuesto.ReferenciaPdfComercial);
        Assert.Null(presupuesto.NombrePdfComercial);

        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // ----- S4-T15: sustitución y vigencia -----

    // Confirma los datos y carga un primer PDF, para que cada prueba parta de un presupuesto con
    // propuesta comercial vigente.
    private async Task<FabricaConEntraSimulado.Navegador> IniciarConPdfVigenteAsync(
        FabricaConEntraSimulado fabrica,
        RolUsuario rol = RolUsuario.Administrador,
        bool esResponsable = false)
    {
        PublicarCotizacion();

        var navegador = await IniciarSesionAsync(fabrica, rol, esResponsable);

        await ConfirmarDesdeElResumenAsync(navegador);

        using var respuesta = await EnviarPdfAsync(
            navegador, "Primera.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.True((await LeerPresupuestoAsync(_presupuestoId)).PdfComercialVigente);

        return navegador;
    }

    private async Task<string> LeerDestinoDelEnvioAsync(
        FabricaConEntraSimulado.Navegador navegador,
        string nombreArchivo,
        byte[] bytes)
    {
        using var respuesta = await EnviarPdfAsync(navegador, nombreArchivo, bytes);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        return respuesta.Headers.Location!.ToString();
    }

    [TheoryConSqlServer]
    [InlineData(RolUsuario.Administrador, false)]
    [InlineData(RolUsuario.Supervisor, false)]
    [InlineData(RolUsuario.Operador, true)]
    public async Task Sustituir_UsuarioAutorizado_ReemplazaElPdfAnterior(
        RolUsuario rol, bool esResponsable)
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica, rol, esResponsable);

        Presupuesto primero = await LeerPresupuestoAsync(_presupuestoId);
        string referenciaAnterior = primero.ReferenciaPdfComercial!;

        byte[] pdfNuevo = PdfDePrueba.Crear();

        DateTime antesDeSustituir = DateTime.UtcNow;

        string destino = await LeerDestinoDelEnvioAsync(
            navegador, "Segunda.pdf", pdfNuevo);

        DateTime despuesDeSustituir = DateTime.UtcNow;

        string pagina = await LeerPaginaAsync(navegador, destino);

        Assert.Contains("La propuesta comercial se guardó correctamente.", pagina);

        Presupuesto sustituido = await LeerPresupuestoAsync(_presupuestoId);

        // Un único PDF asociado: la referencia es la nueva y el nombre mantiene la nomenclatura
        // de RF-44, sin sufijos de versión.
        Assert.Equal(2, _almacenamientoPdf.CantidadIntentos);
        Assert.NotEqual(referenciaAnterior, sustituido.ReferenciaPdfComercial);
        Assert.Equal(_almacenamientoPdf.Referencia, sustituido.ReferenciaPdfComercial);
        Assert.Equal(pdfNuevo, _almacenamientoPdf.ContenidoGuardado);
        Assert.Equal(
            "Pres. 20261130 - Proyecto Confirmación.pdf",
            sustituido.NombrePdfComercial);
        Assert.True(sustituido.PdfComercialVigente);

        // La fecha de carga pasa a ser la del PDF nuevo (RF-34).
        Assert.NotNull(sustituido.FechaCargaPdfComercial);
        Assert.InRange(sustituido.FechaCargaPdfComercial.Value, antesDeSustituir, despuesDeSustituir);

        Assert.Equal(
            FotoSinPdfComercial(primero),
            FotoSinPdfComercial(sustituido));
    }

    [FactConSqlServer]
    public async Task Sustituir_CuandoFallaElAlmacenamiento_ConservaElPdfAnterior()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        // Dejamos el PDF desactualizado para comprobar también que un intento fallido no lo
        // hace pasar por vigente.
        await GuardarModificacionTecnicaAsync(navegador);
        await ConfirmarNuevamenteAsync(navegador);

        string antes = await FotoDelPresupuestoAsync();
        Presupuesto anterior = await LeerPresupuestoAsync(_presupuestoId);

        _almacenamientoPdf.DebeFallar = true;

        string destino = await LeerDestinoDelEnvioAsync(
            navegador, "Segunda.pdf", PdfDePrueba.Crear());

        string pagina = await LeerPaginaAsync(navegador, destino);

        Assert.Contains("No se pudo guardar el PDF.", pagina);
        Assert.Contains(anterior.NombrePdfComercial!, pagina);

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(anterior.ReferenciaPdfComercial, despues.ReferenciaPdfComercial);
        Assert.True(despues.PdfComercialDesactualizado);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task Sustituir_CuandoFallaSqlServer_ConservaElPdfAnterior()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        string antes = await FotoDelPresupuestoAsync();
        Presupuesto anterior = await LeerPresupuestoAsync(_presupuestoId);

        // Cualquier cambio de la referencia del PDF va a fallar en la base.
        using (EopDbContext contexto = CrearContexto())
        {
            // El DDL no admite parámetros; la referencia la generó el propio almacenamiento simulado.
#pragma warning disable EF1003
            await contexto.Database.ExecuteSqlRawAsync(
                "ALTER TABLE Presupuestos ADD CONSTRAINT " +
                $"CK_Prueba_MismoPdf CHECK (ReferenciaPdfComercial = '{anterior.ReferenciaPdfComercial}')");
#pragma warning restore EF1003
        }

        string destino = await LeerDestinoDelEnvioAsync(
            navegador, "Segunda.pdf", PdfDePrueba.Crear());

        string pagina = await LeerPaginaAsync(navegador, destino);

        Assert.Contains("No se pudo guardar la propuesta comercial.", pagina);

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(anterior.ReferenciaPdfComercial, despues.ReferenciaPdfComercial);
        Assert.Equal(anterior.NombrePdfComercial, despues.NombrePdfComercial);
        Assert.True(despues.PdfComercialVigente);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task Sustituir_ConArchivoIncorrecto_ConservaElPdfAnterior()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        string antes = await FotoDelPresupuestoAsync();

        string destino = await LeerDestinoDelEnvioAsync(
            navegador, "Segunda.pdf", Encoding.UTF8.GetBytes("No es un PDF."));

        string pagina = await LeerPaginaAsync(navegador, destino);

        Assert.Contains(
            "El archivo seleccionado no tiene un formato PDF válido.", pagina);

        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task Sustituir_OperadorNoResponsable_AccesoDenegadoYConservaElPdf()
    {
        await using var fabrica = CrearFabricaPdf();

        await IniciarConPdfVigenteAsync(fabrica);

        var operador = await IniciarSesionAsync(fabrica, RolUsuario.Operador);

        string antes = await FotoDelPresupuestoAsync();

        string destino = await LeerDestinoDelEnvioAsync(
            operador, "Segunda.pdf", PdfDePrueba.Crear());

        Assert.Contains("/Cuenta/AccesoDenegado", destino);
        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());

        // Tampoco puede consultar Documentos de un presupuesto ajeno.
        HttpResponseMessage consulta = await operador.GetAsync(
            RutaDocumentos(_presupuestoId));

        Assert.Equal(HttpStatusCode.Redirect, consulta.StatusCode);
        Assert.Contains(
            "/Cuenta/AccesoDenegado", consulta.Headers.Location!.ToString());
    }

    [FactConSqlServer]
    public async Task Sustituir_PresupuestoNoEditable_AccesoDenegadoYConservaElPdf()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        await CambiarEstadoAsync(EstadoPresupuesto.Aprobado);

        string antes = await FotoDelPresupuestoAsync();

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.DoesNotContain("id=\"formulario-pdf\"", pagina);

        string destino = await LeerDestinoDelEnvioAsync(
            navegador, "Segunda.pdf", PdfDePrueba.Crear());

        Assert.Contains("/Cuenta/AccesoDenegado", destino);
        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task Sustituir_ConConfirmacionDesactualizada_SeRechazaYConservaElPdf()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        await GuardarModificacionTecnicaAsync(navegador);

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.DoesNotContain("id=\"formulario-pdf\"", pagina);
        Assert.Contains(
            "Confirmá nuevamente los datos del presupuesto antes de sustituir el PDF.",
            pagina);

        string antes = await FotoDelPresupuestoAsync();

        string destino = await LeerDestinoDelEnvioAsync(
            navegador, "Segunda.pdf", PdfDePrueba.Crear());

        pagina = await LeerPaginaAsync(navegador, destino);

        Assert.Contains(
            "Confirmá nuevamente los datos del presupuesto antes de cargar el PDF.",
            pagina);

        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task GuardarModificaciones_DejanElPdfDesactualizadoAunqueNoSeConfirmeDeNuevo()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        Presupuesto antes = await LeerPresupuestoAsync(_presupuestoId);

        await GuardarModificacionTecnicaAsync(navegador);

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);

        // El PDF se conserva, pero ya no es vigente, y la confirmación quedó pendiente.
        Assert.True(despues.PdfComercialDesactualizado);
        Assert.False(despues.PdfComercialVigente);
        Assert.True(despues.ConfirmacionDesactualizada);
        Assert.Equal(antes.ReferenciaPdfComercial, despues.ReferenciaPdfComercial);
        Assert.Equal(antes.NombrePdfComercial, despues.NombrePdfComercial);

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.Contains(">Desactualizado<", pagina);
        Assert.Contains(despues.NombrePdfComercial!, pagina);
        Assert.Contains("Primero confirmá nuevamente los datos económicos", pagina);
    }

    [FactConSqlServer]
    public async Task CambiosTemporalesDescarteYGuardadoSinCambios_NoAlteranLaVigencia()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        string antes = await FotoDelPresupuestoAsync();

        // Cambio temporal sin guardar.
        await AgregarTrasladoPendienteAsync(navegador);

        Assert.True((await LeerPresupuestoAsync(_presupuestoId)).PdfComercialVigente);

        // Descarte de ese cambio.
        string conceptos = await LeerPaginaAsync(
            navegador, $"/ConceptosPresupuesto/Index/{_presupuestoId}");

        using var descarte = await navegador.PostAsync(
            $"/ConceptosPresupuesto/DescartarCambios/{_presupuestoId}",
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = Regex.Match(
                    conceptos, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value,
                ["borradorId"] = Regex.Match(
                    conceptos, "name=\"borradorId\" value=\"([^\"]*)\"").Groups[1].Value,
                ["versionBorrador"] = Regex.Match(
                    conceptos, "name=\"versionBorrador\" value=\"([^\"]*)\"").Groups[1].Value
            });

        Assert.Equal(HttpStatusCode.Redirect, descarte.StatusCode);

        // Guardado sin modificaciones.
        await GuardarBorradorAsync(navegador);

        Presupuesto despues = await LeerPresupuestoAsync(_presupuestoId);

        Assert.True(despues.PdfComercialVigente);
        Assert.False(despues.ConfirmacionDesactualizada);
        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    [FactConSqlServer]
    public async Task PublicarOtraCotizacion_NoInvalidaElPdf()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        PublicarNuevaCotizacion(fabrica, 45m);

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.Contains(">Vigente<", pagina);
        Assert.True((await LeerPresupuestoAsync(_presupuestoId)).PdfComercialVigente);
    }

    [FactConSqlServer]
    public async Task ConfirmarNuevamente_NoRecuperaLaVigenciaYLaNuevaCargaSi()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        await GuardarModificacionTecnicaAsync(navegador);
        await ConfirmarNuevamenteAsync(navegador);

        Presupuesto reconfirmado = await LeerPresupuestoAsync(_presupuestoId);

        // Los datos económicos están al día, pero el PDF sigue desactualizado.
        Assert.False(reconfirmado.ConfirmacionDesactualizada);
        Assert.True(reconfirmado.PdfComercialDesactualizado);
        Assert.False(reconfirmado.PdfComercialVigente);

        string pagina = await LeerPaginaAsync(
            navegador, RutaDocumentos(_presupuestoId));

        Assert.Contains(">Desactualizado<", pagina);
        Assert.Contains("Cargá un PDF actualizado", pagina);
        Assert.Contains("Sustituir PDF", pagina);

        string destino = await LeerDestinoDelEnvioAsync(
            navegador, "Actualizada.pdf", PdfDePrueba.Crear());

        pagina = await LeerPaginaAsync(navegador, destino);

        Presupuesto actualizado = await LeerPresupuestoAsync(_presupuestoId);

        Assert.True(actualizado.PdfComercialVigente);
        Assert.NotEqual(reconfirmado.ReferenciaPdfComercial, actualizado.ReferenciaPdfComercial);
        Assert.Contains(">Vigente<", pagina);
        Assert.DoesNotContain("aviso-pdf-desactualizado", pagina);
    }

    [FactConSqlServer]
    public async Task ConfirmarNuevamenteConOtraCotizacion_DejaElPdfDesactualizado()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        PublicarNuevaCotizacion(fabrica, 45m);

        // Se vuelve a confirmar sin haber guardado cambios, pero con la cotización nueva.
        await ConfirmarNuevamenteAsync(navegador);

        Presupuesto presupuesto = await LeerPresupuestoAsync(_presupuestoId);

        Assert.Equal(45m, presupuesto.CotizacionConfirmada);
        Assert.True(presupuesto.PdfComercialDesactualizado);
        Assert.False(presupuesto.PdfComercialVigente);
    }

    [FactConSqlServer]
    public async Task ConfirmarNuevamenteConLosMismosValores_NoAlteraLaVigencia()
    {
        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarConPdfVigenteAsync(fabrica);

        await ConfirmarNuevamenteAsync(navegador);

        Assert.True((await LeerPresupuestoAsync(_presupuestoId)).PdfComercialVigente);
    }

    // Agrega un concepto y guarda el borrador: es una modificación técnica y económica guardada.
    private async Task GuardarModificacionTecnicaAsync(
        FabricaConEntraSimulado.Navegador navegador)
    {
        await AgregarTrasladoPendienteAsync(navegador);
        await GuardarBorradorAsync(navegador);
    }

    private async Task ConfirmarNuevamenteAsync(
        FabricaConEntraSimulado.Navegador navegador)
    {
        Dictionary<string, string> formulario =
            await LeerFormularioDeConfirmacionAsync(navegador, _presupuestoId);

        string destino = await ConfirmarAsync(navegador, _presupuestoId, formulario);

        Assert.Equal(RutaDocumentos(_presupuestoId), destino);
    }

    // Si Azure completa la subida pero SQL Server falla,
    // el presupuesto no debe quedar asociado parcialmente.
    [FactConSqlServer]
    public async Task ValidarPdf_FallaSqlServer_NoAsocia()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Supervisor);

        await ConfirmarDesdeElResumenAsync(navegador);

        using (EopDbContext contexto = CrearContexto())
        {
            await contexto.Database.ExecuteSqlRawAsync(
                "ALTER TABLE Presupuestos ADD CONSTRAINT " +
                "CK_Prueba_SinPdf CHECK (ReferenciaPdfComercial IS NULL)");
        }

        string antes = await FotoDelPresupuestoAsync();

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        string pagina = await LeerPaginaAsync(
            navegador, respuesta.Headers.Location!.ToString());

        Assert.Contains(
            "No se pudo guardar la propuesta comercial.",
            pagina);

        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
        Assert.NotNull(_almacenamientoPdf.ContenidoGuardado);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.Null(presupuesto.ReferenciaPdfComercial);
        Assert.Null(presupuesto.NombrePdfComercial);

        Assert.Equal(antes, await FotoDelPresupuestoAsync());
    }

    // Simulamos que el presupuesto cambia mientras
    // el archivo está siendo guardado en Azure.
    [FactConSqlServer]
    public async Task ValidarPdf_CambiaConfirmacionDuranteSubida_NoAsocia()
    {
        PublicarCotizacion();

        await using var fabrica = CrearFabricaPdf();

        var navegador = await IniciarSesionAsync(
            fabrica, RolUsuario.Supervisor);

        await ConfirmarDesdeElResumenAsync(navegador);

        _almacenamientoPdf.DespuesDeGuardar = async () =>
        {
            using EopDbContext contexto = CrearContexto();

            Presupuesto presupuesto =
                await contexto.Presupuestos.SingleAsync(
                    p => p.Id == _presupuestoId);

            presupuesto.MarcarConfirmacionDesactualizada();

            await contexto.SaveChangesAsync();
        };

        using var respuesta = await EnviarPdfAsync(
            navegador, "Propuesta.pdf", PdfDePrueba.Crear());

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        string pagina = await LeerPaginaAsync(
            navegador, respuesta.Headers.Location!.ToString());

        Assert.Contains(
            "No se pudo asociar el PDF porque cambiaron las condiciones",
            pagina);

        Presupuesto guardado =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.True(guardado.ConfirmacionDesactualizada);
        Assert.Null(guardado.ReferenciaPdfComercial);
        Assert.Null(guardado.NombrePdfComercial);

        Assert.Equal(1, _almacenamientoPdf.CantidadIntentos);
    }

    // Comprobamos que una solicitud rechazada
    // no haya llegado al servicio de almacenamiento.
    private async Task ComprobarQueNoSeGuardoPdfAsync()
    {
        Assert.Equal(0, _almacenamientoPdf.CantidadIntentos);

        Presupuesto presupuesto =
            await LeerPresupuestoAsync(_presupuestoId);

        Assert.False(presupuesto.TienePdfComercial);
        Assert.Null(presupuesto.ReferenciaPdfComercial);
        Assert.Null(presupuesto.NombrePdfComercial);
    }

    // Comparamos los datos del presupuesto antes y después,
    // excluyendo las propiedades del PDF que deben cambiar.
    private static string FotoSinPdfComercial(Presupuesto presupuesto)
    {
        return JsonSerializer.Serialize(new
        {
            presupuesto.Id,
            presupuesto.Codigo,
            presupuesto.NumeroCorrelativo,
            presupuesto.NombreProyecto,
            presupuesto.ClienteId,
            presupuesto.TipoProyectoId,
            presupuesto.PlazoVigenciaDias,
            presupuesto.ResponsableId,
            presupuesto.Estado,
            presupuesto.FechaCreacion,
            presupuesto.TotalUYUConfirmado,
            presupuesto.TotalUSDConfirmado,
            presupuesto.CotizacionConfirmada,
            presupuesto.FechaCotizacionConfirmada,
            presupuesto.FechaConfirmacion,
            presupuesto.ConfirmacionDesactualizada,
            presupuesto.PdfComercialDesactualizado
        });
    }

    private async Task<HttpResponseMessage> EnviarPdfAsync(
        FabricaConEntraSimulado.Navegador navegador,
        string nombreArchivo,
        byte[] bytes)
    {
        string token =
            await navegador.ObtenerTokenAntifalsificacionAsync();

        using var formulario = new MultipartFormDataContent();

        formulario.Add(
            new StringContent(token),
            "__RequestVerificationToken");

        var archivo = new ByteArrayContent(bytes);

        archivo.Headers.ContentType =
            new System.Net.Http.Headers.MediaTypeHeaderValue(
                "application/pdf");

        formulario.Add(archivo, "archivoPdf", nombreArchivo);

        using var solicitud = new HttpRequestMessage(
            HttpMethod.Post,
            $"/ConceptosPresupuesto/ValidarPdf/{_presupuestoId}");

        solicitud.Content = formulario;

        return await navegador.EnviarAsync(solicitud);
    }

    // Este servicio simula Azure Blob Storage.
    // Nos permite comprobar qué archivo se intentó guardar
    // y simular errores sin depender de una conexión externa.
    private sealed class AlmacenamientoPdfDePrueba
        : IServicioAlmacenamiento
    {
        // S4-T15: como el almacenamiento real, cada guardado genera una referencia nueva.
        // Esta propiedad devuelve la del último guardado.
        public string Referencia =>
            $"propuestas-comerciales/{CantidadIntentos:x32}.pdf";

        public int CantidadIntentos { get; private set; }

        public byte[]? ContenidoGuardado { get; private set; }

        public string? TipoContenido { get; private set; }

        public string? Carpeta { get; private set; }

        public bool DebeFallar { get; set; }

        public Func<Task>? DespuesDeGuardar { get; set; }

        // S4-T32: lo guardado queda disponible por su referencia para las pruebas de consulta.
        public Dictionary<string, byte[]> Archivos { get; } = new();

        public int CantidadLecturas { get; private set; }

        public bool DebeFallarAlLeer { get; set; }

        public async Task<string> GuardarAsync(
            ArchivoParaGuardar archivo,
            CancellationToken cancellationToken = default)
        {
            CantidadIntentos++;

            if (DebeFallar)
            {
                throw new AlmacenamientoNoDisponibleException(
                    "Error simulado de almacenamiento.",
                    null);
            }

            using var memoria = new MemoryStream();

            await archivo.Contenido.CopyToAsync(
                memoria, cancellationToken);

            ContenidoGuardado = memoria.ToArray();
            TipoContenido = archivo.TipoContenido;
            Carpeta = archivo.Carpeta;
            Archivos[Referencia] = ContenidoGuardado;

            if (DespuesDeGuardar != null)
            {
                await DespuesDeGuardar();
            }

            return Referencia;
        }

        public Task<ArchivoDescargado?> ObtenerAsync(
            string referencia,
            CancellationToken cancellationToken = default)
        {
            CantidadLecturas++;

            if (DebeFallarAlLeer)
            {
                throw new AlmacenamientoNoDisponibleException(
                    "Error simulado de almacenamiento.",
                    null);
            }

            ArchivoDescargado? archivo = Archivos.TryGetValue(referencia, out byte[]? bytes)
                ? new ArchivoDescargado(new MemoryStream(bytes), "application/pdf")
                : null;

            return Task.FromResult(archivo);
        }

        public Task EliminarNoRegistradoAsync(string referencia, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}