// S4-T16 (US-017, RNF-19): al enviar el presupuesto a revisión interna mostramos que la
// operación está en curso y evitamos que se apriete dos veces. Es solo comodidad visual:
// lo que impide un envío repetido o inválido sigue estando en el servidor.
const formularioRevisionInterna = document.getElementById("formulario-revision-interna");
const botonRevisionInterna = document.getElementById("boton-enviar-revision-interna");

if (formularioRevisionInterna && botonRevisionInterna) {
    const textoOriginal = botonRevisionInterna.innerHTML;

    // Si el servidor dejó el botón deshabilitado (faltan condiciones), tiene que seguir así.
    const estabaDeshabilitado = botonRevisionInterna.disabled;

    formularioRevisionInterna.addEventListener("submit", function (evento) {
        if (botonRevisionInterna.disabled) {
            evento.preventDefault();
            return;
        }

        // mostrarProcesando está en site.js.
        mostrarProcesando(botonRevisionInterna, "Enviando...");
    });

    // Si el usuario vuelve con el botón Atrás del navegador, dejamos el botón como estaba.
    window.addEventListener("pageshow", function () {
        botonRevisionInterna.disabled = estabaDeshabilitado;
        botonRevisionInterna.innerHTML = textoOriginal;
    });
}
