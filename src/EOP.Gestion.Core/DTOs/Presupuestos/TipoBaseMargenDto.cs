using EOP.Gestion.Core.Comun;

namespace EOP.Gestion.Core.DTOs.Presupuestos;

public class TipoBaseMargenDto
{
    public int TipoId { get; set; }

    public string Nombre { get; set; } = string.Empty;

    // S3-T37: se suman exactos, sin redondear, porque de acá sale el margen.
    public ImporteExacto SubtotalUYU { get; set; } = ImporteExacto.Cero;

    public ImporteExacto SubtotalUSD { get; set; } = ImporteExacto.Cero;

    // S3-T37: true si la suma de este tipo es demasiado grande para mostrarla. En ese caso los
    // subtotales de arriba no están completos y no hay que usarlos.
    public bool FueraDeRango { get; set; }
}
