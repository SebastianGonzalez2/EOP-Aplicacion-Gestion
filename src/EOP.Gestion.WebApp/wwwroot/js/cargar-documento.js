// US-033 (RNF-19 y RNF-20): mientras el archivo viaja al servidor, mostramos que se está
// procesando y no dejamos enviar el formulario dos veces.
const formularioCargarDocumento = document.getElementById("formulario-cargar-documento");

if (formularioCargarDocumento) {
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
