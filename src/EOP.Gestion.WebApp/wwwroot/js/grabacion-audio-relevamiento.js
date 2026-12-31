// S6-T02 (US-004, RF-07): grabación de audio del relevamiento directamente desde el navegador.
//
// Usa MediaRecorder API para capturar el audio del micrófono y dejarlo preparado en memoria
// como un archivo listo y marcado «Pendiente de transcripción». No guarda nada en el servidor
// ni en almacenamiento documental permanente: la gestión temporal en servidor corresponde a
// S6-T04 y la transcripción a S6-T05.
//
// Contrato para las tareas siguientes (RNF-17):
// - Atributo data-estado-audio en #grabador-audio-relevamiento:
//   "inactivo" | "solicitando-permiso" | "grabando" | "preparando" | "pendiente"
// - Eventos personalizados disparados sobre #grabador-audio-relevamiento (bubbles: true):
//   "eop:audio-grabacion-iniciada", "eop:audio-grabacion-preparada",
//   "eop:audio-grabacion-descartada", "eop:audio-grabacion-error"
// - API en window.eopGrabadorAudioRelevamiento:
//   obtenerAudioPreparado(), obtenerEstado(), tieneAudioPendiente(),
//   estaGrabando(), limpiarAudioPreparado()
//
// Va entre llaves para que sus nombres no choquen con otros scripts de la pantalla.
{
    const contenedorGrabador = document.querySelector("[data-grabador-audio]");
    const botonIniciar = document.querySelector("[data-grabador-iniciar]");

    if (contenedorGrabador && botonIniciar) {
        const presupuestoId = Number.parseInt(contenedorGrabador.dataset.presupuestoId || "0", 10);
        const tamanioMaximoPorDefecto = 25 * 1024 * 1024;
        const tamanioLeido = Number.parseInt(contenedorGrabador.dataset.tamanioMaximoBytes || "", 10);
        const tamanioMaximoBytes = Number.isFinite(tamanioLeido) && tamanioLeido > 0
            ? tamanioLeido
            : tamanioMaximoPorDefecto;
        const tamanioMaximoMbTexto = contenedorGrabador.dataset.tamanioMaximoMb || "25";

        // Margen de seguridad para detener la grabación antes de superar el tope técnico de 25 MB.
        // Así el último fragmento que libera MediaRecorder al detenerse entra dentro del límite.
        const margenSeguridadBytes = Math.min(256 * 1024, Math.floor(tamanioMaximoBytes * 0.05));
        const umbralDetencionPreventivaBytes = Math.max(1, tamanioMaximoBytes - margenSeguridadBytes);

        // Formatos de grabación compatibles con RF-07 (MP3, M4A, WAV y WEBM), ordenados por
        // compatibilidad en escritorio, Android (WEBM/Opus) e iOS/macOS Safari (MP4/AAC -> M4A).
        const formatosCandidatos = [
            { mimeType: "audio/webm;codecs=opus", tipoBase: "audio/webm", extension: "webm", etiqueta: "WEBM" },
            { mimeType: "audio/webm", tipoBase: "audio/webm", extension: "webm", etiqueta: "WEBM" },
            { mimeType: "audio/mp4;codecs=mp4a.40.2", tipoBase: "audio/mp4", extension: "m4a", etiqueta: "M4A" },
            { mimeType: "audio/mp4", tipoBase: "audio/mp4", extension: "m4a", etiqueta: "M4A" },
            { mimeType: "audio/mpeg", tipoBase: "audio/mpeg", extension: "mp3", etiqueta: "MP3" },
            { mimeType: "audio/wav", tipoBase: "audio/wav", extension: "wav", etiqueta: "WAV" }
        ];

        // Elementos del botón principal del panel «Relevamiento».
        const spinnerBoton = botonIniciar.querySelector("[data-grabador-spinner]");
        const iconoBoton = botonIniciar.querySelector("[data-grabador-icono]");
        const textoBoton = botonIniciar.querySelector("[data-grabador-texto-boton]");

        // Bloques internos del grabador.
        const bloqueMensaje = contenedorGrabador.querySelector("[data-grabador-mensaje]");
        const iconoMensaje = contenedorGrabador.querySelector("[data-grabador-mensaje-icono]");
        const tituloMensaje = contenedorGrabador.querySelector("[data-grabador-mensaje-titulo]");
        const textoMensaje = contenedorGrabador.querySelector("[data-grabador-mensaje-texto]");
        const botonCerrarMensaje = contenedorGrabador.querySelector("[data-grabador-cerrar-mensaje]");

        const bloqueProcesando = contenedorGrabador.querySelector("[data-grabador-procesando]");
        const tituloProcesando = contenedorGrabador.querySelector("[data-grabador-procesando-titulo]");
        const textoProcesando = contenedorGrabador.querySelector("[data-grabador-procesando-texto]");

        const bloqueActivo = contenedorGrabador.querySelector("[data-grabador-activo]");
        const textoTiempo = contenedorGrabador.querySelector("[data-grabador-tiempo]");
        const textoTamanioVivo = contenedorGrabador.querySelector("[data-grabador-tamanio-vivo]");
        const textoFormatoVivo = contenedorGrabador.querySelector("[data-grabador-formato-vivo]");
        const botonCancelar = contenedorGrabador.querySelector("[data-grabador-cancelar]");
        const botonDetener = contenedorGrabador.querySelector("[data-grabador-detener]");

        const bloquePreparado = contenedorGrabador.querySelector("[data-grabador-preparado]");
        const textoNombre = contenedorGrabador.querySelector("[data-grabador-nombre]");
        const textoFormato = contenedorGrabador.querySelector("[data-grabador-formato]");
        const textoDuracion = contenedorGrabador.querySelector("[data-grabador-duracion]");
        const textoTamanio = contenedorGrabador.querySelector("[data-grabador-tamanio]");
        const reproductorAudio = contenedorGrabador.querySelector("[data-grabador-reproductor]");
        const botonDescartar = contenedorGrabador.querySelector("[data-grabador-descartar]");

        const regionAnuncio = contenedorGrabador.querySelector("[data-grabador-anuncio]");

        // Estado interno del grabador.
        let estadoActual = "inactivo";
        let flujoAudioActual = null;
        let grabadorActual = null;
        let formatoEnUso = null;
        let fragmentosAudio = [];
        let bytesAcumulados = 0;
        let instanteInicioMs = 0;
        let temporizadorCronometro = null;
        let cancelacionSolicitada = false;
        let detenidaPorLimite = false;
        let interrumpidaPorMicrofono = false;
        let paginaCerrandose = false;
        let audioPreparadoActual = null;
        let urlVistaPreviaActual = null;

        // -------------------------------------------------------------------------------------
        // Funciones de formato y compatibilidad
        // -------------------------------------------------------------------------------------

        function formatearDosDigitos(numero) {
            if (numero < 10) {
                return "0" + numero;
            }

            return String(numero);
        }

        function formatearDuracion(segundosTotales) {
            const segundosSeguros = Math.max(0, Math.floor(segundosTotales));
            const horas = Math.floor(segundosSeguros / 3600);
            const minutos = Math.floor((segundosSeguros % 3600) / 60);
            const segundos = segundosSeguros % 60;

            if (horas > 0) {
                return horas + ":" + formatearDosDigitos(minutos) + ":" + formatearDosDigitos(segundos);
            }

            return formatearDosDigitos(minutos) + ":" + formatearDosDigitos(segundos);
        }

        // Usa la misma regla visual que TamanioDeArchivo.cs (coma decimal y un decimal si hace falta).
        function formatearTamanio(bytes) {
            const bytesPorKilobyte = 1024;
            const bytesPorMegabyte = 1024 * 1024;

            if (bytes < bytesPorKilobyte) {
                return bytes + " B";
            }

            if (bytes < bytesPorMegabyte) {
                const kb = Math.round((bytes / bytesPorKilobyte) * 10) / 10;
                return String(kb).replace(".", ",") + " KB";
            }

            const mb = Math.round((bytes / bytesPorMegabyte) * 10) / 10;
            return String(mb).replace(".", ",") + " MB";
        }

        function construirNombreArchivo(extension) {
            const ahora = new Date();
            const anio = ahora.getFullYear();
            const mes = formatearDosDigitos(ahora.getMonth() + 1);
            const dia = formatearDosDigitos(ahora.getDate());
            const hora = formatearDosDigitos(ahora.getHours());
            const minuto = formatearDosDigitos(ahora.getMinutes());
            const segundo = formatearDosDigitos(ahora.getSeconds());

            return "relevamiento-" + anio + mes + dia + "-" + hora + minuto + segundo + "." + extension;
        }

        // Traduce un tipo MIME del navegador a uno de los cuatro formatos admitidos por RF-07.
        // Devuelve null si el formato no pertenece al conjunto admitido (MP3, M4A, WAV o WEBM).
        function resolverFormatoPorMime(tipoMime) {
            if (!tipoMime) {
                return null;
            }

            const tipoNormalizado = tipoMime.split(";")[0].trim().toLowerCase();

            if (tipoNormalizado === "audio/webm") {
                return { tipoBase: "audio/webm", extension: "webm", etiqueta: "WEBM" };
            }

            if (tipoNormalizado === "audio/mp4"
                || tipoNormalizado === "audio/x-m4a"
                || tipoNormalizado === "audio/m4a"
                || tipoNormalizado === "audio/aac") {
                return { tipoBase: "audio/mp4", extension: "m4a", etiqueta: "M4A" };
            }

            if (tipoNormalizado === "audio/mpeg" || tipoNormalizado === "audio/mp3") {
                return { tipoBase: "audio/mpeg", extension: "mp3", etiqueta: "MP3" };
            }

            if (tipoNormalizado === "audio/wav"
                || tipoNormalizado === "audio/x-wav"
                || tipoNormalizado === "audio/wave") {
                return { tipoBase: "audio/wav", extension: "wav", etiqueta: "WAV" };
            }

            return null;
        }

        function seleccionarFormatoCompatible() {
            if (typeof window.MediaRecorder !== "function") {
                return null;
            }

            if (typeof window.MediaRecorder.isTypeSupported !== "function") {
                return null;
            }

            for (const candidato of formatosCandidatos) {
                if (window.MediaRecorder.isTypeSupported(candidato.mimeType)) {
                    return candidato;
                }
            }

            return null;
        }

        function crearArchivoDeAudio(blob, nombreArchivo, tipoMime) {
            try {
                return new File([blob], nombreArchivo, {
                    type: tipoMime,
                    lastModified: Date.now()
                });
            } catch {
                // En navegadores móviles antiguos sin constructor File, el Blob sigue siendo utilizable.
                return blob;
            }
        }

        // -------------------------------------------------------------------------------------
        // Manejo de interfaz, mensajes y eventos
        // -------------------------------------------------------------------------------------

        function emitirEvento(nombreEvento, detalle) {
            contenedorGrabador.dispatchEvent(new CustomEvent(nombreEvento, {
                bubbles: true,
                detail: detalle
            }));
        }

        function anunciarParaLector(texto) {
            if (!regionAnuncio) {
                return;
            }

            regionAnuncio.textContent = "";
            window.setTimeout(() => {
                regionAnuncio.textContent = texto;
            }, 30);
        }

        function actualizarVisibilidadContenedor() {
            const hayMensajeVisible = !bloqueMensaje.classList.contains("d-none");
            const debeMostrarse = estadoActual !== "inactivo" || hayMensajeVisible;

            contenedorGrabador.classList.toggle("d-none", !debeMostrarse);
        }

        function ocultarMensaje() {
            bloqueMensaje.classList.add("d-none");
            bloqueMensaje.classList.remove("mensaje-error", "mensaje-advertencia");
            tituloMensaje.textContent = "";
            textoMensaje.textContent = "";
            actualizarVisibilidadContenedor();
        }

        function mostrarMensaje(tipo, titulo, texto, enfocar) {
            bloqueMensaje.classList.remove("mensaje-error", "mensaje-advertencia", "d-none");

            if (tipo === "advertencia") {
                bloqueMensaje.classList.add("mensaje-advertencia");
                iconoMensaje.className = "bi bi-exclamation-triangle";
            } else {
                bloqueMensaje.classList.add("mensaje-error");
                iconoMensaje.className = "bi bi-x-octagon";
            }

            tituloMensaje.textContent = titulo;
            textoMensaje.textContent = texto;
            actualizarVisibilidadContenedor();

            if (enfocar) {
                bloqueMensaje.focus();
            }
        }

        function mostrarErrorDeGrabacion(codigo, titulo, texto) {
            mostrarMensaje("error", titulo, texto, true);
            emitirEvento("eop:audio-grabacion-error", {
                presupuestoId: presupuestoId,
                codigo: codigo,
                mensaje: texto
            });
        }

        function actualizarBotonPrincipal() {
            const solicitando = estadoActual === "solicitando-permiso";
            const preparando = estadoActual === "preparando";
            const mostrarSpinner = solicitando || preparando;

            botonIniciar.disabled = estadoActual !== "inactivo";
            spinnerBoton.classList.toggle("d-none", !mostrarSpinner);
            iconoBoton.classList.toggle("d-none", mostrarSpinner);

            if (solicitando) {
                textoBoton.textContent = "Activando micrófono…";
            } else if (estadoActual === "grabando") {
                textoBoton.textContent = "Grabando…";
            } else if (preparando) {
                textoBoton.textContent = "Preparando audio…";
            } else {
                textoBoton.textContent = "Grabar audio";
            }
        }

        function establecerEstado(nuevoEstado) {
            estadoActual = nuevoEstado;
            contenedorGrabador.dataset.estadoAudio = nuevoEstado;

            bloqueProcesando.classList.toggle(
                "d-none",
                nuevoEstado !== "solicitando-permiso" && nuevoEstado !== "preparando");
            bloqueActivo.classList.toggle("d-none", nuevoEstado !== "grabando");
            bloquePreparado.classList.toggle("d-none", nuevoEstado !== "pendiente");

            if (nuevoEstado === "solicitando-permiso") {
                tituloProcesando.textContent = "Solicitando acceso al micrófono…";
                textoProcesando.textContent = "Aceptá el permiso en tu navegador para empezar a grabar.";
            } else if (nuevoEstado === "preparando") {
                tituloProcesando.textContent = "Preparando la grabación…";
                textoProcesando.textContent = "Estamos cerrando el audio para dejarlo pendiente de transcripción.";
            }

            if (nuevoEstado === "grabando") {
                botonDetener.disabled = false;
                botonCancelar.disabled = false;
            }

            actualizarBotonPrincipal();
            actualizarVisibilidadContenedor();
        }

        function actualizarIndicadoresEnVivo() {
            const segundosTranscurridos = (Date.now() - instanteInicioMs) / 1000;
            textoTiempo.textContent = formatearDuracion(segundosTranscurridos);
            textoTamanioVivo.textContent =
                formatearTamanio(bytesAcumulados) + " / " + tamanioMaximoMbTexto + " MB";

            if (formatoEnUso) {
                textoFormatoVivo.textContent = "· " + formatoEnUso.etiqueta;
            } else {
                textoFormatoVivo.textContent = "";
            }
        }

        // -------------------------------------------------------------------------------------
        // Liberación de recursos (micrófono, temporizador y vista previa)
        // -------------------------------------------------------------------------------------

        function detenerTemporizador() {
            if (temporizadorCronometro !== null) {
                window.clearInterval(temporizadorCronometro);
                temporizadorCronometro = null;
            }
        }

        // Siempre detenemos todas las pistas del micrófono al terminar, cancelar o fallar, para
        // apagar el indicador del navegador y no dejar el dispositivo ocupado en celulares.
        function detenerPistasDeAudio(flujo) {
            if (!flujo) {
                return;
            }

            const pistas = flujo.getTracks();
            for (const pista of pistas) {
                try {
                    pista.stop();
                } catch {
                    // Ignoramos errores al liberar una pista que el sistema ya cerró.
                }
            }
        }

        function liberarVistaPrevia() {
            if (reproductorAudio) {
                reproductorAudio.pause();
                reproductorAudio.removeAttribute("src");
                reproductorAudio.load();
            }

            if (urlVistaPreviaActual !== null) {
                URL.revokeObjectURL(urlVistaPreviaActual);
                urlVistaPreviaActual = null;
            }
        }

        function limpiarRecursosDeGrabacion() {
            detenerTemporizador();
            detenerPistasDeAudio(flujoAudioActual);
            flujoAudioActual = null;
            grabadorActual = null;
            formatoEnUso = null;
            fragmentosAudio = [];
            bytesAcumulados = 0;
        }

        function traducirErrorDeMicrofono(error) {
            const nombreError = error && error.name ? error.name : "";

            if (nombreError === "NotAllowedError" || nombreError === "PermissionDeniedError") {
                return {
                    codigo: "permiso-denegado",
                    titulo: "No se otorgó permiso para usar el micrófono.",
                    texto: "Habilitá el acceso al micrófono en la configuración de tu navegador y volvé a intentarlo. Mientras tanto podés seguir registrando el relevamiento por texto."
                };
            }

            if (nombreError === "NotFoundError" || nombreError === "DevicesNotFoundError") {
                return {
                    codigo: "sin-microfono",
                    titulo: "No se encontró un micrófono disponible.",
                    texto: "Verificá que tu dispositivo tenga un micrófono conectado o habilitado y volvé a intentarlo."
                };
            }

            if (nombreError === "NotReadableError" || nombreError === "TrackStartError") {
                return {
                    codigo: "microfono-ocupado",
                    titulo: "No se pudo usar el micrófono.",
                    texto: "El micrófono puede estar siendo utilizado por otra aplicación o bloqueado por el sistema. Cerrá otras aplicaciones que lo usen y volvé a intentarlo."
                };
            }

            if (nombreError === "OverconstrainedError" || nombreError === "ConstraintNotSatisfiedError") {
                return {
                    codigo: "configuracion-incompatible",
                    titulo: "El dispositivo no admite la configuración de grabación.",
                    texto: "No se pudo abrir el micrófono con las opciones disponibles en este navegador."
                };
            }

            if (nombreError === "SecurityError") {
                return {
                    codigo: "contexto-inseguro",
                    titulo: "El navegador bloqueó el acceso al micrófono.",
                    texto: "Verificá que la aplicación esté abierta mediante HTTPS y que el navegador permita el uso del micrófono."
                };
            }

            if (nombreError === "AbortError") {
                return {
                    codigo: "acceso-interrumpido",
                    titulo: "Se interrumpió el acceso al micrófono.",
                    texto: "El dispositivo canceló la solicitud antes de iniciar la grabación. Volvé a intentarlo."
                };
            }

            return {
                codigo: "error-desconocido",
                titulo: "No se pudo iniciar la grabación de audio.",
                texto: "Ocurrió un problema inesperado al acceder al micrófono. Volvé a intentarlo o registrá las observaciones por texto."
            };
        }

        // -------------------------------------------------------------------------------------
        // Flujo principal de grabación (iniciar, detener, cancelar y quitar)
        // -------------------------------------------------------------------------------------

        function solicitarFlujoDeAudio() {
            // Solicitamos mejoras básicas para voz; si un dispositivo rechaza esas opciones,
            // reintentamos con { audio: true } para maximizar compatibilidad móvil.
            const restriccionesConMejoras = {
                audio: {
                    echoCancellation: true,
                    noiseSuppression: true,
                    autoGainControl: true
                }
            };

            return navigator.mediaDevices.getUserMedia(restriccionesConMejoras).catch((error) => {
                const nombre = error && error.name ? error.name : "";
                if (nombre === "OverconstrainedError"
                    || nombre === "ConstraintNotSatisfiedError"
                    || nombre === "TypeError") {
                    return navigator.mediaDevices.getUserMedia({ audio: true });
                }

                throw error;
            });
        }

        function crearGrabadorMedia(flujo, formatoCandidato) {
            if (formatoCandidato) {
                try {
                    return new window.MediaRecorder(flujo, { mimeType: formatoCandidato.mimeType });
                } catch {
                    // Si el constructor rechaza las opciones explícitas en algún navegador,
                    // intentamos sin opciones y validamos el tipo MIME resultante.
                }
            }

            return new window.MediaRecorder(flujo);
        }

        function iniciarGrabacion() {
            if (estadoActual !== "inactivo") {
                return;
            }

            ocultarMensaje();

            // Gancho de protección para S6-T03/S6-T04: si ya hay un audio pendiente gestionado
            // fuera del grabador local, no permitimos incorporar otro (RF-07 / US-004).
            if (contenedorGrabador.dataset.audioExternoPendiente === "true") {
                mostrarErrorDeGrabacion(
                    "audio-ya-pendiente",
                    "Ya existe un audio pendiente de transcripción.",
                    "Transcribí o quitá el audio actual antes de grabar uno nuevo.");
                return;
            }

            // RNF-9: los navegadores exigen un contexto seguro (HTTPS o localhost) para el micrófono.
            if (window.isSecureContext === false) {
                mostrarErrorDeGrabacion(
                    "contexto-no-seguro",
                    "Se requiere una conexión segura (HTTPS) para grabar audio.",
                    "Abrí la aplicación mediante HTTPS para usar el micrófono. Mientras tanto podés escribir las observaciones del relevamiento.");
                return;
            }

            const tieneGetUserMedia = Boolean(
                navigator.mediaDevices && typeof navigator.mediaDevices.getUserMedia === "function");
            const tieneMediaRecorder = typeof window.MediaRecorder === "function";

            if (!tieneGetUserMedia || !tieneMediaRecorder) {
                mostrarErrorDeGrabacion(
                    "navegador-no-compatible",
                    "Tu navegador o dispositivo no admite la grabación directa de audio.",
                    "Probá con un navegador moderno actualizado (Chrome, Edge, Firefox o Safari) o registrá las observaciones por texto.");
                return;
            }

            const formatoCandidato = seleccionarFormatoCompatible();

            cancelacionSolicitada = false;
            detenidaPorLimite = false;
            interrumpidaPorMicrofono = false;
            fragmentosAudio = [];
            bytesAcumulados = 0;

            establecerEstado("solicitando-permiso");

            // Llamamos a getUserMedia de forma inmediata dentro del clic para respetar la
            // restricción de gesto de usuario en Safari (iOS y macOS).
            solicitarFlujoDeAudio()
                .then((flujo) => {
                    if (paginaCerrandose || estadoActual !== "solicitando-permiso") {
                        detenerPistasDeAudio(flujo);
                        return;
                    }

                    configurarYArrancarGrabador(flujo, formatoCandidato);
                })
                .catch((error) => {
                    limpiarRecursosDeGrabacion();
                    establecerEstado("inactivo");

                    const detalle = traducirErrorDeMicrofono(error);
                    mostrarErrorDeGrabacion(detalle.codigo, detalle.titulo, detalle.texto);
                });
        }

        function configurarYArrancarGrabador(flujo, formatoCandidato) {
            let grabador;
            try {
                grabador = crearGrabadorMedia(flujo, formatoCandidato);
            } catch {
                detenerPistasDeAudio(flujo);
                establecerEstado("inactivo");
                mostrarErrorDeGrabacion(
                    "error-inicializar-grabador",
                    "No se pudo preparar la grabación en este navegador.",
                    "El navegador no permitió iniciar el grabador de audio. Podés seguir registrando el relevamiento por texto.");
                return;
            }

            // Comprobamos que el formato elegido por el navegador esté dentro de RF-07.
            let formatoResuelto = formatoCandidato;
            if (grabador.mimeType) {
                const formatoDelGrabador = resolverFormatoPorMime(grabador.mimeType);
                if (formatoDelGrabador) {
                    formatoResuelto = formatoDelGrabador;
                } else {
                    detenerPistasDeAudio(flujo);
                    establecerEstado("inactivo");
                    mostrarErrorDeGrabacion(
                        "formato-no-admitido",
                        "Este navegador no admite los formatos de grabación requeridos.",
                        "Los formatos admitidos por el sistema son MP3, M4A, WAV y WEBM. Probá con otro navegador compatible o registrá el relevamiento por texto.");
                    return;
                }
            }

            flujoAudioActual = flujo;
            grabadorActual = grabador;
            formatoEnUso = formatoResuelto;

            // Si en un celular entra una llamada o se desconecta el micrófono, detenemos
            // limpiamente para conservar lo grabado hasta ese instante.
            const pistasDeAudio = flujo.getAudioTracks();
            for (const pista of pistasDeAudio) {
                pista.addEventListener("ended", () => {
                    if (estadoActual === "grabando" && !cancelacionSolicitada) {
                        interrumpidaPorMicrofono = true;
                        detenerGrabacion();
                    }
                });
            }

            grabador.addEventListener("dataavailable", (evento) => {
                if (cancelacionSolicitada) {
                    return;
                }

                if (evento.data && evento.data.size > 0) {
                    fragmentosAudio.push(evento.data);
                    bytesAcumulados = bytesAcumulados + evento.data.size;

                    if (estadoActual === "grabando") {
                        actualizarIndicadoresEnVivo();

                        if (bytesAcumulados >= umbralDetencionPreventivaBytes && !detenidaPorLimite) {
                            detenidaPorLimite = true;
                            detenerGrabacion();
                        }
                    }
                }
            });

            grabador.addEventListener("error", () => {
                if (cancelacionSolicitada) {
                    return;
                }

                limpiarRecursosDeGrabacion();
                establecerEstado("inactivo");
                mostrarErrorDeGrabacion(
                    "error-durante-grabacion",
                    "La grabación se interrumpió por un error del navegador.",
                    "El audio no pudo completarse. Volvé a intentarlo o registrá las observaciones por texto.");
            });

            grabador.addEventListener("stop", () => {
                finalizarGrabacion(grabador.mimeType);
            });

            try {
                // Pedimos fragmentos cada 1 segundo para actualizar el tamaño en vivo y controlar
                // el límite técnico de 25 MB mientras se graba.
                grabador.start(1000);
            } catch {
                try {
                    grabador.start();
                } catch {
                    limpiarRecursosDeGrabacion();
                    establecerEstado("inactivo");
                    mostrarErrorDeGrabacion(
                        "error-iniciar-captura",
                        "No se pudo iniciar la captura de audio.",
                        "El navegador rechazó el inicio de la grabación. Volvé a intentarlo.");
                    return;
                }
            }

            instanteInicioMs = Date.now();
            establecerEstado("grabando");
            actualizarIndicadoresEnVivo();
            anunciarParaLector("Grabación de audio iniciada.");
            botonDetener.focus();

            emitirEvento("eop:audio-grabacion-iniciada", {
                presupuestoId: presupuestoId,
                formato: formatoEnUso ? formatoEnUso.etiqueta : ""
            });

            temporizadorCronometro = window.setInterval(() => {
                if (estadoActual === "grabando") {
                    actualizarIndicadoresEnVivo();
                }
            }, 500);
        }

        function detenerGrabacion() {
            if (estadoActual !== "grabando" || !grabadorActual) {
                return;
            }

            detenerTemporizador();
            botonDetener.disabled = true;
            botonCancelar.disabled = true;
            establecerEstado("preparando");

            if (grabadorActual.state !== "inactive") {
                try {
                    grabadorActual.stop();
                } catch {
                    limpiarRecursosDeGrabacion();
                    establecerEstado("inactivo");
                    mostrarErrorDeGrabacion(
                        "error-al-detener",
                        "No se pudo cerrar la grabación correctamente.",
                        "Volvé a intentarlo para grabar un nuevo audio.");
                }
            } else {
                finalizarGrabacion(grabadorActual.mimeType);
            }
        }

        function cancelarGrabacion() {
            if (estadoActual !== "grabando") {
                return;
            }

            cancelacionSolicitada = true;
            detenerTemporizador();

            if (grabadorActual && grabadorActual.state !== "inactive") {
                try {
                    grabadorActual.stop();
                } catch {
                    // Ya marcamos cancelacionSolicitada; igual limpiamos abajo.
                }
            }

            limpiarRecursosDeGrabacion();
            ocultarMensaje();
            establecerEstado("inactivo");
            anunciarParaLector("Grabación cancelada.");
            botonIniciar.focus();
        }

        function finalizarGrabacion(mimeTypeDelGrabador) {
            if (cancelacionSolicitada) {
                limpiarRecursosDeGrabacion();
                return;
            }

            const fragmentosCapturados = fragmentosAudio.slice();
            const duracionSegundos = Math.max(1, Math.round((Date.now() - instanteInicioMs) / 1000));
            const formatoPrevio = formatoEnUso;
            const fueDetenidaPorLimite = detenidaPorLimite;
            const fueInterrumpidaPorMicrofono = interrumpidaPorMicrofono;

            limpiarRecursosDeGrabacion();

            if (fragmentosCapturados.length === 0) {
                establecerEstado("inactivo");
                mostrarErrorDeGrabacion(
                    "grabacion-vacia",
                    "La grabación no capturó audio.",
                    "No se registró sonido antes de detener la grabación. Volvé a intentarlo hablando cerca del micrófono.");
                return;
            }

            const primerTipoFragmento = fragmentosCapturados[0].type || "";
            const tipoDetectado = mimeTypeDelGrabador
                || primerTipoFragmento
                || (formatoPrevio ? formatoPrevio.tipoBase : "");
            const formatoFinal = resolverFormatoPorMime(tipoDetectado) || formatoPrevio;

            if (!formatoFinal) {
                establecerEstado("inactivo");
                mostrarErrorDeGrabacion(
                    "formato-no-admitido",
                    "El audio grabado quedó en un formato no admitido.",
                    "Los formatos admitidos por el sistema son MP3, M4A, WAV y WEBM. Probá con otro navegador compatible.");
                return;
            }

            const blobFinal = new Blob(fragmentosCapturados, { type: formatoFinal.tipoBase });

            if (blobFinal.size === 0) {
                establecerEstado("inactivo");
                mostrarErrorDeGrabacion(
                    "grabacion-vacia",
                    "La grabación no capturó audio.",
                    "El archivo resultante quedó vacío. Volvé a intentarlo.");
                return;
            }

            if (blobFinal.size > tamanioMaximoBytes) {
                establecerEstado("inactivo");
                mostrarErrorDeGrabacion(
                    "tamanio-excedido",
                    "La grabación superó el límite técnico de " + tamanioMaximoMbTexto + " MB.",
                    "El audio excede el máximo admitido para la transcripción y no se pudo preparar. Grabá un audio más corto.");
                return;
            }

            const nombreArchivo = construirNombreArchivo(formatoFinal.extension);
            const archivoPreparado = crearArchivoDeAudio(blobFinal, nombreArchivo, formatoFinal.tipoBase);

            liberarVistaPrevia();
            urlVistaPreviaActual = URL.createObjectURL(blobFinal);

            audioPreparadoActual = {
                presupuestoId: presupuestoId,
                archivo: archivoPreparado,
                blob: blobFinal,
                nombreArchivo: nombreArchivo,
                tipoMime: formatoFinal.tipoBase,
                extension: formatoFinal.extension,
                etiquetaFormato: formatoFinal.etiqueta,
                duracionSegundos: duracionSegundos,
                tamanioBytes: blobFinal.size,
                detenidaPorLimite: fueDetenidaPorLimite
            };

            textoNombre.textContent = nombreArchivo;
            textoFormato.textContent = formatoFinal.etiqueta;
            textoDuracion.textContent = formatearDuracion(duracionSegundos);
            textoTamanio.textContent = formatearTamanio(blobFinal.size);
            reproductorAudio.src = urlVistaPreviaActual;

            establecerEstado("pendiente");

            if (fueDetenidaPorLimite) {
                mostrarMensaje(
                    "advertencia",
                    "La grabación alcanzó el límite técnico de " + tamanioMaximoMbTexto + " MB.",
                    "Se detuvo automáticamente para que el audio pueda transcribirse. El archivo quedó preparado como pendiente de transcripción.",
                    false);
            } else if (fueInterrumpidaPorMicrofono) {
                mostrarMensaje(
                    "advertencia",
                    "El micrófono se desconectó durante la grabación.",
                    "Se conservó el audio capturado hasta ese momento y quedó preparado como pendiente de transcripción.",
                    false);
            }

            anunciarParaLector("Grabación finalizada. El audio quedó pendiente de transcripción.");
            reproductorAudio.focus();

            emitirEvento("eop:audio-grabacion-preparada", audioPreparadoActual);
        }

        function descartarAudioPreparado(devolverFoco) {
            if (estadoActual !== "pendiente" && audioPreparadoActual === null) {
                return;
            }

            liberarVistaPrevia();
            audioPreparadoActual = null;
            ocultarMensaje();
            establecerEstado("inactivo");
            anunciarParaLector("Audio pendiente quitado.");

            emitirEvento("eop:audio-grabacion-descartada", {
                presupuestoId: presupuestoId
            });

            if (devolverFoco) {
                botonIniciar.focus();
            }
        }

        // -------------------------------------------------------------------------------------
        // Eventos de los controles y del ciclo de vida de la página
        // -------------------------------------------------------------------------------------

        botonIniciar.addEventListener("click", () => {
            iniciarGrabacion();
        });

        botonDetener.addEventListener("click", () => {
            detenerGrabacion();
        });

        botonCancelar.addEventListener("click", () => {
            cancelarGrabacion();
        });

        botonDescartar.addEventListener("click", () => {
            descartarAudioPreparado(true);
        });

        botonCerrarMensaje.addEventListener("click", () => {
            ocultarMensaje();
            if (estadoActual === "inactivo") {
                botonIniciar.focus();
            }
        });

        // Si el usuario cierra o recarga la pestaña mientras graba o tiene un audio preparado en
        // memoria, pedimos la advertencia nativa del navegador para evitar que lo pierda sin aviso.
        window.addEventListener("beforeunload", (evento) => {
            if (estadoActual === "grabando"
                || estadoActual === "preparando"
                || estadoActual === "pendiente") {
                evento.preventDefault();
                evento.returnValue = "";
            }
        });

        // Al descargar la página liberamos el micrófono y la URL temporal sin dejar recursos abiertos.
        window.addEventListener("pagehide", () => {
            paginaCerrandose = true;
            cancelacionSolicitada = true;
            limpiarRecursosDeGrabacion();
            liberarVistaPrevia();
        });

        // Exponemos un contrato simple para que S6-T04 (audios temporales) y S6-T05 (transcripción)
        // puedan leer o limpiar el audio preparado sin acoplarse a detalles internos de este script.
        window.eopGrabadorAudioRelevamiento = {
            obtenerAudioPreparado: () => {
                return audioPreparadoActual;
            },
            obtenerEstado: () => {
                return estadoActual;
            },
            tieneAudioPendiente: () => {
                return estadoActual === "pendiente" && audioPreparadoActual !== null;
            },
            estaGrabando: () => {
                return estadoActual === "grabando";
            },
            limpiarAudioPreparado: () => {
                descartarAudioPreparado(false);
            }
        };
    }
}
