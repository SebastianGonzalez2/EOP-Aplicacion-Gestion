using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.ServiciosDominio.Facturacion;

namespace EOP.Gestion.Core.Entidades.Facturacion
{
    public class FacturaVenta
    {
        public int Id { get; private set; }

        // Código interno generado por el sistema.
        // Por ejemplo: FV-0001, FV-0002, FV-10000.
        public string Codigo { get; private set; } = string.Empty;

        public int NumeroCorrelativo { get; private set; }

        public int ProyectoId { get; private set; }

        public int ClienteId { get; private set; }

        public TipoComprobante TipoComprobante { get; private set; }

        public DateOnly FechaEmision { get; private set; }

        public string Serie { get; private set; } = string.Empty;

        public string NumeroReal { get; private set; } = string.Empty;

        // Conservamos el importe y la moneda originales.
        public decimal Importe { get; private set; }

        public Moneda Moneda { get; private set; }

        // Guardamos los RUT como datos históricos de la factura.
        // Si cambia el RUT del cliente, la factura no se modifica.
        public string RutEmisor { get; private set; } = string.Empty;

        public string RutReceptor { get; private set; } = string.Empty;

        // Cotización histórica utilizada cuando corresponde.
        public decimal? CotizacionAplicada { get; private set; }

        public DateOnly? FechaCotizacionAplicada { get; private set; }

        // Guardamos la referencia al PDF en Azure Blob Storage,
        // no el contenido del archivo en la base de datos.
        public string ReferenciaPdf { get; private set; } = string.Empty;

        public string NombrePdf { get; private set; } = string.Empty;

        // Permite representar la eliminación lógica sin borrar
        // la factura ni su PDF original.
        public bool Eliminada { get; private set; }

        // Constructor utilizado por Entity Framework.
        private FacturaVenta()
        {
        }

        public FacturaVenta(
            int numeroCorrelativo,
            int proyectoId,
            int clienteId,
            TipoComprobante tipoComprobante,
            DateOnly fechaEmision,
            string serie,
            string numeroReal,
            decimal importe,
            Moneda moneda,
            string rutEmisor,
            string rutReceptor,
            decimal? cotizacionAplicada,
            DateOnly? fechaCotizacionAplicada,
            string referenciaPdf,
            string nombrePdf)
        {
            Codigo = GeneradorCodigoFacturaVenta.Generar(numeroCorrelativo);
            NumeroCorrelativo = numeroCorrelativo;
            ProyectoId = proyectoId;
            ClienteId = clienteId;
            TipoComprobante = tipoComprobante;
            FechaEmision = fechaEmision;
            Serie = NormalizadorIdentificacionComprobante.Normalizar(serie);
            NumeroReal = NormalizadorIdentificacionComprobante.Normalizar(numeroReal);
            Importe = importe;
            Moneda = moneda;
            RutEmisor = rutEmisor;
            RutReceptor = rutReceptor;
            CotizacionAplicada = cotizacionAplicada;
            FechaCotizacionAplicada = fechaCotizacionAplicada;
            ReferenciaPdf = referenciaPdf;
            NombrePdf = nombrePdf;
            Eliminada = false;
        }
    }
}