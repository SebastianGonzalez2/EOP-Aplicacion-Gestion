// S5-T14 (US-068): buscador de proveedores del formulario de factura de compra.
//
// Filtra por nombre las opciones del desplegable, sin ir al servidor. Es solo una
// ayuda para elegir: el servidor vuelve a comprobar el proveedor al recibir el
// formulario (RNF-10). No se crean proveedores desde acá.
(function () {
    const buscador = document.querySelector("[data-buscador-proveedor]");
    const desplegable = document.getElementById("ProveedorId");

    if (!buscador || !desplegable) {
        return;
    }

    const campoTexto = buscador.querySelector("input");
    const resultado = document.querySelector("[data-resultado-proveedor]");

    // Guardamos todas las opciones porque al filtrar las sacamos del desplegable.
    const opciones = Array.from(desplegable.options);

    // Para que "Electrica" encuentre "Eléctrica".
    function normalizar(texto) {
        return texto.normalize("NFD").replace(/\p{Diacritic}/gu, "").toLowerCase().trim();
    }

    function filtrar() {
        const textoBuscado = normalizar(campoTexto.value);
        const valorElegido = desplegable.value;
        let cantidadCoincidencias = 0;

        const opcionesVisibles = opciones.filter(function (opcion) {
            // La opción vacía y la ya elegida no se esconden, así no se pierde la selección.
            if (opcion.value === "") {
                return true;
            }

            const coincide = normalizar(opcion.text).includes(textoBuscado);

            if (coincide) {
                cantidadCoincidencias++;
            }

            return coincide || opcion.value === valorElegido;
        });

        desplegable.replaceChildren(...opcionesVisibles);
        desplegable.value = valorElegido;

        if (textoBuscado === "") {
            resultado.textContent = "";
        } else if (cantidadCoincidencias === 0) {
            resultado.textContent = "No hay proveedores que coincidan con la búsqueda.";
        } else {
            resultado.textContent = "Coincidencias en la lista: " + cantidadCoincidencias;
        }
    }

    campoTexto.addEventListener("input", filtrar);

    // Enter en el buscador no tiene que enviar el formulario.
    campoTexto.addEventListener("keydown", function (evento) {
        if (evento.key === "Enter") {
            evento.preventDefault();
        }
    });

    buscador.classList.remove("d-none");
})();
