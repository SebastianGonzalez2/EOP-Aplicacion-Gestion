const resumenConcepto = document.querySelector(".resumen-errores.validation-summary-errors");
if (resumenConcepto) {
    resumenConcepto.focus();
}

// US-003 (RNF-20): mientras se guarda el borrador en el servidor, deshabilitamos el botón y
// mostramos el indicador de progreso para evitar envíos duplicados.
const formularioGuardarBorrador = document.getElementById("formulario-guardar-borrador");
if (formularioGuardarBorrador) {
    formularioGuardarBorrador.addEventListener("submit", (evento) => {
        const botonGuardar = formularioGuardarBorrador.querySelector("button[type=submit]");
        if (!botonGuardar || botonGuardar.disabled) {
            evento.preventDefault();
            return;
        }

        botonGuardar.disabled = true;

        const icono = botonGuardar.querySelector("[data-icono-guardar]");
        if (icono) {
            icono.classList.add("d-none");
        }

        const indicador = botonGuardar.querySelector(".spinner-border");
        if (indicador) {
            indicador.classList.remove("d-none");
        }

        const texto = botonGuardar.querySelector("[data-texto-guardar]");
        if (texto) {
            texto.textContent = "Guardando…";
        }
    });
}

// S3-T23 (RNF-20): mientras el servidor confirma los datos del presupuesto, deshabilitamos el
// botón y mostramos el indicador de progreso para que no se pueda confirmar dos veces.
const formularioConfirmarDatos = document.getElementById("formulario-confirmar-datos");
if (formularioConfirmarDatos) {
    formularioConfirmarDatos.addEventListener("submit", (evento) => {
        const botonConfirmar = formularioConfirmarDatos.querySelector("button[type=submit]");
        if (!botonConfirmar || botonConfirmar.disabled) {
            evento.preventDefault();
            return;
        }

        botonConfirmar.disabled = true;

        const icono = botonConfirmar.querySelector("[data-icono-confirmar]");
        if (icono) {
            icono.classList.add("d-none");
        }

        const indicador = botonConfirmar.querySelector(".spinner-border");
        if (indicador) {
            indicador.classList.remove("d-none");
        }

        const texto = botonConfirmar.querySelector("[data-texto-guardar]");
        if (texto) {
            texto.textContent = "Confirmando…";
        }
    });
}

// S3-T15 (RNF-20): al confirmar el descarte, bloqueamos los botones del diálogo y mostramos el
// indicador de progreso para que no se pueda confirmar dos veces.
const formularioDescartarCambios = document.getElementById("formulario-descartar-cambios");
if (formularioDescartarCambios) {
    formularioDescartarCambios.addEventListener("submit", (evento) => {
        const botonDescartar = formularioDescartarCambios.querySelector("button[type=submit]");
        if (!botonDescartar || botonDescartar.disabled) {
            evento.preventDefault();
            return;
        }

        formularioDescartarCambios.querySelectorAll("button").forEach((boton) => {
            boton.disabled = true;
        });

        const indicador = botonDescartar.querySelector(".spinner-border");
        if (indicador) {
            indicador.classList.remove("d-none");
        }

        const texto = botonDescartar.querySelector("[data-texto-guardar]");
        if (texto) {
            texto.textContent = "Descartando…";
        }
    });
}

const formularioConcepto = document.getElementById("formulario-concepto");
if (formularioConcepto) {
    formularioConcepto.addEventListener("submit", (evento) => {
        const botonAgregar = formularioConcepto.querySelector("button[type=submit]");
        if (!botonAgregar || botonAgregar.disabled) {
            evento.preventDefault();
            return;
        }

        botonAgregar.disabled = true;

        const iconoAgregar = botonAgregar.querySelector("[data-icono-agregar]");
        if (iconoAgregar) {
            iconoAgregar.classList.add("d-none");
        }

        const indicador = botonAgregar.querySelector(".spinner-border");
        if (indicador) {
            indicador.classList.remove("d-none");
        }

        const texto = botonAgregar.querySelector("[data-texto-guardar]");
        if (texto) {
            texto.textContent = "Agregando…";
        }
    });
}

// US-007: en la pantalla de selección de material hay un formulario por cada referencia.
// Al enviar uno se bloquean todos los botones para que no se pueda elegir dos veces (RNF-20).
const formulariosSeleccionMaterial = document.querySelectorAll(".form-seleccion-material");
formulariosSeleccionMaterial.forEach((formulario) => {
    formulario.addEventListener("submit", (evento) => {
        const botonEnviado = formulario.querySelector("button[type=submit]");
        if (!botonEnviado || botonEnviado.disabled) {
            evento.preventDefault();
            return;
        }

        formulariosSeleccionMaterial.forEach((otroFormulario) => {
            const otroBoton = otroFormulario.querySelector("button[type=submit]");
            if (otroBoton) {
                otroBoton.disabled = true;
            }
        });

        const indicador = botonEnviado.querySelector(".spinner-border");
        if (indicador) {
            indicador.classList.remove("d-none");
        }

        const texto = botonEnviado.querySelector("[data-texto-guardar]");
        if (texto) {
            texto.textContent = "Aplicando…";
        }
    });
});

// S3-T37 (RNF-20): mientras se aplica la edición o se elimina una fila, bloqueamos los botones del
// diálogo y mostramos el indicador de progreso para que no se pueda enviar dos veces.
function bloquearBotonesAlEnviar(formulario, textoEnProceso) {
    formulario.addEventListener("submit", (evento) => {
        const botonEnviar = formulario.querySelector("button[type=submit]");
        if (!botonEnviar || botonEnviar.disabled) {
            evento.preventDefault();
            return;
        }

        formulario.querySelectorAll("button").forEach((boton) => {
            boton.disabled = true;
        });

        const indicador = botonEnviar.querySelector(".spinner-border");
        if (indicador) {
            indicador.classList.remove("d-none");
        }

        const texto = botonEnviar.querySelector("[data-texto-guardar]");
        if (texto) {
            texto.textContent = textoEnProceso;
        }
    });
}

// S3-T15 y S3-T37: cuida que no se pierdan datos escritos al cerrar un modal con formulario. Lo usan
// «Agregar concepto», «Editar concepto» y «Editar relevamiento».
// - enfocarPrimerCampo: qué hacer al volver al formulario.
// - limpiarFormulario: qué hacer si el usuario decide salir igual.
function preguntarAntesDePerderDatosEscritos(modal, formulario, enfocarPrimerCampo, limpiarFormulario) {
    const pasoFormulario = formulario.querySelector('[data-paso-modal="formulario"]');
    const pasoConfirmarSalida = formulario.querySelector('[data-paso-modal="confirmar-salida"]');
    const pieFormulario = formulario.querySelector('[data-pie-modal="formulario"]');
    const pieConfirmarSalida = formulario.querySelector('[data-pie-modal="confirmar-salida"]');

    // Se pone en true cuando el usuario ya decidió salir sin agregar: el próximo cierre
    // del modal no se frena.
    let cierrePermitido = false;

    function hayDatosEscritos() {
        // tieneDatosNoEnviados está en cambios-pendientes.js (se carga antes que este archivo)
        // y es la misma comprobación que usa la advertencia nativa del navegador.
        if (typeof tieneDatosNoEnviados === "function") {
            return tieneDatosNoEnviados(formulario);
        }

        return false;
    }

    function mostrarPasoConfirmarSalida() {
        pasoFormulario.classList.add("d-none");
        pieFormulario.classList.add("d-none");
        pasoConfirmarSalida.classList.remove("d-none");
        pieConfirmarSalida.classList.remove("d-none");

        // Foco inicial en la opción que no pierde nada (docs/diseno-visual/diseno-visual.md, sección 20.2).
        pieConfirmarSalida.querySelector("[data-volver-al-formulario]").focus();
    }

    function mostrarPasoFormulario() {
        pasoConfirmarSalida.classList.add("d-none");
        pieConfirmarSalida.classList.add("d-none");
        pasoFormulario.classList.remove("d-none");
        pieFormulario.classList.remove("d-none");
    }

    // «Cancelar», la X y Escape cierran el modal. Si hay datos escritos, frenamos el cierre y
    // preguntamos primero (S3-T15: esos datos no están en el borrador).
    modal.addEventListener("hide.bs.modal", (evento) => {
        if (cierrePermitido) {
            return;
        }

        if (!pasoConfirmarSalida.classList.contains("d-none")) {
            // Ya estamos preguntando: un segundo Escape equivale a «Volver al formulario».
            evento.preventDefault();
            mostrarPasoFormulario();
            enfocarPrimerCampo();
            return;
        }

        if (hayDatosEscritos()) {
            evento.preventDefault();
            mostrarPasoConfirmarSalida();
        }
    });

    pieConfirmarSalida.querySelector("[data-volver-al-formulario]").addEventListener("click", () => {
        mostrarPasoFormulario();
        enfocarPrimerCampo();
    });

    pieConfirmarSalida.querySelector("[data-salir-sin-agregar]").addEventListener("click", () => {
        limpiarFormulario();
        cierrePermitido = true;
        bootstrap.Modal.getOrCreateInstance(modal).hide();
    });

    // Cada vez que se cierra, la próxima apertura arranca en el formulario.
    modal.addEventListener("hidden.bs.modal", () => {
        cierrePermitido = false;
        mostrarPasoFormulario();
    });
}

// UI-presupuestos (US-011): modal «Agregar concepto».
//
// El modal tiene una sección de campos por cada clase de tipo (Material, importe manual y
// Margen). Al elegir el tipo mostramos solo la sección que corresponde y deshabilitamos las
// demás: un campo deshabilitado no se envía ni se valida, así el servidor recibe solo los datos
// del tipo elegido. El servidor igual decide por el tipo y vuelve a validar todo (RNF-10).
//
// También se encarga de que no se pierdan datos escritos sin querer (S3-T15): si el usuario
// cierra el modal con datos escritos, primero le preguntamos, dentro del mismo modal.
// Va entre llaves para que sus nombres no choquen con los de otros scripts de la página.
{
    const modalAgregarConcepto = document.getElementById("modalAgregarConcepto");
    const formularioAgregar = document.getElementById("formulario-concepto");

    if (modalAgregarConcepto && formularioAgregar) {
        const selectorTipo = formularioAgregar.querySelector("[data-selector-tipo]");
        const secciones = formularioAgregar.querySelectorAll("[data-seccion-tipo]");
        const selectorMaterial = formularioAgregar.querySelector("[data-selector-material]");
        const unidadCantidad = formularioAgregar.querySelector("[data-unidad-cantidad]");

        // Qué sección corresponde al tipo elegido ("material", "importe", "margen" o "ninguna").
        // La vista lo anota en cada opción del desplegable (data-seccion).
        function seccionDelTipoElegido() {
            const opcion = selectorTipo.options[selectorTipo.selectedIndex];
            if (!opcion || !opcion.dataset.seccion) {
                return "ninguna";
            }

            return opcion.dataset.seccion;
        }

        function mostrarSeccionDelTipo() {
            const seccionElegida = seccionDelTipoElegido();

            secciones.forEach((seccion) => {
                const esLaElegida = seccion.dataset.seccionTipo === seccionElegida;
                seccion.classList.toggle("d-none", !esLaElegida);

                seccion.querySelectorAll("input, select, textarea, button").forEach((campo) => {
                    // Lo que el servidor dibujó deshabilitado a propósito queda así siempre.
                    if (campo.dataset.siempreDeshabilitado === "true") {
                        return;
                    }

                    campo.disabled = !esLaElegida;
                });
            });

            // El catálogo se consulta recién cuando hace falta.
            if (seccionElegida === "material" && selectorMaterial) {
                selectorMaterial.dispatchEvent(new CustomEvent("selector:activar"));
            }
        }

        // Deja el formulario como recién abierto. Cambiamos también los valores "por defecto"
        // (defaultValue, defaultChecked, defaultSelected) porque, si la página volvió del servidor
        // con errores, esos valores por defecto son los datos que el usuario había escrito.
        function limpiarFormulario() {
            for (const campo of formularioAgregar.elements) {
                if (campo.type === "hidden" || campo.type === "submit" || campo.type === "button") {
                    continue;
                }

                if (campo.type === "checkbox" || campo.type === "radio") {
                    campo.checked = false;
                    campo.defaultChecked = false;
                } else if (campo.tagName === "SELECT") {
                    for (const opcion of campo.options) {
                        opcion.defaultSelected = false;
                    }
                    campo.selectedIndex = 0;
                } else {
                    campo.value = "";
                    campo.defaultValue = "";
                }
            }

            formularioAgregar.dataset.datosNoEnviados = "false";

            // Sacamos los errores que había mostrado el servidor.
            const resumenErrores = formularioAgregar.querySelector(".resumen-errores");
            if (resumenErrores) {
                resumenErrores.innerHTML = "";
                resumenErrores.classList.remove("validation-summary-errors");
                resumenErrores.classList.add("validation-summary-valid");
            }

            formularioAgregar.querySelectorAll(".field-validation-error").forEach((error) => {
                error.textContent = "";
            });

            if (selectorMaterial) {
                selectorMaterial.dispatchEvent(new CustomEvent("selector:reiniciar"));
            }

            mostrarSeccionDelTipo();
        }

        selectorTipo.addEventListener("change", () => {
            mostrarSeccionDelTipo();
        });

        // La cantidad se expresa en la unidad del material: la mostramos al lado del campo.
        formularioAgregar.addEventListener("selector:referencia-elegida", (evento) => {
            if (!unidadCantidad) {
                return;
            }

            if (evento.detail && evento.detail.unidad) {
                unidadCantidad.textContent = evento.detail.unidad;
            } else {
                unidadCantidad.textContent = "Unidad";
            }
        });

        preguntarAntesDePerderDatosEscritos(
            modalAgregarConcepto,
            formularioAgregar,
            () => selectorTipo.focus(),
            limpiarFormulario);

        // Al abrir, llevamos el foco a los errores (si el servidor devolvió alguno) o al tipo.
        modalAgregarConcepto.addEventListener("shown.bs.modal", () => {
            const errores = formularioAgregar.querySelector(".resumen-errores.validation-summary-errors");
            if (errores) {
                errores.focus();
            } else {
                selectorTipo.focus();
            }
        });

        mostrarSeccionDelTipo();

        // Si el servidor rechazó el concepto, reabrimos el modal con lo que el usuario escribió.
        if (modalAgregarConcepto.dataset.abrirAlCargar === "true") {
            bootstrap.Modal.getOrCreateInstance(modalAgregarConcepto).show();
        }
    }
}

// S3-T37 (RF-30, US-012): modal «Editar concepto».
//
// Hay un solo modal para toda la tabla. El botón de cada fila lleva sus datos (data-*): al abrir el
// modal los copiamos a los campos y mostramos la sección de su tipo. Las otras secciones quedan
// deshabilitadas, así no se envían ni se validan. El servidor igual busca la fila y valida todo.
{
    const modalEditar = document.getElementById("modalEditarConcepto");
    const formularioEditar = document.getElementById("formulario-editar-concepto");

    if (modalEditar && formularioEditar) {
        const campoConceptoId = formularioEditar.querySelector("[data-campo-concepto-id]");
        const titulo = formularioEditar.querySelector("[data-titulo-edicion]");
        const unidad = formularioEditar.querySelector("[data-unidad-edicion]");
        const secciones = formularioEditar.querySelectorAll("[data-seccion-tipo]");

        function mostrarSeccion(boton) {
            if (boton.dataset.seccion === "margen") {
                titulo.textContent = "Editar margen";
            } else {
                titulo.textContent = `Editar «${boton.dataset.nombre}» (${boton.dataset.tipo})`;
            }

            unidad.textContent = boton.dataset.unidad;

            secciones.forEach((seccion) => {
                const esLaElegida = seccion.dataset.seccionTipo === boton.dataset.seccion;
                seccion.classList.toggle("d-none", !esLaElegida);

                seccion.querySelectorAll("input, select").forEach((campo) => {
                    campo.disabled = !esLaElegida;
                });
            });
        }

        // Escribe el valor y también el valor "por defecto", que es contra el que se compara para
        // saber si el usuario cambió algo.
        function cargarCampo(nombre, valor) {
            const campo = formularioEditar.elements[nombre];

            if (campo.tagName === "SELECT") {
                for (const opcion of campo.options) {
                    opcion.defaultSelected = opcion.value === valor;
                }
            } else {
                campo.defaultValue = valor;
            }

            campo.value = valor;
        }

        function quitarErrores() {
            const resumenErrores = formularioEditar.querySelector(".resumen-errores");
            resumenErrores.innerHTML = "";
            resumenErrores.classList.remove("validation-summary-errors");
            resumenErrores.classList.add("validation-summary-valid");

            formularioEditar.querySelectorAll(".field-validation-error").forEach((error) => {
                error.textContent = "";
            });
        }

        function cargarFila(boton) {
            mostrarSeccion(boton);
            quitarErrores();

            campoConceptoId.value = boton.dataset.editarConcepto;
            cargarCampo("Edicion.Cantidad", boton.dataset.cantidad ?? "");
            cargarCampo("Edicion.Descripcion", boton.dataset.descripcion ?? "");
            cargarCampo("Edicion.Importe", boton.dataset.importe ?? "");
            cargarCampo("Edicion.Moneda", boton.dataset.moneda ?? "");
            cargarCampo("Edicion.PorcentajeMargen", boton.dataset.porcentaje ?? "");

            const tiposBase = (boton.dataset.tiposBase ?? "").split(",");
            formularioEditar.querySelectorAll("input[type=checkbox]").forEach((casilla) => {
                casilla.checked = tiposBase.includes(casilla.value);
                casilla.defaultChecked = casilla.checked;
            });

            formularioEditar.dataset.datosNoEnviados = "false";
        }

        function enfocarPrimerCampo() {
            const primerCampo = formularioEditar.querySelector("[data-seccion-tipo]:not(.d-none) input");

            if (primerCampo) {
                primerCampo.focus();
            }
        }

        modalEditar.addEventListener("show.bs.modal", (evento) => {
            // relatedTarget es el botón que abrió el modal. Si lo reabrimos nosotros por un error del
            // servidor no hay botón, y los campos ya traen lo que el usuario escribió.
            if (evento.relatedTarget) {
                cargarFila(evento.relatedTarget);
            }
        });

        modalEditar.addEventListener("shown.bs.modal", () => {
            const errores = formularioEditar.querySelector(".resumen-errores.validation-summary-errors");
            if (errores) {
                errores.focus();
            } else {
                enfocarPrimerCampo();
            }
        });

        preguntarAntesDePerderDatosEscritos(modalEditar, formularioEditar, enfocarPrimerCampo, () => {
            // La próxima vez que se abra se cargan de nuevo los datos de la fila elegida.
            formularioEditar.reset();
            formularioEditar.dataset.datosNoEnviados = "false";
        });

        bloquearBotonesAlEnviar(formularioEditar, "Aplicando…");

        // Si el servidor rechazó la edición, reabrimos el modal con lo que el usuario escribió.
        if (modalEditar.dataset.abrirAlCargar === "true") {
            const botonDeLaFila = document.querySelector(`[data-editar-concepto="${campoConceptoId.value}"]`);

            if (botonDeLaFila) {
                mostrarSeccion(botonDeLaFila);
                bootstrap.Modal.getOrCreateInstance(modalEditar).show();
            }
        }
    }
}

// S6-T01 (US-004): diálogo «Editar relevamiento». El cuadro de texto ya viene completo desde el
// servidor, así que acá solo cuidamos que no se pierda lo escrito y que no se envíe dos veces.
{
    const modalRelevamiento = document.getElementById("modalRelevamiento");
    const formularioRelevamiento = document.getElementById("formulario-relevamiento");

    if (modalRelevamiento && formularioRelevamiento) {
        const campoTexto = formularioRelevamiento.elements["textoRelevamiento"];

        // Deja el cuadro con el texto actual. Cambiamos también defaultValue porque, si la página
        // volvió del servidor con un error, ese valor "por defecto" es lo que se había escrito.
        function volverAlTextoActual() {
            campoTexto.defaultValue = campoTexto.dataset.textoActual;
            campoTexto.value = campoTexto.dataset.textoActual;
            formularioRelevamiento.dataset.datosNoEnviados = "false";

            const resumenErrores = formularioRelevamiento.querySelector(".resumen-errores");
            resumenErrores.innerHTML = "";
            resumenErrores.classList.remove("validation-summary-errors");
            resumenErrores.classList.add("validation-summary-valid");
        }

        preguntarAntesDePerderDatosEscritos(
            modalRelevamiento,
            formularioRelevamiento,
            () => campoTexto.focus(),
            volverAlTextoActual);

        modalRelevamiento.addEventListener("shown.bs.modal", () => {
            const errores = formularioRelevamiento.querySelector(".resumen-errores.validation-summary-errors");
            if (errores) {
                errores.focus();
            } else {
                campoTexto.focus();
            }
        });

        bloquearBotonesAlEnviar(formularioRelevamiento, "Aplicando…");

        // Si el servidor rechazó el texto, reabrimos el diálogo con lo que el usuario escribió.
        if (modalRelevamiento.dataset.abrirAlCargar === "true") {
            bootstrap.Modal.getOrCreateInstance(modalRelevamiento).show();
        }
    }
}

// S3-T37 (RNF-1): diálogo para confirmar que se elimina una fila. También es uno solo: al abrirlo
// escribimos a qué fila corresponde, para que el usuario sepa qué está por eliminar.
{
    const modalEliminar = document.getElementById("confirmarEliminarConcepto");
    const formularioEliminar = document.getElementById("formulario-eliminar-concepto");

    if (modalEliminar && formularioEliminar) {
        modalEliminar.addEventListener("show.bs.modal", (evento) => {
            const boton = evento.relatedTarget;
            if (!boton) {
                return;
            }

            formularioEliminar.querySelector("[data-campo-concepto-id]").value = boton.dataset.eliminarConcepto;

            formularioEliminar.querySelector("[data-titulo-eliminacion]").textContent =
                `¿Eliminar «${boton.dataset.nombre}» del presupuesto?`;

            // El mismo material puede estar con dos proveedores: el detalle ayuda a distinguirlos.
            const detalle = [boton.dataset.tipo];
            if (boton.dataset.proveedor) {
                detalle.push(boton.dataset.proveedor);
            }
            detalle.push(`Subtotal: ${boton.dataset.subtotal}`);

            formularioEliminar.querySelector("[data-detalle-eliminacion]").textContent = detalle.join(" · ");
        });

        // Foco inicial en «Cancelar», como pide la guía para las confirmaciones (sección 20.2).
        modalEliminar.addEventListener("shown.bs.modal", () => {
            formularioEliminar.querySelector("[data-cancelar-eliminacion]").focus();
        });

        bloquearBotonesAlEnviar(formularioEliminar, "Eliminando…");
    }
}
