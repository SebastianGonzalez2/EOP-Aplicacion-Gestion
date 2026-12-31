const formularioModificarProyecto =
    document.getElementById("formulario-modificar-proyecto");

if (formularioModificarProyecto) {
    const botonModificar =
        formularioModificarProyecto.querySelector("[data-boton-modificar]");

    const textoOriginal = botonModificar.textContent;
    let seEstaGuardando = false;

    formularioModificarProyecto.addEventListener("submit", function (evento) {
        if (seEstaGuardando) {
            evento.preventDefault();
            return;
        }

        setTimeout(function () {
            if (evento.defaultPrevented) {
                return;
            }

            seEstaGuardando = true;
            mostrarProcesando(botonModificar, "Guardando…");
        }, 0);
    });

    window.addEventListener("pageshow", function () {
        seEstaGuardando = false;
        quitarProcesando(botonModificar, textoOriginal);
    });

    const resumenErrores =
        formularioModificarProyecto.querySelector(".validation-summary-errors");

    if (resumenErrores) {
        resumenErrores.focus();
    }
}