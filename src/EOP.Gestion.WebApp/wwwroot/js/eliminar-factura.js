// US-049: comportamiento de los diálogos para eliminar una factura desde la ficha del proyecto.
// Hay uno por factura y solo existen si el usuario puede eliminarlas.
document.querySelectorAll("[data-dialogo-eliminar-factura]").forEach(function (dialogo) {
    const formulario = dialogo.querySelector("form");
    const botonCancelar = dialogo.querySelector("[data-boton-cancelar]");
    const botonConfirmar = dialogo.querySelector("[data-boton-confirmar]");
    const textoOriginalDelBoton = botonConfirmar.textContent;

    // La guía de diseño pide que en las confirmaciones el foco arranque en «Cancelar».
    dialogo.addEventListener("shown.bs.modal", function () {
        botonCancelar.focus();
    });

    // RNF-20: mientras se elimina, se ve que está en curso y no se puede enviar dos veces.
    formulario.addEventListener("submit", function () {
        // mostrarProcesando está en site.js.
        mostrarProcesando(botonConfirmar, "Eliminando…");
        botonCancelar.disabled = true;
    });

    // Si se vuelve con el botón Atrás, el navegador puede restaurar la página con el botón
    // todavía deshabilitado, así que lo reponemos.
    window.addEventListener("pageshow", function () {
        quitarProcesando(botonConfirmar, textoOriginalDelBoton);
        botonCancelar.disabled = false;
    });
});
