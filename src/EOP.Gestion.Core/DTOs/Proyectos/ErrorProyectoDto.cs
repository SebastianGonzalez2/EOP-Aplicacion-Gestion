namespace EOP.Gestion.Core.DTOs.Proyectos
{
    // Un error de validación de un proyecto. Además del mensaje guardamos a qué dato
    // corresponde, para que el formulario lo pueda mostrar al lado de ese campo.
    public class ErrorProyectoDto
    {
        public ErrorProyectoDto(string campo, string mensaje)
        {
            Campo = campo;
            Mensaje = mensaje;
        }

        // Nombre de la propiedad del proyecto que tiene el problema.
        public string Campo { get; }

        public string Mensaje { get; }
    }
}
