using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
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
        // como máximo un proyecto y un proyecto como máximo un presupuesto. Si la aprobación
        // requiere crear el proyecto, lo asigna AprobarConProyectoNuevo (S4-T27).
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

        // S4-T15 (US-016, RF-44): queda en true cuando, después de cargar el PDF, se guardaron
        // modificaciones técnicas o económicas. El PDF no se borra, pero deja de estar vigente
        // hasta que se cargue uno nuevo. Confirmar de nuevo los datos no lo vuelve a poner en false.
        public bool PdfComercialDesactualizado { get; private set; }

        // S4-T15 (decisión de S4-T29, RF-34): fecha y hora en UTC de la última carga del PDF.
        // Si se sustituye el PDF, pasa a ser la del nuevo. Sirve para que el envío al cliente
        // (S4-T19) no tenga una fecha anterior a la carga del PDF vigente.
        public DateTime? FechaCargaPdfComercial { get; private set; }

        // S4-T18 (US-018, RF-34):
        // Medio por el cual se envió efectivamente
        // la propuesta comercial al cliente.
        public MedioEnvioPresupuesto? MedioEnvio { get; private set; }

        // Fecha del envío externo informado por el usuario.
        // Se guarda el día calendario correspondiente a Uruguay.
        public DateOnly? FechaEnvio { get; private set; }

        // S4-T18 (RF-36):
        // Se calcula sumando el plazo de vigencia
        // a la fecha del envío registrado.
        public DateOnly? FechaVencimiento { get; private set; }

        // S4-T20 (US-019 y RF-35):
        // Conserva el motivo informado por el usuario
        // cuando el cliente rechaza el presupuesto.
        public MotivoRechazoPresupuesto? MotivoRechazo { get; private set; }

        // Comprobación única de vigencia: la tienen que usar todos los flujos que dependan del PDF
        // (por ejemplo, el envío a revisión interna, que no se implementa en esta tarea).
        public bool PdfComercialVigente
        {
            get { return TienePdfComercial && !PdfComercialDesactualizado; }
        }

        // S4-T16 (US-017, RF-32): pasa el presupuesto a «Para revisión interna». Solo se llega
        // desde Borrador o desde Solicitud de modificación del cliente. Las demás condiciones
        // (datos confirmados, PDF vigente, permisos) las comprueban el caso de uso y el repositorio.
        // Esto no envía nada al cliente: solo cambia el estado.
        public void PasarARevisionInterna()
        {
            if (Estado != EstadoPresupuesto.Borrador
                && Estado != EstadoPresupuesto.SolicitudDeModificacionDelCliente)
            {
                throw new InvalidOperationException(
                    "Solo un presupuesto en Borrador o en Solicitud de modificación del cliente puede pasar a revisión interna.");
            }

            Estado = EstadoPresupuesto.ParaRevisionInterna;
        }

        // S4-T18 (US-018, RF-33, RF-34 y RF-36):
        // Registra el envío externo de la propuesta comercial.
        // La revisión interna queda confirmada en el mismo acto
        // en que se registra el envío.
        public void RegistrarEnvio(
            MedioEnvioPresupuesto medioEnvio,
            DateOnly fechaEnvio,
            DateOnly fechaActual)
        {
            // Solo se puede registrar el envío cuando
            // el presupuesto está en revisión interna.
            if (Estado != EstadoPresupuesto.ParaRevisionInterna)
            {
                throw new InvalidOperationException(
                    "El presupuesto debe estar en revisión interna.");
            }

            // La propuesta comercial tiene que existir
            // y encontrarse vigente.
            if (!PdfComercialVigente)
            {
                throw new InvalidOperationException(
                    "El presupuesto debe tener un PDF comercial vigente.");
            }

            // Solamente se permiten los medios definidos en RF-34.
            if (medioEnvio != MedioEnvioPresupuesto.CorreoElectronico
                && medioEnvio != MedioEnvioPresupuesto.WhatsApp)
            {
                throw new ArgumentException(
                    "El medio de envío no es válido.",
                    nameof(medioEnvio));
            }

            // La fecha informada no puede ser futura.
            if (fechaEnvio > fechaActual)
            {
                throw new ArgumentException(
                    "La fecha de envío no puede ser posterior a la fecha actual.",
                    nameof(fechaEnvio));
            }

            if (!FechaCargaPdfComercial.HasValue)
            {
                throw new InvalidOperationException(
                    "No se encontró la fecha de carga del PDF comercial.");
            }

            // La fecha de carga está guardada en UTC.
            // La convertimos al día calendario de Uruguay
            // para compararla con la fecha de envío.
            DateOnly fechaCargaPdf = DateOnly.FromDateTime(
                ZonaHorariaUruguay.ConvertirUtcALocal(
                    FechaCargaPdfComercial.Value));

            if (fechaEnvio < fechaCargaPdf)
            {
                throw new ArgumentException(
                    "La fecha de envío no puede ser anterior a la carga del PDF comercial.",
                    nameof(fechaEnvio));
            }

            // Calculamos el vencimiento antes de modificar
            // cualquier propiedad del presupuesto.
            if (!CalculadorVencimientoPresupuesto.IntentarCalcular(
                fechaEnvio,
                PlazoVigenciaDias,
                out DateOnly fechaVencimiento))
            {
                throw new InvalidOperationException(
                    "El plazo de vigencia no permite calcular una fecha de vencimiento válida.");
            }

            // Recién cuando todas las condiciones se cumplen
            // registramos los datos y cambiamos el estado.
            MedioEnvio = medioEnvio;
            FechaEnvio = fechaEnvio;
            FechaVencimiento = fechaVencimiento;

            Estado =
                EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente;

            // No modificamos los importes confirmados,
            // la cotización ni el PDF comercial vigente.
        }

        // S4-T24 (US-019 y RF-36):
        // Actualiza el estado del presupuesto cuando
        // terminó su plazo de vigencia.
        public bool MarcarVencidoSiCorresponde(DateOnly fechaActual)
        {
            if (!CalculadorVencimientoPresupuesto.EstaVencido(
                this,
                fechaActual))
            {
                return false;
            }

            Estado = EstadoPresupuesto.Vencido;

            return true;
        }


        // S4-T20 (US-019 y RF-35):
        // Registra la respuesta comercial del cliente.
        // Comprueba todas las condiciones antes de
        // modificar el estado del presupuesto.
        public void RegistrarRespuesta(
            RespuestaClientePresupuesto respuesta,
            MotivoRechazoPresupuesto? motivoRechazo)
        {
            if (!ReglasRespuestaPresupuesto.EstadoPermiteRegistrarRespuesta(Estado))
            {
                throw new InvalidOperationException(
                    "El presupuesto debe estar enviado y pendiente de respuesta del cliente.");
            }

            if (!ReglasRespuestaPresupuesto.RespuestaEsValida(respuesta))
            {
                throw new InvalidOperationException(
                    "La respuesta seleccionada no es válida.");
            }

            // El motivo solamente corresponde al rechazo.
            if (respuesta != RespuestaClientePresupuesto.Rechazar
                && motivoRechazo.HasValue)
            {
                throw new InvalidOperationException(
                    "El motivo de rechazo solo corresponde a presupuestos rechazados.");
            }

            switch (respuesta)
            {
                case RespuestaClientePresupuesto.Aprobar:

                    // Si todavía no existe un proyecto asociado,
                    // la aprobación debe completarse junto con
                    // la creación del proyecto (S4-T27,
                    // AprobarConProyectoNuevo).
                    if (!ProyectoId.HasValue)
                    {
                        throw new InvalidOperationException(
                            "Primero se debe completar la creación del proyecto.");
                    }

                    Estado = EstadoPresupuesto.Aprobado;

                    break;

                case RespuestaClientePresupuesto.Rechazar:

                    // No permitimos registrar un rechazo
                    // sin un motivo válido del catálogo.
                    if (!motivoRechazo.HasValue
                        || !Enum.IsDefined(motivoRechazo.Value))
                    {
                        throw new InvalidOperationException(
                            "Seleccioná un motivo de rechazo válido.");
                    }

                    MotivoRechazo = motivoRechazo.Value;

                    Estado = EstadoPresupuesto.Rechazado;

                    break;

                case RespuestaClientePresupuesto.SolicitudDeModificacion:

                    Estado =
                        EstadoPresupuesto.SolicitudDeModificacionDelCliente;

                    // RF-44: conservamos el PDF, pero deja
                    // de estar vigente ante la solicitud de cambios.
                    MarcarPdfComercialDesactualizado();

                    break;
            }
        }

        // S4-T27 (US-027, RF-35 y RF-52): aprueba un presupuesto que no tenía proyecto y lo deja
        // vinculado con el que se acaba de crear. No toca los importes, la cotización, el PDF ni
        // los datos del envío.
        public void AprobarConProyectoNuevo(int proyectoId)
        {
            if (proyectoId <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(proyectoId),
                    "El proyecto tiene que estar guardado antes de vincularlo.");
            }

            if (ProyectoId.HasValue)
            {
                throw new InvalidOperationException(
                    "El presupuesto ya tiene un proyecto asociado.");
            }

            // Lo comprobamos antes de asignar el proyecto: si el presupuesto no se puede aprobar,
            // tampoco tiene que quedar vinculado.
            if (!ReglasRespuestaPresupuesto.EstadoPermiteRegistrarRespuesta(Estado))
            {
                throw new InvalidOperationException(
                    "El presupuesto debe estar enviado y pendiente de respuesta del cliente.");
            }

            ProyectoId = proyectoId;

            // Con el proyecto asignado, aprobar es lo mismo que en cualquier otro presupuesto.
            RegistrarRespuesta(RespuestaClientePresupuesto.Aprobar, null);
        }

        // Los cinco valores se escriben siempre juntos: no puede quedar una confirmación a medias.
        // No toca el estado del presupuesto, porque confirmar no lo envía a revisión (RF-31).
        public void ConfirmarDatosEconomicos(
            decimal totalUYU,
            decimal totalUSD,
            decimal cotizacion,
            DateOnly fechaCotizacion,
            DateTime fechaConfirmacionUtc)
        {
            if (cotizacion <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cotizacion),
                    "La cotización confirmada tiene que ser mayor que cero.");
            }

            // S4-T15 (RF-44): si ya había valores confirmados y esta confirmación los cambia, el PDF
            // se hizo con otros importes. Si los valores son los mismos, el PDF sigue como estaba.
            bool cambiaronLosValoresConfirmados = TieneDatosConfirmados
                && (TotalUYUConfirmado != totalUYU
                    || TotalUSDConfirmado != totalUSD
                    || CotizacionConfirmada != cotizacion
                    || FechaCotizacionConfirmada != fechaCotizacion);

            if (cambiaronLosValoresConfirmados)
            {
                MarcarPdfComercialDesactualizado();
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

        // S4-T15 (RF-44): se llama cuando se guardan modificaciones técnicas o económicas. Si todavía
        // no hay PDF no hay nada que pueda quedar desactualizado. Si ya estaba desactualizado, sigue igual.
        public void MarcarPdfComercialDesactualizado()
        {
            if (TienePdfComercial)
            {
                PdfComercialDesactualizado = true;
            }
        }

        // S4-T14: asociamos el PDF al presupuesto después
        // de que el archivo se haya guardado correctamente en Azure.
        // S4-T15: si ya había un PDF, el nuevo lo sustituye (no se guarda historial) y, como el
        // usuario cargó un documento actualizado, el PDF vuelve a estar vigente.
        // También anotamos cuándo se cargó (la fecha la da el caso de uso, en UTC).
        public void AsociarPdfComercial(string referencia,string nombreArchivo,DateTime fechaCargaUtc)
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

            ReferenciaPdfComercial = referencia;
            NombrePdfComercial = nombreArchivo;
            PdfComercialDesactualizado = false;
            FechaCargaPdfComercial = fechaCargaUtc;
        }
    }
}