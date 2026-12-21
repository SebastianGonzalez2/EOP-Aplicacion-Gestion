using EOP.Gestion.Core.CasosDeUso.Proyectos;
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
    // US-033 (RF-59): guarda un archivo en el almacenamiento privado y lo asocia al proyecto y al
    // tipo de documento elegido.
    public class GuardarDocumentoProyecto
    {
        // Carpeta del almacenamiento donde van los documentos de los proyectos.
        public const string Carpeta = "documentos-proyecto";

        private readonly AutorizarCargaDocumento _autorizarCargaDocumento;
        private readonly IRepositorioDocumentos _repositorioDocumentos;
        private readonly Func<IServicioAlmacenamiento> _obtenerAlmacenamiento;
        private readonly TimeProvider _reloj;

        // El almacenamiento llega como una función para pedirlo recién cuando hace falta: si está mal
        // configurado, falla la carga y no toda la sección Proyectos (RNF-13).
        public GuardarDocumentoProyecto(
            AutorizarCargaDocumento autorizarCargaDocumento,
            IRepositorioDocumentos repositorioDocumentos,
            Func<IServicioAlmacenamiento> obtenerAlmacenamiento,
            TimeProvider reloj)
        {
            _autorizarCargaDocumento = autorizarCargaDocumento;
            _repositorioDocumentos = repositorioDocumentos;
            _obtenerAlmacenamiento = obtenerAlmacenamiento;
            _reloj = reloj;
        }

        public async Task<ResultadoGuardarDocumento> EjecutarAsync(
            int proyectoId,
            string? entraObjectId,
            int? tipoDocumentoId,
            string? nombreArchivo,
            Stream? contenido,
            CancellationToken cancellationToken = default)
        {
            // 1. RNF-4: primero el permiso. Sin él no miramos nada más.
            Usuario? usuario = await _autorizarCargaDocumento.ObtenerUsuarioAutorizadoAsync(
                proyectoId, entraObjectId, cancellationToken);

            if (usuario == null)
            {
                return new ResultadoGuardarDocumento { Estado = EstadoGuardarDocumento.SinAutorizacion };
            }

            // 2. RNF-10: validamos los dos datos juntos, así el usuario ve todo lo que tiene que corregir.
            string nombreSinCarpetas = QuitarCarpetas(nombreArchivo);
            string? errorTipoDocumento = await ObtenerErrorDelTipoAsync(tipoDocumentoId, cancellationToken);
            string? errorArchivo = ObtenerErrorDelArchivo(nombreSinCarpetas, contenido);

            if (errorTipoDocumento != null || errorArchivo != null)
            {
                return new ResultadoGuardarDocumento
                {
                    Estado = EstadoGuardarDocumento.DatosInvalidos,
                    ErrorTipoDocumento = errorTipoDocumento,
                    ErrorArchivo = errorArchivo
                };
            }

            // 3. Guardamos el archivo y después sus datos. En ese orden, porque al revés podría quedar
            // un documento en la ficha cuyo archivo no existe.
            var archivo = new ArchivoParaGuardar(
                Carpeta,
                nombreSinCarpetas,
                TipoContenidoDocumento.Obtener(nombreSinCarpetas),
                contenido!);

            string referencia;

            try
            {
                IServicioAlmacenamiento almacenamiento = _obtenerAlmacenamiento();
                referencia = await almacenamiento.GuardarAsync(archivo, cancellationToken);
            }
            catch (Exception falla) when (falla is AlmacenamientoNoDisponibleException || falla is InvalidOperationException)
            {
                // InvalidOperationException es la que avisa que falta configurar el almacenamiento.
                return new ResultadoGuardarDocumento
                {
                    Estado = EstadoGuardarDocumento.AlmacenamientoNoDisponible,
                    TipoDeFalla = falla.GetType().Name
                };
            }

            var documento = new DocumentoProyecto
            {
                ProyectoId = proyectoId,
                TipoDocumentoId = tipoDocumentoId!.Value,
                NombreArchivo = nombreSinCarpetas,
                ReferenciaArchivo = referencia,
                TamanioEnBytes = contenido!.Length,
                FechaSubida = _reloj.GetUtcNow().UtcDateTime,
                SubidoPorId = usuario.Id
            };

            try
            {
                // No pasamos el cancellationToken a propósito: el archivo ya está guardado, así que
                // aunque el usuario cierre la pestaña terminamos de asociarlo.
                await _repositorioDocumentos.AgregarAsync(documento, CancellationToken.None);
            }
            catch (Exception falla)
            {
                // El archivo quedó en el almacenamiento, privado y sin ningún documento que lo use.
                // Devolvemos la referencia para que quede en los logs y se pueda revisar.
                return new ResultadoGuardarDocumento
                {
                    Estado = EstadoGuardarDocumento.AsociacionNoCompletada,
                    ReferenciaSinAsociar = referencia,
                    TipoDeFalla = falla.GetType().Name
                };
            }

            return new ResultadoGuardarDocumento { Estado = EstadoGuardarDocumento.Guardado };
        }

        private async Task<string?> ObtenerErrorDelTipoAsync(int? tipoDocumentoId, CancellationToken cancellationToken)
        {
            if (!tipoDocumentoId.HasValue)
            {
                return "Seleccioná un tipo de documento.";
            }

            // El desplegable ofrece solo tipos existentes, pero el pedido se puede armar a mano.
            bool existeElTipo = await _repositorioDocumentos.ExisteTipoDocumentoAsync(tipoDocumentoId.Value, cancellationToken);

            if (!existeElTipo)
            {
                return "El tipo de documento elegido no existe.";
            }

            return null;
        }

        private static string? ObtenerErrorDelArchivo(string nombreArchivo, Stream? contenido)
        {
            if (contenido == null)
            {
                return "Seleccioná un archivo.";
            }

            return ValidadorArchivoDocumento.ObtenerError(nombreArchivo, contenido.Length);
        }

        // Algunos navegadores mandan la ruta completa ("C:\Obras\plano.pdf"). Nos quedamos con el
        // nombre. Buscamos las dos barras nosotros porque Path.GetFileName no reconoce la de Windows
        // cuando la aplicación corre en Linux.
        private static string QuitarCarpetas(string? nombreArchivo)
        {
            if (nombreArchivo == null)
            {
                return string.Empty;
            }

            int posicionUltimaBarra = nombreArchivo.LastIndexOfAny(['/', '\\']);

            return nombreArchivo.Substring(posicionUltimaBarra + 1);
        }
    }
}
