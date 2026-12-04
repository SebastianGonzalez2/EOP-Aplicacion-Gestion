using System.Globalization;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Proyectos
{
    // Arma el código interno de un proyecto: PRO-AAAAMMDD-NOMBRE DEL PROYECTO-#### (RF-48 y RF-52).
    // Es una regla pura: no sabe de la base de datos, así que se prueba sin infraestructura.
    // De dónde sale el correlativo es problema del repositorio, no de esta clase.
    public static class GeneradorCodigoProyecto
    {
        public const int CorrelativoMinimo = 1;

        // El correlativo tiene cuatro cifras, así que el último es el 9999.
        public const int CorrelativoMaximo = 9999;

        // Arma el código a partir de la fecha de creación tal como se guarda en la base (UTC):
        // la pasa a hora de Uruguay antes de tomar el día. Si no, un proyecto creado a las 22:00
        // en Uruguay saldría con la fecha del día siguiente.
        public static string GenerarDesdeFechaUtc(DateTime fechaCreacionUtc, string nombreProyecto, int correlativo)
        {
            DateTime fechaCreacionEnUruguay = ZonaHorariaUruguay.ConvertirUtcALocal(fechaCreacionUtc);

            return Generar(fechaCreacionEnUruguay, nombreProyecto, correlativo);
        }

        // Recibe la fecha que va escrita en el código, o sea, el día en Uruguay.
        public static string Generar(DateTime fechaCreacion, string nombreProyecto, int correlativo)
        {
            if (string.IsNullOrWhiteSpace(nombreProyecto))
            {
                throw new ArgumentException("El nombre del proyecto es obligatorio para generar el código.", nameof(nombreProyecto));
            }

            if (correlativo < CorrelativoMinimo || correlativo > CorrelativoMaximo)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(correlativo),
                    $"El correlativo debe estar entre {CorrelativoMinimo} y {CorrelativoMaximo} (cuatro cifras).");
            }

            string fechaConFormato = fechaCreacion.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

            // El nombre se escribe igual que en el código de los presupuestos (mayúsculas y sin
            // espacios sobrantes), así que usamos el mismo método para que no se desincronicen.
            string nombreParaElCodigo = GeneradorCodigoPresupuesto.NormalizarNombre(nombreProyecto);

            string correlativoConCuatroCifras = correlativo.ToString("D4", CultureInfo.InvariantCulture);

            return "PRO-" + fechaConFormato + "-" + nombreParaElCodigo + "-" + correlativoConCuatroCifras;
        }
    }
}
