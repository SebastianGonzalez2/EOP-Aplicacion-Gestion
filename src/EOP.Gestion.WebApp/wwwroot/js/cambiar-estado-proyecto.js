// US-030: comportamiento del diálogo «Cambiar estado» de la ficha del proyecto.
// El formulario solo existe si el usuario puede cambiar el estado.
const formularioCambiarEstado = document.getElementById("formulario-cambiar-estado");

if (formularioCambiarEstado) {
    const dialogo = document.getElementById("modal-cambiar-estado");
    const botonCancelar = formularioCambiarEstado.querySelector("[data-boton-cancelar]");
    const botonConfirmar = formularioCambiarEstado.querySelector("[data-boton-confirmar]");
    const textoOriginalDelBoton = botonConfirmar.textContent;

    // La guía de diseño pide que en las confirmaciones el foco arranque en «Cancelar».
    dialogo.addEventListener("shown.bs.modal", function () {
        botonCancelar.focus();
    });

    // RNF-20: mientras se guarda, se ve que está en curso y no se puede enviar dos veces.
    // El evento "submit" recién corre si el navegador ya aceptó el desplegable obligatorio.
    formularioCambiarEstado.addEventListener("submit", function () {
        // mostrarProcesando está en site.js.
        mostrarProcesando(botonConfirmar, "Cambiando…");
        botonCancelar.disabled = true;
    });

    // Si se vuelve con el botón Atrás, el navegador puede restaurar la página con el botón
    // todavía deshabilitado, así que lo reponemos.
    window.addEventListener("pageshow", function () {
        quitarProcesando(botonConfirmar, textoOriginalDelBoton);
        botonCancelar.disabled = false;
    });
}
