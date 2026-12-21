namespace EOP.Gestion.Core.DTOs.Documentos
{
    public enum EstadoGuardarDocumento
    {
        Guardado,
        SinAutorizacion,
        DatosInvalidos,
        AlmacenamientoNoDisponible,

        // El archivo llegó al almacenamiento, pero no se pudieron guardar sus datos en la base.
        AsociacionNoCompletada
    }

    // Lo que pasó al intentar guardar un documento (US-033).
    public class ResultadoGuardarDocumento
    {
        public EstadoGuardarDocumento Estado { get; set; }

        // Con DatosInvalidos: qué corregir en cada campo. Queda en null el que está bien.
        public string? ErrorTipoDocumento { get; set; }

        public string? ErrorArchivo { get; set; }

        // Datos para los logs cuando falla el guardado. No se le muestran al usuario.
        public string? ReferenciaSinAsociar { get; set; }

        public string? TipoDeFalla { get; set; }
    }
}
