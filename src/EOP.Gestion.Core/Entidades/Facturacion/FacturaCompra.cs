using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.ServiciosDominio.Clientes;
using EOP.Gestion.Core.ServiciosDominio.Facturacion;

namespace EOP.Gestion.Core.Entidades.Facturacion
{
    // Factura que un proveedor le emite a EOP por una compra de un proyecto (RF-104).
    public class FacturaCompra
    {
        public int Id { get; private set; }

        // Código interno FC-####, independiente del de las facturas de venta.
        public string Codigo { get; private set; } = string.Empty;

        public int NumeroCorrelativo { get; private set; }

        public int ProyectoId { get; private set; }

        public int ProveedorId { get; private set; }

        public TipoComprobante TipoComprobante { get; private set; }

        public DateOnly FechaEmision { get; private set; }

        public string Serie { get; private set; } = string.Empty;

        public string NumeroReal { get; private set; } = string.Empty;

        // Conservamos el importe y la moneda originales.
        public decimal Importe { get; private set; }

        public Moneda Moneda { get; private set; }

        // El RUT que tenía el proveedor al registrar la factura.
        // Si después cambia el del proveedor, este no se modifica.
        public string RutEmisor { get; private set; } = string.Empty;

        // Cotización histórica utilizada cuando corresponde.
        public decimal? CotizacionAplicada { get; private set; }

        public DateOnly? FechaCotizacionAplicada { get; private set; }

        // Guardamos la referencia al PDF en Azure Blob Storage,
        // no el contenido del archivo en la base de datos.
        public string ReferenciaPdf { get; private set; } = string.Empty;

        public string NombrePdf { get; private set; } = string.Empty;

        // La factura eliminada se conserva, pero deja de contar como activa.
        public bool Eliminada { get; private set; }

        // Constructor utilizado por Entity Framework.
        private FacturaCompra()
        {
        }

        public FacturaCompra(
            int numeroCorrelativo,
            int proyectoId,
            int proveedorId,
            TipoComprobante tipoComprobante,
            DateOnly fechaEmision,
            string serie,
            string numeroReal,
            decimal importe,
            Moneda moneda,
            string rutEmisor,
            decimal? cotizacionAplicada,
            DateOnly? fechaCotizacionAplicada,
            string referenciaPdf,
            string nombrePdf)
        {
            Codigo = GeneradorCodigoFacturaCompra.Generar(numeroCorrelativo);
            NumeroCorrelativo = numeroCorrelativo;
            ProyectoId = proyectoId;
            ProveedorId = proveedorId;
            TipoComprobante = tipoComprobante;
            FechaEmision = fechaEmision;

            // La clave fiscal se guarda siempre normalizada. Si no, "12.345" y
            // "12345" parecerían dos comprobantes distintos.
            Serie = NormalizadorIdentificacionComprobante.Normalizar(serie);
            NumeroReal = NormalizadorIdentificacionComprobante.Normalizar(numeroReal);
            RutEmisor = ValidadorRut.Normalizar(rutEmisor);

            Importe = importe;
            Moneda = moneda;
            CotizacionAplicada = cotizacionAplicada;
            FechaCotizacionAplicada = fechaCotizacionAplicada;
            ReferenciaPdf = referenciaPdf;
            NombrePdf = nombrePdf;
            Eliminada = false;
        }
    }
}
