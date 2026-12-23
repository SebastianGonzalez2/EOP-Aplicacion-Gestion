using EOP.Gestion.Core.ServiciosDominio.Compartidos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

public static class ValidadorPdfPresupuesto
{
    public static string? ObtenerError(
        string? nombreArchivo,
        Stream? contenido)
    {
        // Reutilizamos la validación compartida de PDF,
        // conservando el mensaje de error de propuestas comerciales.
        return ValidadorFormatoPdf.ObtenerError(
            nombreArchivo,
            contenido,
            "La propuesta comercial debe estar en formato PDF.");
    }
}