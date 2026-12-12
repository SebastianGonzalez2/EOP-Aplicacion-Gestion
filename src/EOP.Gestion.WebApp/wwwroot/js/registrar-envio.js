// S4-T17: mostramos las opciones correspondientes
// al medio de envío que seleccionó el usuario.
// Seleccionar un medio no guarda ningún dato.

const medioEnvio = document.getElementById("medioEnvio");
const opcionesCorreo = document.getElementById("opciones-correo");
const opcionesWhatsApp = document.getElementById("opciones-whatsapp");

function actualizarMedioEnvio() {

    opcionesCorreo.classList.add("d-none");
    opcionesWhatsApp.classList.add("d-none");

    if (medioEnvio.value === "CorreoElectronico") {

        opcionesCorreo.classList.remove("d-none");

    } else if (medioEnvio.value === "WhatsApp") {

        opcionesWhatsApp.classList.remove("d-none");
    }
}

if (medioEnvio && opcionesCorreo && opcionesWhatsApp) {

    medioEnvio.addEventListener("change", actualizarMedioEnvio);

    actualizarMedioEnvio();
}