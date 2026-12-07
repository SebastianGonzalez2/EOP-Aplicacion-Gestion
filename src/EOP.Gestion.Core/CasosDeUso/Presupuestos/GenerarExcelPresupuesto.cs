using System.Text;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S4-T10 (US-014, RF-37, RF-38): genera en memoria la planilla Excel de un presupuesto.
//
// El recorrido es:
// 1. Leer de la base, en una sola lectura coherente, el presupuesto y sus conceptos guardados.
// 2. Comprobar que el usuario pueda consultar el presupuesto (los mismos permisos que el resumen).
// 3. Comprobar que los datos económicos estén confirmados y que la confirmación esté actualizada.
// 4. Preparar los importes con la cotización confirmada y armar el archivo.
//
// Todas las condiciones se revisan acá, en el servidor, así valen igual para cualquier lugar desde
// donde se pida el Excel: Documentos del presupuesto o la pestaña Presupuesto de un proyecto.
// Es una operación de solo lectura: no cambia el presupuesto, no consulta una cotización nueva y
// no guarda el archivo en ningún lado (ni en Blob Storage, ni en la base, ni en disco).
public class GenerarExcelPresupuesto
{
    public const string MensajePresupuestoNoEncontrado = "El presupuesto no existe.";

    public const string MensajeAccesoNoPermitido = "No tenés permiso para consultar este presupuesto.";

    // Textos orientativos acordados para US-014 (consideraciones del Sprint 4, sección 3.3).
    public const string MensajeSinDatosConfirmados =
        "Primero debés confirmar los datos económicos del presupuesto para poder generar el Excel.";

    public const string MensajeConfirmacionDesactualizada =
        "Se realizaron modificaciones en el presupuesto después de la última confirmación. Confirmá nuevamente los datos económicos para poder generar el Excel.";

    private readonly IConsultaDatosExcelPresupuesto _consultaDatos;
    private readonly IGeneradorExcelPresupuesto _generador;
    private readonly TimeProvider _reloj;

    public GenerarExcelPresupuesto(
        IConsultaDatosExcelPresupuesto consultaDatos,
        IGeneradorExcelPresupuesto generador,
        TimeProvider reloj)
    {
        _consultaDatos = consultaDatos;
        _generador = generador;
        _reloj = reloj;
    }

    public async Task<ResultadoAccionGenerarExcel> EjecutarAsync(
        int presupuestoId,
        Usuario usuario,
        CancellationToken cancellationToken)
    {
        DatosExcelPresupuestoDto? datos = await _consultaDatos.ObtenerAsync(presupuestoId, cancellationToken);

        if (datos == null)
        {
            return ResultadoAccionGenerarExcel.Error(
                ResultadoGenerarExcel.PresupuestoNoEncontrado, MensajePresupuestoNoEncontrado);
        }

        Presupuesto presupuesto = datos.Presupuesto;

        // RNF-4, RF-73: generar el Excel es una consulta, así que lo pueden hacer los mismos
        // usuarios que pueden consultar el resumen del presupuesto.
        if (!PermisosConceptosPresupuesto.PuedeConsultarResumen(presupuesto, usuario))
        {
            return ResultadoAccionGenerarExcel.Error(
                ResultadoGenerarExcel.AccesoNoPermitido, MensajeAccesoNoPermitido);
        }

        // RF-37 / RF-38: sin una confirmación no hay totales ni cotización que exportar.
        if (!presupuesto.TieneDatosConfirmados)
        {
            return ResultadoAccionGenerarExcel.Error(
                ResultadoGenerarExcel.SinDatosConfirmados, MensajeSinDatosConfirmados);
        }

        // Si se guardaron cambios después de confirmar, los conceptos guardados ya no son los que
        // se confirmaron. No mezclamos conceptos nuevos con totales viejos: hay que confirmar otra vez.
        if (presupuesto.ConfirmacionDesactualizada)
        {
            return ResultadoAccionGenerarExcel.Error(
                ResultadoGenerarExcel.ConfirmacionDesactualizada, MensajeConfirmacionDesactualizada);
        }

        DateTime fechaGeneracionUtc = _reloj.GetUtcNow().UtcDateTime;

        (ContenidoExcelPresupuesto? contenido, string? mensajeError) =
            ArmadorContenidoExcelPresupuesto.Armar(datos, fechaGeneracionUtc);

        if (contenido == null)
        {
            string mensaje = ArmadorContenidoExcelPresupuesto.MensajeImportesNoCalculables;
            if (!string.IsNullOrWhiteSpace(mensajeError))
            {
                mensaje = mensajeError;
            }

            return ResultadoAccionGenerarExcel.Error(ResultadoGenerarExcel.DatosNoExportables, mensaje);
        }

        byte[] archivo = _generador.Generar(contenido);

        return ResultadoAccionGenerarExcel.Exito(archivo, ArmarNombreArchivo(presupuesto.Codigo));
    }

    // El nombre sale del código del presupuesto. Como el código incluye el nombre del proyecto,
    // reemplazamos los caracteres que no se pueden usar en un nombre de archivo.
    public static string ArmarNombreArchivo(string codigo)
    {
        const string caracteresNoPermitidos = "\\/:*?\"<>|";
        var nombre = new StringBuilder();

        foreach (char caracter in codigo)
        {
            if (caracteresNoPermitidos.Contains(caracter) || char.IsControl(caracter))
            {
                nombre.Append('_');
            }
            else
            {
                nombre.Append(caracter);
            }
        }

        return "Presupuesto " + nombre.ToString().Trim() + ".xlsx";
    }
}
