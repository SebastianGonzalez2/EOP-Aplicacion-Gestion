using System.Globalization;
using System.Text;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.CasosDeUso.Presupuestos;

// S4-T14 (US-016, RF-44): guarda la propuesta comercial
// en el almacenamiento privado y la asocia al presupuesto.
// S4-T15: la misma operación sirve para sustituir el PDF anterior.
public class GuardarPdfComercialPresupuesto
{
    private readonly IRepositorioPresupuestos _repositorioPresupuestos;

    private readonly IRepositorioConceptosPresupuesto _repositorioConceptos;

    private readonly IValidadorEstructuraPdf _validadorEstructuraPdf;

    private readonly Func<IServicioAlmacenamiento> _obtenerAlmacenamiento;

    // Reloj del sistema (en las pruebas se reemplaza por uno fijo) para anotar la fecha de carga.
    private readonly TimeProvider _reloj;

    public GuardarPdfComercialPresupuesto(
        IRepositorioPresupuestos repositorioPresupuestos,
        IRepositorioConceptosPresupuesto repositorioConceptos,
        IValidadorEstructuraPdf validadorEstructuraPdf,
        Func<IServicioAlmacenamiento> obtenerAlmacenamiento,
        TimeProvider reloj)
    {
        _repositorioPresupuestos = repositorioPresupuestos;
        _repositorioConceptos = repositorioConceptos;
        _validadorEstructuraPdf = validadorEstructuraPdf;
        _obtenerAlmacenamiento = obtenerAlmacenamiento;
        _reloj = reloj;
    }

    public async Task<ResultadoGuardarPdfComercial> EjecutarAsync(
        int presupuestoId,
        Usuario usuario,
        string? nombreArchivo,
        Stream? contenido,
        CancellationToken cancellationToken = default)
    {
        // 1. Buscamos el presupuesto correspondiente.
        Presupuesto? presupuesto =
            await _repositorioConceptos.ObtenerPresupuestoAsync(
                presupuestoId, cancellationToken);

        if (presupuesto == null)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.PresupuestoNoEncontrado,
                "El presupuesto no existe.");
        }

        // 2. Comprobamos los permisos del usuario.
        if (!PermisosConceptosPresupuesto.PuedeEditar(
            presupuesto, usuario))
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.AccesoNoPermitido,
                "No tenés permiso para cargar un PDF en este presupuesto.");
        }

        bool puedeEditarEnBase =
            await _repositorioConceptos.PuedeEditarEnBaseAsync(
                presupuestoId, usuario, cancellationToken);

        if (!puedeEditarEnBase)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.AccesoNoPermitido,
                "No tenés permiso para cargar un PDF en este presupuesto.");
        }

        // 3. Verificamos que los datos económicos estén confirmados.
        if (!presupuesto.TieneDatosConfirmados)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.SinDatosConfirmados,
                "Primero tenés que confirmar los datos del presupuesto.");
        }

        if (presupuesto.ConfirmacionDesactualizada)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.ConfirmacionDesactualizada,
                "Confirmá nuevamente los datos del presupuesto antes de cargar el PDF.");
        }

        // S4-T15: si el presupuesto ya tiene un PDF, este flujo lo sustituye. Las condiciones
        // anteriores (permisos y confirmación actualizada) valen igual para cargar y para sustituir.

        // 4. Reutilizamos las validaciones implementadas en S4-T13.
        string? error = ValidadorPdfPresupuesto.ObtenerError(
            nombreArchivo, contenido);

        if (error != null)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.ArchivoInvalido,
                error);
        }

        if (contenido == null)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.ArchivoInvalido,
                "Seleccioná un archivo PDF.");
        }

        error = _validadorEstructuraPdf.ObtenerError(contenido);

        if (error != null)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.ArchivoInvalido,
                error);
        }

        // 5. Generamos el nombre comercial establecido en RF-44.
        string nombreComercial = GenerarNombreArchivo(presupuesto);

        // Volvemos al principio para guardar el archivo completo.
        contenido.Position = 0;

        var archivo = new ArchivoParaGuardar(
            Carpeta: "propuestas-comerciales",
            NombreOriginal: nombreComercial,
            TipoContenido: "application/pdf",
            Contenido: contenido);

        string referencia;

        // 6. Obtenemos el servicio recién cuando necesitamos usar Azure.
        // Así no dependemos del almacenamiento para consultar presupuestos.
        IServicioAlmacenamiento almacenamiento;

        try
        {
            almacenamiento = _obtenerAlmacenamiento();
        }
        catch (InvalidOperationException)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.AlmacenamientoNoDisponible,
                "El almacenamiento de archivos no está disponible.");
        }

        // Guardamos primero el archivo en Azure. Cada guardado genera una referencia nueva, así que
        // si algo falla de acá en adelante el PDF anterior sigue intacto y asociado al presupuesto.
        // El archivo anterior de Azure no se borra (no hay historial de versiones, pero tampoco
        // borrado físico de documentos).
        try
        {
            referencia = await almacenamiento.GuardarAsync(
                archivo, cancellationToken);
        }
        catch (AlmacenamientoNoDisponibleException)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.AlmacenamientoNoDisponible,
                "No se pudo guardar el PDF. Intentá nuevamente más tarde.");
        }

        // 7. Una vez guardado el archivo, asociamos su referencia
        // al presupuesto (reemplazando la anterior, si había). Con el PDF nuevo
        // el documento vuelve a estar vigente. El repositorio vuelve a verificar
        // las condiciones para evitar problemas de concurrencia.
        // La fecha de carga es la de este momento, cuando el archivo ya quedó guardado (RF-34).
        DateTime fechaCargaUtc = _reloj.GetUtcNow().UtcDateTime;

        bool asociado;

        try
        {
            asociado =
                await _repositorioPresupuestos.AsociarPdfComercialSiPuedeEditarAsync(
                    presupuesto,
                    usuario,
                    referencia,
                    nombreComercial,
                    fechaCargaUtc,
                    cancellationToken);
        }
        catch (Exception excepcion)
        {
            // Azure ya guardó el archivo, pero no pudimos confirmar
            // el resultado de la asociación en SQL Server.
            // Conservamos la referencia para permitir su revisión.
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.AsociacionNoCompletada,
                "No se pudo guardar la propuesta comercial. Volvé a consultar el presupuesto.",
                referencia,
                excepcion.GetType().Name);
        }

        if (!asociado)
        {
            return new ResultadoGuardarPdfComercial(
                EstadoGuardarPdfComercial.AsociacionNoCompletada,
                "No se pudo asociar el PDF porque cambiaron las condiciones del presupuesto. Volvé a consultar sus datos.",
                referencia);
        }

        return new ResultadoGuardarPdfComercial(
            EstadoGuardarPdfComercial.Guardado);
    }

    // RF-44: Pres. AAAAMMDD - Nombre del Proyecto.pdf
    public static string GenerarNombreArchivo(Presupuesto presupuesto)
    {
        DateTime fechaCreacionUruguay =
            ZonaHorariaUruguay.ConvertirUtcALocal(
                presupuesto.FechaCreacion);

        string fecha = fechaCreacionUruguay.ToString(
            "yyyyMMdd", CultureInfo.InvariantCulture);

        // Reemplazamos únicamente los caracteres que no pueden
        // utilizarse en nombres de archivo, como hacemos con el Excel.
        const string caracteresNoPermitidos = "\\/:*?\"<>|";

        var nombreProyecto = new StringBuilder();

        foreach (char caracter in presupuesto.NombreProyecto)
        {
            if (caracteresNoPermitidos.Contains(caracter)
                || char.IsControl(caracter))
            {
                nombreProyecto.Append('_');
            }
            else
            {
                nombreProyecto.Append(caracter);
            }
        }

        return "Pres. " + fecha + " - "
            + nombreProyecto.ToString().Trim() + ".pdf";
    }
}