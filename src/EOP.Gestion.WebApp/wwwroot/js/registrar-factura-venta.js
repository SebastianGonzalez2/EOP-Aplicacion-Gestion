const formularioFacturaVenta = document.getElementById(
    "formulario-registrar-factura"
);

if (formularioFacturaVenta) {

    const zonaPdf = document.getElementById("zona-pdf-factura");

    const campoArchivo = formularioFacturaVenta.querySelector(
        "input[type=file]"
    );

    const botonGuardar = formularioFacturaVenta.querySelector(
        "button[type=submit]"
    );

    const contenidoOriginalDelBoton = botonGuardar.innerHTML;
    const estadoOriginalDelBoton = botonGuardar.disabled;

    // Permitimos arrastrar el PDF sobre la zona de selección.
    zonaPdf.addEventListener("dragover", function (evento) {
        evento.preventDefault();
        zonaPdf.classList.add("border-success");
    });

    zonaPdf.addEventListener("dragleave", function () {
        zonaPdf.classList.remove("border-success");
    });

    zonaPdf.addEventListener("drop", function (evento) {
        evento.preventDefault();

        zonaPdf.classList.remove("border-success");

        const archivos = evento.dataTransfer.files;

        if (archivos.length !== 1) {
            campoArchivo.value = "";
            campoArchivo.setCustomValidity(
                "Seleccioná un único archivo PDF."
            );

            campoArchivo.reportValidity();
            return;
        }

        // Asociamos el archivo arrastrado al campo del formulario.
        campoArchivo.files = archivos;

        campoArchivo.dispatchEvent(
            new Event("change", { bubbles: true })
        );
    });

    campoArchivo.addEventListener("change", function () {
        campoArchivo.setCustomValidity("");
    });

    // Mostramos que el formulario se está procesando
    // y evitamos envíos repetidos.
    formularioFacturaVenta.addEventListener("submit", function (evento) {
        setTimeout(function () {
            if (evento.defaultPrevented) {
                return;
            }

            mostrarProcesando(botonGuardar, "Procesando…");
        }, 0);
    });

    // Restauramos el estado original al volver a la página.
    window.addEventListener("pageshow", function () {
        botonGuardar.disabled = estadoOriginalDelBoton;
        botonGuardar.innerHTML = contenidoOriginalDelBoton;
    });
}