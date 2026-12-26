using EOP.Gestion.Core.CasosDeUso.Usuarios;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Facturacion;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Facturacion;

namespace EOP.Gestion.Core.CasosDeUso.Facturacion
{
    // S5-T21 (US-036, RF-83): trae el PDF original de una factura activa, ya sea para verlo en el
    // navegador o para descargarlo. Las dos cosas necesitan el mismo permiso y el mismo archivo; cómo
    // se le entrega al navegador lo decide el Controller. Acá solo se lee: no se modifica nada.
    public class DescargarPdfFactura
    {
        private readonly VerificarUsuarioHabilitado _verificarUsuarioHabilitado;
        private readonly IRepositorioFacturasVenta _repositorioVentas;
        private readonly IRepositorioFacturasCompra _repositorioCompras;
        private readonly Func<IServicioAlmacenamiento> _obtenerAlmacenamiento;

        // El almacenamiento llega como una función por lo mismo que en los documentos: si está mal
        // configurado, falla este pedido y no toda la pantalla (RNF-13).
        public DescargarPdfFactura(
            VerificarUsuarioHabilitado verificarUsuarioHabilitado,
            IRepositorioFacturasVenta repositorioVentas,
            IRepositorioFacturasCompra repositorioCompras,
            Func<IServicioAlmacenamiento> obtenerAlmacenamiento)
        {
            _verificarUsuarioHabilitado = verificarUsuarioHabilitado;
            _repositorioVentas = repositorioVentas;
            _repositorioCompras = repositorioCompras;
            _obtenerAlmacenamiento = obtenerAlmacenamiento;
        }

        // Las ventas y las compras están en tablas distintas y sus Id se pueden repetir, así que
        // hay un método para cada una (igual que al eliminar).
        public async Task<ResultadoDescargarPdfFactura> EjecutarVentaAsync(
            int proyectoId,
            int facturaId,
            string? entraObjectId,
            CancellationToken cancellationToken = default)
        {
            if (!await PuedeConsultarAsync(entraObjectId, cancellationToken))
            {
                return new ResultadoDescargarPdfFactura { Estado = EstadoDescargarPdfFactura.SinAutorizacion };
            }

            // Del navegador solo vienen los dos números: la referencia al PDF la sacamos de la base.
            FacturaVenta? factura = await _repositorioVentas.ObtenerActivaDelProyectoAsync(
                proyectoId, facturaId, cancellationToken);

            if (factura == null)
            {
                return new ResultadoDescargarPdfFactura { Estado = EstadoDescargarPdfFactura.FacturaNoEncontrada };
            }

            return await ObtenerPdfAsync(factura.ReferenciaPdf, factura.NombrePdf, cancellationToken);
        }

        public async Task<ResultadoDescargarPdfFactura> EjecutarCompraAsync(
            int proyectoId,
            int facturaId,
            string? entraObjectId,
            CancellationToken cancellationToken = default)
        {
            if (!await PuedeConsultarAsync(entraObjectId, cancellationToken))
            {
                return new ResultadoDescargarPdfFactura { Estado = EstadoDescargarPdfFactura.SinAutorizacion };
            }

            FacturaCompra? factura = await _repositorioCompras.ObtenerActivaDelProyectoAsync(
                proyectoId, facturaId, cancellationToken);

            if (factura == null)
            {
                return new ResultadoDescargarPdfFactura { Estado = EstadoDescargarPdfFactura.FacturaNoEncontrada };
            }

            return await ObtenerPdfAsync(factura.ReferenciaPdf, factura.NombrePdf, cancellationToken);
        }

        // RNF-4 y RF-73: los tres roles consultan los PDF de los proyectos que pueden ver, que son
        // todos. Alcanza con ser un usuario activo de EOP.
        private async Task<bool> PuedeConsultarAsync(string? entraObjectId, CancellationToken cancellationToken)
        {
            Usuario? usuario = await _verificarUsuarioHabilitado.ObtenerUsuarioHabilitadoAsync(
                entraObjectId, cancellationToken);

            return usuario != null;
        }

        private async Task<ResultadoDescargarPdfFactura> ObtenerPdfAsync(
            string referencia,
            string nombreArchivo,
            CancellationToken cancellationToken)
        {
            ArchivoDescargado? archivo;

            try
            {
                IServicioAlmacenamiento almacenamiento = _obtenerAlmacenamiento();
                archivo = await almacenamiento.ObtenerAsync(referencia, cancellationToken);
            }
            catch (Exception falla) when (falla is AlmacenamientoNoDisponibleException || falla is InvalidOperationException)
            {
                // InvalidOperationException es la que avisa que falta configurar el almacenamiento.
                return new ResultadoDescargarPdfFactura
                {
                    Estado = EstadoDescargarPdfFactura.AlmacenamientoNoDisponible,
                    TipoDeFalla = falla.GetType().Name
                };
            }

            if (archivo == null)
            {
                return new ResultadoDescargarPdfFactura { Estado = EstadoDescargarPdfFactura.ArchivoNoEncontrado };
            }

            return new ResultadoDescargarPdfFactura
            {
                Estado = EstadoDescargarPdfFactura.Disponible,
                Archivo = archivo,
                NombreArchivo = nombreArchivo
            };
        }
    }
}
