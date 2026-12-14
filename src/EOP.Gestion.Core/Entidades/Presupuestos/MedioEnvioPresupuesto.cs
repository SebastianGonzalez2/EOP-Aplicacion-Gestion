namespace EOP.Gestion.Core.Entidades.Presupuestos
{
    // S4-T18 (US-018, RF-34):
    // Son los únicos medios permitidos para registrar
    // el envío externo de una propuesta comercial.
    public enum MedioEnvioPresupuesto
    {
        CorreoElectronico = 1,
        WhatsApp = 2
    }
}