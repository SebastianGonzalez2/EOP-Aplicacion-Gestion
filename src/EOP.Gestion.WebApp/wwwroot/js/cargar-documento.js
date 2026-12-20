// US-033 (RNF-19 y RNF-20): mientras el archivo viaja al servidor, mostramos que se está
// procesando y no dejamos enviar el formulario dos veces.
const formularioCargarDocumento = document.getElementById("formulario-cargar-documento");

if (formularioCargarDocumento) {
    // jQuery Validate arma su validador cuando la página termina de cargar, así que las reglas
    // del archivo se agregan después. Es solo para avisar antes: el servidor las vuelve a aplicar.
    jQuery(function () {
        const campoArchivo = formularioCargarDocumento.querySelector("input[type=file]");
        const extensionesAdmitidas = campoArchivo.accept.split(",");
        const tamanioMaximo = Number(campoArchivo.dataset.tamanioMaximo);

        function archivoElegido() {
            return campoArchivo.files[0];
        }

        jQuery.validator.addMethod("formatoAdmitido", function () {
            if (!archivoElegido()) {
                return true;
            }

            const nombre = archivoElegido().name.toLowerCase();

            return extensionesAdmitidas.some(extension => nombre.endsWith(extension));
        });

        jQuery.validator.addMethod("archivoConContenido", function () {
            return !archivoElegido() || archivoElegido().size > 0;
        });

        jQuery.validator.addMethod("tamanioAdmitido", function () {
            return !archivoElegido() || archivoElegido().size <= tamanioMaximo;
        });

        jQuery(campoArchivo).rules("add", {
            formatoAdmitido: true,
            archivoConContenido: true,
            tamanioAdmitido: true,
            messages: {
                formatoAdmitido: campoArchivo.dataset.mensajeFormato,
                archivoConContenido: campoArchivo.dataset.mensajeVacio,
                tamanioAdmitido: campoArchivo.dataset.mensajeTamanio
            }
        });

        // Avisamos apenas se elige el archivo, sin esperar a que apriete el botón.
        campoArchivo.addEventListener("change", function () {
            jQuery(campoArchivo).valid();
        });
    });

    const botonCargar = formularioCargarDocumento.querySelector("[data-boton-cargar]");
    const contenidoOriginalDelBoton = botonCargar.innerHTML;

    formularioCargarDocumento.addEventListener("submit", function (evento) {
        // Esperamos un instante para saber si la validación del navegador frenó el envío.
        // En ese caso no hay nada procesándose y el botón tiene que quedar como estaba.
        setTimeout(function () {
            if (evento.defaultPrevented) {
                return;
            }

            // mostrarProcesando está en site.js.
            mostrarProcesando(botonCargar, "Cargando…");
        }, 0);
    });

    // Si el usuario vuelve con el botón Atrás, el navegador puede restaurar la página tal como
    // quedó. "pageshow" también corre en ese caso, así que reponemos el botón con su ícono.
    window.addEventListener("pageshow", function () {
        botonCargar.disabled = false;
        botonCargar.innerHTML = contenidoOriginalDelBoton;
    });
}
