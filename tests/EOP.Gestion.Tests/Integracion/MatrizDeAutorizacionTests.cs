using EOP.Gestion.WebApp.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace EOP.Gestion.Tests.Integracion;

// S1-T30 — La matriz de RF-73, ejecutable, para TODAS las acciones que publica la app. Se lee de los endpoints
// reales y no de una lista de atributos: así cuenta lo que ASP.NET Core aplica de verdad (Controller + acción).
//
// Si agregás una acción, esta prueba falla hasta que la declares acá con sus roles según RF-73. Es a propósito:
// obliga a decidir el permiso de cada operación nueva y hace visible cualquier pantalla pública o
// cualquier ruta para administrar roles o permisos individuales, que US-044 prohíbe.
public class MatrizDeAutorizacionTests(SesionIntegracionTests.FabricaDePrueba fabrica)
    : IClassFixture<SesionIntegracionTests.FabricaDePrueba>
{
    private const string Publica = "pública";
    private const string CualquierRolConSesion = "cualquier rol con sesión";
    private const string SoloAdministrador = "Administrador";
    private const string AdministradorOSupervisor = "Administrador,Supervisor";

    private static readonly Dictionary<string, string> MatrizEsperada = new()
    {
        // Sesión (US-042). Sin [HttpGet]/[HttpPost], Home responde a cualquier verbo.
        ["GET Cuenta/IniciarSesion"] = Publica,
        ["GET Cuenta/SesionCerrada"] = Publica,
        ["GET Cuenta/ErrorInicioSesion"] = Publica,
        ["* Home/Error"] = Publica,
        ["POST Cuenta/CerrarSesion"] = CualquierRolConSesion,
        ["GET Cuenta/AccesoDenegado"] = CualquierRolConSesion,

        // S3-T15: decisión sobre los cambios sin guardar al cerrar sesión (US-003, US-042).
        ["GET Cuenta/CambiosPendientes"] = CualquierRolConSesion,
        ["* Home/Index"] = CualquierRolConSesion,
        ["* Home/Privacy"] = CualquierRolConSesion,

        // RF-73, Clientes: todos consultan y registran.
        ["GET Clientes/Index"] = CualquierRolConSesion,
        ["GET Clientes/Registrar"] = CualquierRolConSesion,
        ["POST Clientes/Registrar"] = CualquierRolConSesion,

        // US-002 y RF-73: Operador, Supervisor y Administrador
        // pueden acceder al formulario y crear presupuestos.
        ["GET Presupuestos/Crear"] = "Administrador,Operador,Supervisor",
        ["POST Presupuestos/Crear"] = "Administrador,Operador,Supervisor",

        // US-001 y RF-73: los tres roles pueden consultar
        // el listado de presupuestos.
        ["GET Presupuestos/Index"] = "Administrador,Operador,Supervisor",

        // US-001 y RF-73: los tres roles pueden acceder
        // al detalle de un presupuesto para consultarlo.
        ["GET Presupuestos/Detalle"] = "Administrador,Operador,Supervisor",

        // US-011, US-003 y RF-73: los tres roles consultan. El alta y el guardado de borrador
        // comprueban además el estado del presupuesto y la responsabilidad si se trata de un Operador.
        ["GET ConceptosPresupuesto/Index"] = "Administrador,Operador,Supervisor",
        ["POST ConceptosPresupuesto/Agregar"] = "Administrador,Operador,Supervisor",

        // S3-T37: editar y eliminar una fila, con las mismas restricciones que el alta.
        ["POST ConceptosPresupuesto/EditarConcepto"] = "Administrador,Operador,Supervisor",
        ["POST ConceptosPresupuesto/EliminarConcepto"] = "Administrador,Operador,Supervisor",
        ["POST ConceptosPresupuesto/GuardarBorrador"] = "Administrador,Operador,Supervisor",

        // S6-T01 (US-004): escribir el relevamiento tiene las mismas restricciones que el alta.
        ["POST ConceptosPresupuesto/ActualizarRelevamiento"] = "Administrador,Operador,Supervisor",

        // S3-T15: el descarte voluntario solo borra el borrador temporal del propio usuario.
        ["POST ConceptosPresupuesto/DescartarCambios"] = "Administrador,Operador,Supervisor",

        // S3-T21 (US-013): los tres roles pueden entrar al resumen; el servidor además exige que
        // el Operador sea el responsable del presupuesto.
        ["GET ConceptosPresupuesto/Resumen"] = "Administrador,Operador,Supervisor",

        // S3-T23 (US-013): confirmar exige además estado editable y, para el Operador, ser el
        // responsable. Documentos lo consultan los mismos usuarios que ven el resumen.
        ["POST ConceptosPresupuesto/ConfirmarDatos"] = "Administrador,Operador,Supervisor",
        ["GET ConceptosPresupuesto/Documentos"] = "Administrador,Operador,Supervisor",

        // S4-T11 (US-014): descargar el Excel es una consulta, con los mismos permisos que Documentos.
        ["GET ConceptosPresupuesto/DescargarExcel"] = "Administrador,Operador,Supervisor",

        // S4-T13 (US-016, RF-44): los tres roles pueden validar la propuesta PDF.
        // El servidor comprueba además el estado, la confirmación económica
        // y que el Operador sea el responsable del presupuesto.
        ["POST ConceptosPresupuesto/ValidarPdf"] = "Administrador,Operador,Supervisor",

        // S4-T16 (US-017, RF-73): los tres roles pueden enviar a revisión interna. El servidor
        // además exige que el Operador sea el Responsable, el estado, los datos confirmados y el PDF vigente.
        ["POST ConceptosPresupuesto/EnviarARevisionInterna"] = "Administrador,Operador,Supervisor",

        // S4-T17 (US-018, RF-33, RF-34, RF-73):
        // Solo Supervisor y Administrador pueden acceder al registro
        // del envío comercial y consultar o descargar el PDF vigente.
        ["GET ConceptosPresupuesto/RegistrarEnvio"] = AdministradorOSupervisor,
        ["GET ConceptosPresupuesto/ConsultarPdfComercial"] = AdministradorOSupervisor,

        // S4-T18 (US-018, RF-33, RF-34 y RF-73):
        // Solo Supervisor y Administrador pueden confirmar
        // el registro del envío comercial al cliente.
        ["POST ConceptosPresupuesto/ConfirmarEnvio"] = AdministradorOSupervisor,

        // S4-T20 (US-019, RF-35 y RF-73):
        // Solo Supervisor y Administrador pueden acceder
        // al registro de la respuesta comercial.
        // La confirmación de la respuesta tiene los mismos permisos.
        ["GET ConceptosPresupuesto/RegistrarRespuesta"] = AdministradorOSupervisor,
        ["POST ConceptosPresupuesto/ConfirmarRespuesta"] = AdministradorOSupervisor,

        // US-007 y RF-73: los tres roles pueden entrar; el servidor además exige estado editable
        // y, para el Operador, ser el responsable del presupuesto.
        ["GET ConceptosPresupuesto/SeleccionarMaterial"] = "Administrador,Operador,Supervisor",
        ["POST ConceptosPresupuesto/AsignarMaterial"] = "Administrador,Operador,Supervisor",
        ["POST ConceptosPresupuesto/CambiarProveedor"] = "Administrador,Operador,Supervisor",
        ["POST ConceptosPresupuesto/ActualizarReferencia"] = "Administrador,Operador,Supervisor",

        // UI-presupuestos: el selector de materiales (listado del catálogo y referencias de un
        // material). Solo leen el catálogo; el servidor además exige poder editar el presupuesto.
        ["GET ConceptosPresupuesto/CatalogoMateriales"] = "Administrador,Operador,Supervisor",
        ["GET ConceptosPresupuesto/ReferenciasMaterial"] = "Administrador,Operador,Supervisor",

        // RF-67 y RF-73: los tres roles pueden consultar materiales.
        // Solamente Supervisor y Administrador pueden registrarlos.
        ["GET Materiales/Index"] = CualquierRolConSesion,
        ["GET Materiales/Registrar"] = AdministradorOSupervisor,
        ["POST Materiales/Registrar"] = AdministradorOSupervisor,
        ["GET Materiales/AgregarProveedor"] = AdministradorOSupervisor,
        ["POST Materiales/AgregarProveedor"] = AdministradorOSupervisor,
        ["GET Materiales/Editar"] = AdministradorOSupervisor,
        ["POST Materiales/Editar"] = AdministradorOSupervisor,

        // US-025 y RF-73: los tres roles consultan el listado de proyectos.
        ["GET Proyectos/Index"] = "Administrador,Operador,Supervisor",

        // US-026 y RF-73: solamente Supervisor y Administrador crean proyectos manualmente.
        ["GET Proyectos/Crear"] = AdministradorOSupervisor,
        ["POST Proyectos/Crear"] = AdministradorOSupervisor,

        // US-027 y RF-73: la creación a partir de un presupuesto es de Supervisor y Administrador.
        ["GET Proyectos/CrearDesdePresupuesto"] = AdministradorOSupervisor,
        ["POST Proyectos/CrearDesdePresupuesto"] = AdministradorOSupervisor,

        // RF-49: buscar y recargar los clientes del mismo formulario.
        ["GET Proyectos/BuscarClientes"] = AdministradorOSupervisor,
        ["POST Proyectos/ActualizarClientes"] = AdministradorOSupervisor,

        // RF-54 y RF-73: los tres roles consultan la ficha de un proyecto.
        ["GET Proyectos/Detalle"] = "Administrador,Operador,Supervisor",

        // S6-T13 (US-029, RF-50 y RF-73):
        // Supervisor y Administrador pueden modificar cualquier proyecto.
        // El Operador solamente puede modificar aquellos de los que es responsable.
        // La responsabilidad se verifica en el servidor.
        ["GET Proyectos/Modificar"] = "Administrador,Operador,Supervisor",
        ["POST Proyectos/Modificar"] = "Administrador,Operador,Supervisor",

        // S5-T11 (US-048): solamente Supervisor y Administrador
        // pueden acceder al registro manual de facturas de venta.
        ["GET FacturasVenta/Registrar"] = AdministradorOSupervisor,
        ["POST FacturasVenta/Registrar"] = AdministradorOSupervisor,

        // S5-T14 (US-068): lo mismo para las facturas de compra.
        ["GET FacturasCompra/Registrar"] = AdministradorOSupervisor,
        ["POST FacturasCompra/Registrar"] = AdministradorOSupervisor,

        // S5-T18 (US-049, RF-73): eliminar una factura es solo para Supervisor y Administrador.
        ["POST EliminacionFacturas/Venta"] = AdministradorOSupervisor,
        ["POST EliminacionFacturas/Compra"] = AdministradorOSupervisor,

        // S5-T21 (US-036, RF-83): los tres roles ven y descargan el PDF de las facturas.
        ["GET PdfFacturas/VerVenta"] = "Administrador,Operador,Supervisor",
        ["GET PdfFacturas/DescargarVenta"] = "Administrador,Operador,Supervisor",
        ["GET PdfFacturas/VerCompra"] = "Administrador,Operador,Supervisor",
        ["GET PdfFacturas/DescargarCompra"] = "Administrador,Operador,Supervisor",

        // US-030: los tres roles llegan a la acción; que el Operador sea el Responsable
        // lo controla el caso de uso (CambiarEstadoProyectoTests).
        ["POST Proyectos/CambiarEstado"] = "Administrador,Operador,Supervisor",

        // US-033: los tres roles llegan a la carga de documentos. Que el Operador sea Responsable
        // o participante del proyecto lo controla el caso de uso (CargaDocumentosTests).
        ["POST Proyectos/CargarDocumento"] = "Administrador,Operador,Supervisor",

        // US-034: los tres roles descargan documentos. Que el usuario esté activo y que el documento sea
        // de ese proyecto lo controla el caso de uso (DescargaDocumentosTests).
        ["GET Proyectos/DescargarDocumento"] = "Administrador,Operador,Supervisor",

        // US-034: la vista previa tiene los mismos permisos que la descarga. Que el formato se pueda ver lo controla
        // el caso de uso (VistaPreviaDocumentosTests).
        ["GET Proyectos/VerDocumento"] = "Administrador,Operador,Supervisor",

        // US-074: los tres roles pueden consultar proveedores.
        ["GET Proveedores/Index"] = "Administrador,Operador,Supervisor",

        // RF-73: solamente Supervisor y Administrador pueden registrar proveedores.
        ["GET Proveedores/Registrar"] = AdministradorOSupervisor,
        ["POST Proveedores/Registrar"] = AdministradorOSupervisor,

        // RF-72 y RF-73, Usuarios: exclusivamente el Administrador.
        ["GET Usuarios/Index"] = SoloAdministrador,
        ["GET Usuarios/Registrar"] = SoloAdministrador,
        ["POST Usuarios/Registrar"] = SoloAdministrador,
        ["POST Usuarios/ModificarRol"] = SoloAdministrador,
        ["POST Usuarios/CambiarEstado"] = SoloAdministrador,
    };

    private List<(string Accion, Endpoint Endpoint, ControllerActionDescriptor Descriptor)> ObtenerAccionesDeLaApp()
    {
        return fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Select(endpoint => (
                Endpoint: endpoint,
                Descriptor: endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()))
            .Where(par =>
                par.Descriptor != null
                && par.Descriptor.ControllerTypeInfo.Assembly == typeof(HomeController).Assembly)
            .Select(par =>
            {
                var verbos = par.Endpoint.Metadata
                    .GetMetadata<IHttpMethodMetadata>()?.HttpMethods;

                string verbo = verbos == null || verbos.Count == 0
                    ? "*"
                    : string.Join(",", verbos.Order());

                return (
                    $"{verbo} {par.Descriptor!.ControllerName}/{par.Descriptor.ActionName}",
                    par.Endpoint,
                    par.Descriptor!);
            })
            .ToList();
    }

    // Autorización efectiva: [AllowAnonymous] gana; sin roles rige la política de respaldo; si Controller y acción
    // piden roles, hay que cumplir todos los atributos, así que quedan los roles comunes a todos ellos.
    private static string CalcularAcceso(Endpoint endpoint)
    {
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() != null)
        {
            return Publica;
        }

        List<string[]> rolesPorAtributo = endpoint.Metadata
            .GetOrderedMetadata<IAuthorizeData>()
            .Where(atributo => !string.IsNullOrWhiteSpace(atributo.Roles))
            .Select(atributo =>
                atributo.Roles!.Split(',', StringSplitOptions.TrimEntries))
            .ToList();

        if (rolesPorAtributo.Count == 0)
        {
            return CualquierRolConSesion;
        }

        return string.Join(
            ",",
            rolesPorAtributo.Aggregate(
                (comunes, roles) => [.. comunes.Intersect(roles)])
                .Order());
    }

    [Fact]
    public void CadaAccionPublicada_TieneExactamenteElAccesoQueDefineLaMatrizDeRf73()
    {
        List<string> real = ObtenerAccionesDeLaApp()
            .Select(accion =>
                $"{accion.Accion} => {CalcularAcceso(accion.Endpoint)}")
            .Order(StringComparer.Ordinal)
            .ToList();

        List<string> esperado = MatrizEsperada
            .Select(fila => $"{fila.Key} => {fila.Value}")
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(esperado, real);
    }

    [Fact]
    public void CadaPostPublicado_ExigeElTokenAntifalsificacion()
    {
        var postsSinProteccion = ObtenerAccionesDeLaApp()
            .Where(accion =>
                accion.Accion.StartsWith("POST ", StringComparison.Ordinal))
            .Where(accion =>
                accion.Descriptor.MethodInfo
                    .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() == null)
            .Select(accion => accion.Accion);

        Assert.Empty(postsSinProteccion);
    }
}