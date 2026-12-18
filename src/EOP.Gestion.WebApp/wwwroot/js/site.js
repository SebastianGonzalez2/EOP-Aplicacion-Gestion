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

// US-001: filas de tabla que se abren con un clic en cualquier parte (por ejemplo, el listado de
// presupuestos). La fila lleva la clase "fila-enlace" y adentro tiene un enlace de verdad marcado
// con data-enlace-fila: de ahí sacamos a dónde ir, así la dirección está escrita una sola vez.
//
// Escuchamos en el documento y no en cada fila: un solo "escuchador" alcanza para todas.
document.addEventListener("click", function (evento) {
    const fila = evento.target.closest("tr.fila-enlace");

    if (!fila) {
        return;
    }

    // Si el clic fue sobre un botón o un enlace de la fila (Aprobar, Rechazar, el propio código…),
    // dejamos que haga lo suyo. Si no, abriríamos el presupuesto en lugar de esa acción.
    if (evento.target.closest("a, button, input, select, textarea, label")) {
        return;
    }

    // Si el usuario estaba seleccionando texto para copiarlo (por ejemplo, el código),
    // no lo sacamos de la pantalla.
    if (window.getSelection().toString() !== "") {
        return;
    }

    const enlace = fila.querySelector("a[data-enlace-fila]");

    if (!enlace) {
        return;
    }

    // Ctrl + clic (o Cmd + clic en Mac) abre en otra pestaña, igual que en un enlace común.
    if (evento.ctrlKey || evento.metaKey) {
        window.open(enlace.href, "_blank");
    } else {
        window.location.href = enlace.href;
    }
});

// US-028: en un celular las pestañas de la ficha no entran y la barra se desplaza de costado. Al
// cargar la página vuelve al principio, así que la corremos para que se vea la pestaña elegida.
// Esperamos a que carguen las tipografías porque cambian el ancho de las pestañas.
document.fonts.ready.then(function () {
    const pestanaActiva = document.querySelector(".pestanas .activa");

    if (!pestanaActiva) {
        return;
    }

    const barra = pestanaActiva.parentElement;
    const sobrante = pestanaActiva.getBoundingClientRect().right - barra.getBoundingClientRect().right;

    if (sobrante > 0) {
        barra.scrollLeft += sobrante;
    }
});
