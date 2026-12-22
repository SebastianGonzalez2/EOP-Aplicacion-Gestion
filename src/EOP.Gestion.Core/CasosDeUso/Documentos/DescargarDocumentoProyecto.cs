using EOP.Gestion.Core.CasosDeUso.Usuarios;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Documentos;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Documentos;
using EOP.Gestion.Core.ServiciosDominio.Documentos;

namespace EOP.Gestion.Core.CasosDeUso.Documentos
{
    // US-034 (RF-60): trae el archivo de un documento del proyecto, ya sea para descargarlo o para verlo en
    // el navegador (vista previa). Los dos caminos pasan por el mismo permiso y la misma lectura del
    // almacenamiento privado: lo único que cambia es que la vista previa solo acepta PDF, JPG/JPEG y PNG.
    public class DescargarDocumentoProyecto
    {
        private readonly VerificarUsuarioHabilitado _verificarUsuarioHabilitado;
        private readonly IRepositorioDocumentos _repositorioDocumentos;
        private readonly Func<IServicioAlmacenamiento> _obtenerAlmacenamiento;

        // El almacenamiento llega como una función por lo mismo que en GuardarDocumentoProyecto: si está
        // mal configurado, falla la descarga y no toda la sección Proyectos (RNF-13).
        public DescargarDocumentoProyecto(
            VerificarUsuarioHabilitado verificarUsuarioHabilitado,
            IRepositorioDocumentos repositorioDocumentos,
            Func<IServicioAlmacenamiento> obtenerAlmacenamiento)
        {
            _verificarUsuarioHabilitado = verificarUsuarioHabilitado;
            _repositorioDocumentos = repositorioDocumentos;
            _obtenerAlmacenamiento = obtenerAlmacenamiento;
        }

        // Descarga: sirve para cualquier formato admitido.
        public Task<ResultadoDescargarDocumento> EjecutarAsync(
            int proyectoId,
            int documentoId,
            string? entraObjectId,
            CancellationToken cancellationToken = default)
        {
            return ObtenerArchivoAsync(proyectoId, documentoId, entraObjectId, paraVistaPrevia: false, cancellationToken);
        }

        // Vista previa (S5-T09): solo para los formatos que el navegador puede mostrar.
        public Task<ResultadoDescargarDocumento> EjecutarVistaPreviaAsync(
            int proyectoId,
            int documentoId,
            string? entraObjectId,
            CancellationToken cancellationToken = default)
        {
            return ObtenerArchivoAsync(proyectoId, documentoId, entraObjectId, paraVistaPrevia: true, cancellationToken);
        }

        private async Task<ResultadoDescargarDocumento> ObtenerArchivoAsync(
            int proyectoId,
            int documentoId,
            string? entraObjectId,
            bool paraVistaPrevia,
            CancellationToken cancellationToken)
        {
            // 1. RNF-4: primero el permiso. RF-73 deja descargar a los tres roles en cualquier proyecto que
            // puedan consultar, así que alcanza con ser un usuario activo de EOP. No pedimos participar en
            // el proyecto: eso solo hace falta para subir documentos.
            Usuario? usuario = await _verificarUsuarioHabilitado.ObtenerUsuarioHabilitadoAsync(
                entraObjectId, cancellationToken);

            if (usuario == null)
            {
                return new ResultadoDescargarDocumento { Estado = EstadoDescargarDocumento.SinAutorizacion };
            }

            // 2. Buscamos el documento dentro de ese proyecto. Del navegador solo vienen los dos números:
            // la referencia al archivo la sacamos nosotros de la base.
            DocumentoProyecto? documento = await _repositorioDocumentos.ObtenerDelProyectoAsync(
                proyectoId, documentoId, cancellationToken);

            if (documento == null)
            {
                return new ResultadoDescargarDocumento { Estado = EstadoDescargarDocumento.DocumentoNoEncontrado };
            }

            // 3. Para la vista previa, el formato tiene que ser uno que se pueda mostrar. Lo comprobamos acá, con
            // el nombre que tenemos en la base, y no solo en la pantalla: alguien podría pedir la dirección a mano.
            // Si no se puede ver, ni siquiera tocamos el almacenamiento.
            if (paraVistaPrevia && !VistaPreviaDocumento.SePuedePrevisualizar(documento.NombreArchivo))
            {
                return new ResultadoDescargarDocumento { Estado = EstadoDescargarDocumento.FormatoSinVistaPrevia };
            }

            // 4. Recién ahora pedimos el archivo.
            ArchivoDescargado? archivo;

            try
            {
                IServicioAlmacenamiento almacenamiento = _obtenerAlmacenamiento();
                archivo = await almacenamiento.ObtenerAsync(documento.ReferenciaArchivo, cancellationToken);
            }
            catch (Exception falla) when (falla is AlmacenamientoNoDisponibleException || falla is InvalidOperationException)
            {
                // InvalidOperationException es la que avisa que falta configurar el almacenamiento.
                return new ResultadoDescargarDocumento
                {
                    Estado = EstadoDescargarDocumento.AlmacenamientoNoDisponible,
                    TipoDeFalla = falla.GetType().Name
                };
            }

            if (archivo == null)
            {
                return new ResultadoDescargarDocumento { Estado = EstadoDescargarDocumento.ArchivoNoEncontrado };
            }

            ResultadoDescargarDocumento resultado = new ResultadoDescargarDocumento
            {
                Estado = EstadoDescargarDocumento.Disponible,
                Archivo = archivo,
                NombreArchivo = documento.NombreArchivo
            };

            if (paraVistaPrevia)
            {
                resultado.TipoContenidoVistaPrevia = VistaPreviaDocumento.ObtenerTipoContenido(documento.NombreArchivo);
            }

            return resultado;
        }
    }
}
