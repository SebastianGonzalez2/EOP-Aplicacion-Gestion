// S4-T11 (US-014, RF-38, RNF-20): botón «Generar Excel» de Documentos del presupuesto.
//
// Pedimos el archivo con fetch en lugar de usar un enlace común, porque con un enlace la página no
// se entera de cuándo termina la descarga: no podríamos volver a habilitar el botón ni mostrar el
// error acá mismo. Los permisos y la confirmación los controla el servidor.

const botonGenerarExcel = document.getElementById("boton-generar-excel");
const errorGenerarExcel = document.getElementById("error-generar-excel");

const tipoContenidoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
const mensajeGenericoExcel = "No se pudo generar el Excel. Recargá la página e intentá nuevamente.";

function mostrarErrorExcel(mensaje) {
    errorGenerarExcel.querySelector(".mensaje-cuerpo").textContent = mensaje;
    errorGenerarExcel.classList.remove("d-none");
}

// El nombre lo decide el servidor y llega en el encabezado Content-Disposition, en la parte
// filename*=UTF-8''..., que es la que conserva los tildes y las eñes.
function obtenerNombreArchivo(respuesta) {
    const encabezado = respuesta.headers.get("Content-Disposition");
    const coincidencia = /filename\*=UTF-8''([^;]+)/i.exec(encabezado);

    if (coincidencia) {
        return decodeURIComponent(coincidencia[1]);
    }

    return "Presupuesto.xlsx";
}

// El navegador no guarda solo lo que llega por fetch: armamos un enlace temporal que apunta al
// archivo que tenemos en memoria, le hacemos clic y lo sacamos.
function guardarArchivo(contenido, nombre) {
    const direccion = URL.createObjectURL(contenido);
    const enlace = document.createElement("a");
    enlace.href = direccion;
    enlace.download = nombre;

    document.body.appendChild(enlace);
    enlace.click();
    enlace.remove();

    // Le damos un momento al navegador para empezar la descarga antes de liberar la memoria.
    setTimeout(() => URL.revokeObjectURL(direccion), 1000);
}

async function generarExcel() {
    const textoOriginal = botonGenerarExcel.textContent;
    errorGenerarExcel.classList.add("d-none");
    mostrarProcesando(botonGenerarExcel, "Generando Excel…");

    try {
        const respuesta = await fetch(botonGenerarExcel.dataset.url);
        const tipoContenido = respuesta.headers.get("Content-Type") || "";

        if (respuesta.ok && tipoContenido.startsWith(tipoContenidoExcel)) {
            guardarArchivo(await respuesta.blob(), obtenerNombreArchivo(respuesta));
        } else if (tipoContenido.startsWith("text/plain")) {
            // El servidor rechazó el pedido y explicó el motivo.
            mostrarErrorExcel(await respuesta.text());
        } else {
            // Por ejemplo, una pantalla de acceso denegado porque cambiaron los permisos.
            mostrarErrorExcel(mensajeGenericoExcel);
        }
    } catch {
        // Se cortó la conexión o venció la sesión.
        mostrarErrorExcel(mensajeGenericoExcel);
    } finally {
        // Haya salido bien o mal, el botón vuelve a estar disponible.
        quitarProcesando(botonGenerarExcel, textoOriginal);
    }
}

if (botonGenerarExcel) {
    botonGenerarExcel.addEventListener("click", generarExcel);
}
