using EOP.Gestion.Core.Interfaces.Presupuestos;

namespace EOP.Gestion.Infrastructure.Almacenamiento;

// Reutilizamos el validador implementado en S4-T13,
// sin obligar a Core a conocer PDFsharp.
public class ServicioValidacionEstructuraPdf : IValidadorEstructuraPdf
{
    public string? ObtenerError(Stream contenido)
    {
        return ValidadorEstructuraPdf.ObtenerError(contenido);
    }
}