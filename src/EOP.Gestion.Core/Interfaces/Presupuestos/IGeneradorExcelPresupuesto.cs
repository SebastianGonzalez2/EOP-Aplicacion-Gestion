using EOP.Gestion.Core.DTOs.Presupuestos;

namespace EOP.Gestion.Core.Interfaces.Presupuestos;

// S4-T10 (US-014, RF-37, RF-38): arma el archivo .xlsx en memoria a partir del contenido ya
// calculado. La implementación con ClosedXML vive en Infrastructure/Excel, así Core no depende de
// ninguna biblioteca de Excel. Devuelve los bytes del archivo: no lo guarda en ningún lado.
public interface IGeneradorExcelPresupuesto
{
    byte[] Generar(ContenidoExcelPresupuesto contenido);
}
