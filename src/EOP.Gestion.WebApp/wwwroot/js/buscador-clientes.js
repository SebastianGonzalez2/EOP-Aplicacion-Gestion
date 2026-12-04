// RF-49 (US-026): buscador de clientes del formulario de alta de proyectos.
//
// Le pide al servidor los clientes activos que coinciden con el texto (por nombre o RUT) y los
// muestra debajo del buscador, sin recargar la página, así no se pierde lo ya cargado. Al tocar
// «Elegir», ese cliente queda marcado en el desplegable Cliente. Buscar nunca crea un cliente.
//
// Esto es solo comodidad para elegir: el servidor vuelve a comprobar el cliente al recibir el
// formulario (RNF-10).

(function () {
    const contenedor = document.querySelector("[data-buscador-clientes]");

    if (!contenedor) {
        return;
    }

    const campoTexto = contenedor.querySelector("[data-texto-busqueda]");
    const botonBuscar = contenedor.querySelector("[data-boton-buscar]");
    const zonaResultados = contenedor.querySelector("[data-zona-resultados]");
    const plantillaBuscando = contenedor.querySelector("[data-plantilla-buscando]");
    const plantillaError = contenedor.querySelector("[data-plantilla-error]");
    const desplegable = document.getElementById(contenedor.dataset.desplegable);

    // Cada búsqueda lleva un número. Si el usuario busca otra cosa antes de que llegue la
    // respuesta anterior, ignoramos la vieja para no pisar la nueva.
    let ultimaBusqueda = 0;

    function mostrarPlantilla(plantilla) {
        zonaResultados.replaceChildren(plantilla.content.cloneNode(true));
    }

    async function buscar() {
        ultimaBusqueda = ultimaBusqueda + 1;
        const numeroBusqueda = ultimaBusqueda;

        const parametros = new URLSearchParams();
        parametros.set("busqueda", campoTexto.value.trim());

        mostrarPlantilla(plantillaBuscando);

        try {
            const respuesta = await fetch(contenedor.dataset.urlBusqueda + "?" + parametros.toString(), {
                headers: { "X-Requested-With": "XMLHttpRequest" },
                credentials: "same-origin"
            });

            // Una redirección acá significa que venció la sesión o faltan permisos.
            if (!respuesta.ok || respuesta.redirected) {
                throw new Error("No se pudieron obtener los clientes.");
            }

            // El servidor devuelve el HTML ya armado (una vista parcial).
            const html = await respuesta.text();

            if (numeroBusqueda === ultimaBusqueda) {
                zonaResultados.innerHTML = html;
            }
        } catch {
            if (numeroBusqueda === ultimaBusqueda) {
                mostrarPlantilla(plantillaError);
            }
        }
    }

    function elegirCliente(clienteId, nombre) {
        let opcion = desplegable.querySelector('option[value="' + clienteId + '"]');

        // Un cliente registrado después de abrir el formulario todavía no está en el
        // desplegable, así que lo agregamos para poder usarlo enseguida.
        if (!opcion) {
            opcion = new Option(nombre, clienteId);
            desplegable.add(opcion);
        }

        desplegable.value = clienteId;
        zonaResultados.replaceChildren();
        desplegable.focus();

        // Si estaba a la vista el mensaje de "Seleccioná un cliente", lo volvemos a revisar.
        if (window.jQuery && window.jQuery.validator) {
            window.jQuery(desplegable).valid();
        }
    }

    // Enter en el buscador busca, en lugar de enviar el formulario del proyecto.
    campoTexto.addEventListener("keydown", (evento) => {
        if (evento.key === "Enter") {
            evento.preventDefault();
            buscar();
        }
    });

    botonBuscar.addEventListener("click", () => {
        buscar();
    });

    // Los botones «Elegir» llegan después (desde el servidor), así que escuchamos en la zona
    // que los contiene en vez de en cada botón.
    zonaResultados.addEventListener("click", (evento) => {
        const botonElegir = evento.target.closest("[data-elegir-cliente]");

        if (botonElegir) {
            elegirCliente(botonElegir.dataset.elegirCliente, botonElegir.dataset.nombreCliente);
        }
    });
})();
