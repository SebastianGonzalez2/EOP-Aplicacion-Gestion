using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

public class ConsultarPdfComercialPresupuesto
{
    private readonly IRepositorioConceptosPresupuesto _repositorio;

    private readonly Func<IServicioAlmacenamiento> _obtenerAlmacenamiento;

    public ConsultarPdfComercialPresupuesto(
        IRepositorioConceptosPresupuesto repositorio,
        Func<IServicioAlmacenamiento> obtenerAlmacenamiento)
    {
        _repositorio = repositorio;
        _obtenerAlmacenamiento = obtenerAlmacenamiento;
    }

    public async Task<ResultadoConsultarPdfComercial> EjecutarAsync(
        int presupuestoId,
        Usuario usuario,
        CancellationToken cancellationToken = default)
    {
        // Primero comprobamos los permisos del usuario.
        // No alcanza con ocultar los botones en la pantalla.
        if (!PermisosConceptosPresupuesto.PuedeRegistrarEnvio(usuario))
        {
            return new ResultadoConsultarPdfComercial
            {
                Estado = EstadoConsultarPdfComercial.AccesoNoPermitido,
                MensajeError = "No tenés permiso para consultar esta propuesta comercial."
            };
        }

        Presupuesto? presupuesto =
            await _repositorio.ObtenerPresupuestoAsync(
                presupuestoId, cancellationToken);

        if (presupuesto == null)
        {
            return new ResultadoConsultarPdfComercial
            {
                Estado = EstadoConsultarPdfComercial.PresupuestoNoEncontrado,
                MensajeError = "No se encontró el presupuesto."
            };
        }

        // Reutilizamos las mismas reglas que se comprueban
        // al acceder a la pantalla de registro del envío.
        string? motivoDeRechazo =
            ReglasEnvioPresupuesto.ObtenerMotivoDeRechazo(presupuesto);

        if (motivoDeRechazo != null)
        {
            return new ResultadoConsultarPdfComercial
            {
                Estado = EstadoConsultarPdfComercial.CondicionesNoCumplidas,
                MensajeError = motivoDeRechazo
            };
        }

        // Recién después de comprobar todas las condiciones
        // obtenemos el servicio de almacenamiento.
        IServicioAlmacenamiento almacenamiento =
            _obtenerAlmacenamiento();

        // La referencia sale de la base de datos.
        // Nunca recibimos una referencia de Azure desde el navegador.
        ArchivoDescargado? archivo =
            await almacenamiento.ObtenerAsync(
                presupuesto.ReferenciaPdfComercial!,
                cancellationToken);

        if (archivo == null)
        {
            return new ResultadoConsultarPdfComercial
            {
                Estado = EstadoConsultarPdfComercial.ArchivoNoEncontrado,
                MensajeError = "No se encontró el PDF comercial en el almacenamiento."
            };
        }

        return new ResultadoConsultarPdfComercial
        {
            Estado = EstadoConsultarPdfComercial.Disponible,
            Archivo = archivo,
            NombreArchivo = presupuesto.NombrePdfComercial
        };
    }
}