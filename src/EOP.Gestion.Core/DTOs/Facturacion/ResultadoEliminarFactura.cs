namespace EOP.Gestion.Core.DTOs.Facturacion
{
    // Cómo terminó el intento de eliminar una factura (US-049).
    public enum ResultadoEliminarFactura
    {
        Eliminada,

        // No existe, es de otro proyecto o alguien ya la había eliminado.
        FacturaNoEncontrada,

        SinAutorizacion
    }
}
