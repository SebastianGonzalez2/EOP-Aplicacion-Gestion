using EOP.Gestion.Core.ServiciosDominio.Clientes;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

public static class GeneradorEnlaceWhatsAppPresupuesto
{
    // S4-T17 (US-018, RF-34):
    // Generamos un enlace para abrir la conversación de WhatsApp.
    // No enviamos mensajes ni documentos automáticamente.
    public static string? Generar(
        string? numeroWhatsApp,
        string nombreProyecto)
    {
        if (!ValidadorWhatsApp.EsValido(numeroWhatsApp))
        {
            return null;
        }

        string numeroNormalizado =
            ValidadorWhatsApp.Normalizar(numeroWhatsApp);

        // WhatsApp necesita el número internacional,
        // pero sin el signo + que aparece al principio.
        string numeroInternacional =
            numeroNormalizado.Substring(1);

        string mensaje =
            $"Hola, te enviamos la propuesta comercial del proyecto {nombreProyecto}. Quedamos a disposición.";

        // Convertimos los espacios, tildes y caracteres especiales
        // para que el mensaje pueda formar parte de una URL.
        string mensajeCodificado =
            Uri.EscapeDataString(mensaje);

        return $"https://wa.me/{numeroInternacional}?text={mensajeCodificado}";
    }
}