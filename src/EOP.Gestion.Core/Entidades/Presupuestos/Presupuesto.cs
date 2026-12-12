namespace EOP.Gestion.Core.Entidades.Presupuestos
{
    // Un presupuesto de EOP (RF-01 y RF-02). Esta clase solo representa los datos básicos del alta;
    // los conceptos, materiales y el resto de los datos llegan en las tareas siguientes.
    public class Presupuesto
    {
        public int Id { get; set; }

        // Código interno con la forma PRES-AAAAMMDD-NOMBRE DEL PROYECTO-####.
        // Lo genera el sistema al guardar (nunca el usuario) y no cambia durante todo el
        // ciclo de vida del presupuesto, aunque después se modifique el nombre.
        public string Codigo { get; set; } = string.Empty;

        // El #### del código: correlativo global de presupuestos, de 1 a 9999.
        // Lo guardamos aparte para que la base garantice que no se repite.
        public int NumeroCorrelativo { get; set; }

        // Nombre del proyecto o trabajo que se va a presupuestar.
        public string NombreProyecto { get; set; } = string.Empty;

        // Todo presupuesto está asociado a un cliente.
        public int ClienteId { get; set; }

        // Todo presupuesto tiene un tipo de proyecto, elegido entre los tipos fijos.
        public int TipoProyectoId { get; set; }

        // Plazo de vigencia en días corridos. Empieza a contar desde el envío al cliente (RF-36).
        public int PlazoVigenciaDias { get; set; }

        // El usuario que creó el presupuesto. Se asigna solo, nadie lo elige (RF-01).
        public int ResponsableId { get; set; }

        // El proyecto al que pertenece, o null si todavía no tiene ninguno. Un presupuesto tiene
        // como máximo un proyecto y un proyecto como máximo un presupuesto. Todavía no lo asigna
        // nadie: eso llega junto con la aprobación (S4-T27).
        public int? ProyectoId { get; private set; }

        // Todo presupuesto recién creado está en Borrador (RF-02).
        public EstadoPresupuesto Estado { get; set; } = EstadoPresupuesto.Borrador;

        // Momento en que se creó. El AAAAMMDD del código sale de esta fecha.
        public DateTime FechaCreacion { get; set; }

        // S3-T23 (RF-29, RF-31): la «foto» de los datos económicos que el usuario confirmó.
        // Son anulables porque un borrador todavía no confirmado no tiene ninguno de estos valores.
        // Una vez guardados no se recalculan solos, aunque mañana cambie la cotización:
        // solo se reemplazan cuando alguien vuelve a confirmar.
        public decimal? TotalUYUConfirmado { get; private set; }

        public decimal? TotalUSDConfirmado { get; private set; }

        // La cotización UYU/USD con la que se calcularon esos dos totales.
        public decimal? CotizacionConfirmada { get; private set; }

        // El día en que el BCU publicó esa cotización (no el día en que la usamos).
        public DateOnly? FechaCotizacionConfirmada { get; private set; }

        // Momento de la confirmación, en UTC como todas las fechas del sistema.
        public DateTime? FechaConfirmacion { get; private set; }

        // Queda en true si después de confirmar se guardaron cambios en los conceptos. Los valores
        // confirmados se conservan, pero hay que confirmar de nuevo para que vuelvan a estar al día.
        public bool ConfirmacionDesactualizada { get; private set; }

        public bool TieneDatosConfirmados
        {
            get { return FechaConfirmacion.HasValue; }
        }

        // S4-T14 (US-016, RF-44): guardamos solamente la referencia
        // que devuelve Azure Blob Storage, no el contenido del PDF.
        public string? ReferenciaPdfComercial { get; private set; }

        // Es el nombre comercial que verá el usuario al descargar el PDF.
        // No tiene por qué coincidir con el nombre interno del archivo en Azure.
        public string? NombrePdfComercial { get; private set; }

        public bool TienePdfComercial
        {
            get { return ReferenciaPdfComercial != null; }
        }

        // Los cinco valores se escriben siempre juntos: no puede quedar una confirmación a medias.
        // No toca el estado del presupuesto, porque confirmar no lo envía a revisión (RF-31).
        public void ConfirmarDatosEconomicos( decimal totalUYU,decimal totalUSD,decimal cotizacion,DateOnly fechaCotizacion,DateTime fechaConfirmacionUtc)
        {
            if (cotizacion <= 0)
            {
                throw new ArgumentOutOfRangeException( nameof(cotizacion), "La cotización confirmada tiene que ser mayor que cero.");
            }

            TotalUYUConfirmado = totalUYU;
            TotalUSDConfirmado = totalUSD;
            CotizacionConfirmada = cotizacion;
            FechaCotizacionConfirmada = fechaCotizacion;
            FechaConfirmacion = fechaConfirmacionUtc;
            ConfirmacionDesactualizada = false;
        }

        // Se llama cuando se guardan cambios en los conceptos. Si nunca se confirmó nada,
        // no hay nada que pueda quedar desactualizado.
        public void MarcarConfirmacionDesactualizada()
        {
            if (TieneDatosConfirmados)
            {
                ConfirmacionDesactualizada = true;
            }
        }

        // S4-T14: asociamos el PDF al presupuesto después
        // de que el archivo se haya guardado correctamente en Azure.
        public void AsociarPdfComercial(string referencia,string nombreArchivo)
        {
            if (string.IsNullOrWhiteSpace(referencia))
            {
                throw new ArgumentException(
                    "La referencia del PDF es obligatoria.",
                    nameof(referencia));
            }

            if (string.IsNullOrWhiteSpace(nombreArchivo))
            {
                throw new ArgumentException(
                    "El nombre del PDF es obligatorio.",
                    nameof(nombreArchivo));
            }

            // En esta tarea implementamos la primera asociación.
            // La sustitución del documento corresponde a S4-T15.
            if (TienePdfComercial)
            {
                throw new InvalidOperationException(
                    "El presupuesto ya tiene un PDF comercial asociado.");
            }

            ReferenciaPdfComercial = referencia;
            NombrePdfComercial = nombreArchivo;
        }
    }
}