const formularioPdf = document.getElementById("formulario-pdf");
const botonValidarPdf = document.getElementById("boton-validar-pdf");

if (formularioPdf && botonValidarPdf) {
    const textoOriginal = botonValidarPdf.innerHTML;

    formularioPdf.addEventListener("submit", function (evento) {

        // Evitamos que el usuario envíe el formulario dos veces.
        if (botonValidarPdf.disabled) {
            evento.preventDefault();
            return;
        }

        mostrarProcesando(botonValidarPdf, "Validando PDF...");
    });

    // Si el usuario vuelve con el botón Atrás del navegador,
    // restauramos el botón a su estado original.
    window.addEventListener("pageshow", function () {
        botonValidarPdf.disabled = false;
        botonValidarPdf.innerHTML = textoOriginal;
    });
}