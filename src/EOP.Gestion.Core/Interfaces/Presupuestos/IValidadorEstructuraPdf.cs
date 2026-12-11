namespace EOP.Gestion.Core.Interfaces.Presupuestos;

// Core define cómo solicitar la validación de un PDF,
// sin depender de la biblioteca que realiza esa validación.
public interface IValidadorEstructuraPdf
{
    string? ObtenerError(Stream contenido);
}