// Funciones de JavaScript compartidas por todas las pantallas. Se carga en el _Layout,
// antes de los scripts propios de cada vista, así que estas funciones ya están disponibles ahí.

// Indicador de procesamiento de la guía (sección 18.2 de docs/diseno-visual/diseno-visual.md, RNF-20):
// deshabilita el botón y le pone un circulito girando delante del texto, por ejemplo
// "Registrando...". Así el usuario ve que la operación está en curso y no puede apretar dos veces.
//
// Es solo comodidad visual: lo que impide un registro repetido sigue estando en el servidor.
function mostrarProcesando(boton, texto) {
    boton.disabled = true;
    boton.textContent = texto;

    const indicador = document.createElement("span");
    indicador.className = "spinner-border spinner-border-sm me-1";
    // El texto del botón ya dice lo que pasa; el circulito es solo decorativo para un lector de pantalla.
    indicador.setAttribute("aria-hidden", "true");
    boton.prepend(indicador);
}

// Deja el botón como estaba. Al asignar textContent también se va el circulito.
function quitarProcesando(boton, textoOriginal) {
    boton.disabled = false;
    boton.textContent = textoOriginal;
}

// Arreglo del "botón que se escapa". Si el usuario corrige un campo con error y aprieta directamente
// el botón de enviar, el campo pierde el foco, se borra su mensaje en rojo y todo lo de abajo sube,
// incluido el botón, antes de que se suelte el mouse. El clic cae afuera y no se envía nada.
//
// Con preventDefault evitamos que el botón le saque el foco al campo al apretarlo, así nada se mueve
// en el medio. El clic funciona igual y la validación se hace al enviar el formulario.
document.addEventListener("mousedown", function (evento) {
    const boton = evento.target.closest("button[type='submit']");

    // Solo hace falta en los formularios que muestran errores debajo de los campos.
    // Esos son los que tienen campos marcados con data-val.
    if (boton && boton.form && boton.form.querySelector("[data-val='true']")) {
        evento.preventDefault();
    }
});

// Avisos flotantes (toast) de Views/Shared/_Mensajes.cshtml. show() hace que Bootstrap empiece a
// contar el tiempo: los de éxito se cierran solos y los de error y advertencia no, según lo que
// diga cada uno en su HTML. Si el usuario pone el mouse encima, Bootstrap frena la cuenta.
document.querySelectorAll(".avisos-flotantes .toast").forEach(function (aviso) {
    bootstrap.Toast.getOrCreateInstance(aviso).show();
});
