// US-026 (RNF-20): mientras el servidor crea el proyecto, mostramos que se está procesando y
// no dejamos enviar el formulario dos veces, porque un doble clic podría crear dos proyectos.
const formularioCrearProyecto = document.getElementById("formulario-crear-proyecto");

if (formularioCrearProyecto) {
    const botonCrear = formularioCrearProyecto.querySelector("[data-boton-crear]");
    const textoOriginalDelBotonCrear = botonCrear.textContent;
    let seEstaCreando = false;

    // Si el usuario corrige un campo con error y aprieta el botón directamente, el campo pierde el
    // foco, se borra su mensaje y el botón sube antes de que se suelte el mouse: el clic cae afuera
    // y no se envía nada. Evitando que el botón le saque el foco al campo, nada se mueve en el medio.
    // La validación se hace igual, al enviar el formulario.
    botonCrear.addEventListener("mousedown", function (evento) {
        evento.preventDefault();
    });

    formularioCrearProyecto.addEventListener("submit", function (evento) {
        // "Actualizar lista de clientes" también envía el formulario, pero a otra dirección
        // y sin crear nada.
        if (evento.submitter && evento.submitter.hasAttribute("formaction")) {
            return;
        }

        if (seEstaCreando) {
            evento.preventDefault();
            return;
        }

        // Esperamos un instante para saber si la validación del navegador frenó el envío.
        // En ese caso no hay nada procesándose y el botón tiene que quedar como estaba.
        setTimeout(function () {
            if (evento.defaultPrevented) {
                return;
            }

            seEstaCreando = true;
            // mostrarProcesando está en site.js. El formulario que nace de un presupuesto usa
            // otro texto, porque por ahora solo valida los datos.
            const textoProcesando = botonCrear.dataset.textoProcesando || "Creando…";
            mostrarProcesando(botonCrear, textoProcesando);
        }, 0);
    });

    // Si el usuario vuelve con el botón Atrás, el navegador puede restaurar la página tal como
    // quedó. "pageshow" también corre en ese caso, así que reponemos el botón.
    window.addEventListener("pageshow", function () {
        seEstaCreando = false;
        quitarProcesando(botonCrear, textoOriginalDelBotonCrear);
    });
}
