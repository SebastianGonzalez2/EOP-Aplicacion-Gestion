using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.DTOs.Presupuestos
{
    // Contiene los datos que necesitamos mostrar
    // cuando un usuario abre un presupuesto (US-001).
    public class PresupuestoDetalleDto
    {
        public int Id { get; set; }

        public string Codigo { get; set; } = string.Empty;

        public string NombreProyecto { get; set; } = string.Empty;

        public string NombreCliente { get; set; } = string.Empty;

        // S4-T17: necesitamos el número registrado del cliente
        // para poder abrir su conversación de WhatsApp.
        public string NumeroWhatsApp { get; set; } = string.Empty;

        public string NombreTipoProyecto { get; set; } = string.Empty;

        public string NombreResponsable { get; set; } = string.Empty;

        public DateTime FechaCreacion { get; set; }

        public EstadoPresupuesto Estado { get; set; }

        public int PlazoVigenciaDias { get; set; }

        // S4-T21 (US-019 y RF-35):
        // Permite consultar posteriormente el motivo
        // por el cual el cliente rechazó el presupuesto.
        public MotivoRechazoPresupuesto? MotivoRechazo { get; set; }
    }
}