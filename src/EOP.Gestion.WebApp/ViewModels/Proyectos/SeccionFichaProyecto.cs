namespace EOP.Gestion.WebApp.ViewModels.Proyectos
{
    // Secciones de la ficha de un proyecto (US-028, RF-54), en el orden en que se ven las pestañas.
    // La elegida viaja en la dirección (?seccion=Participantes), así cada una se puede enlazar.
    public enum SeccionFichaProyecto
    {
        Resumen,
        Presupuesto,
        Documentos,
        FacturasDeVenta,
        FacturasDeCompra,
        Cronograma,
        Participantes,
        ResumenEconomico
    }
}
