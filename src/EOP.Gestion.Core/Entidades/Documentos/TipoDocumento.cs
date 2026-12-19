namespace EOP.Gestion.Core.Entidades.Documentos
{
    // Los tipos de documento son opciones fijas: no hay pantallas para crearlos ni modificarlos
    // (RF-59 y alcance.md).
    //
    // Igual que los tipos de proyecto, van en una tabla y no en un enum porque la lista definitiva
    // todavía está PENDIENTE DE VALIDAR CON EOP (RF-59). Cuando EOP la confirme se carga con una
    // migración. Mientras tanto son PROVISORIOS; ver TipoDocumentoConfiguracion.
    public class TipoDocumento
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = string.Empty;
    }
}
