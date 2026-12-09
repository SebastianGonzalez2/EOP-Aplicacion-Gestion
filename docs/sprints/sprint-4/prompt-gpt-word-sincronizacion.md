# Prompt para GPT dentro de Word — Sincronización con lo implementado

Uso: activá **Control de cambios** en Word antes de pegarlo, así cada modificación queda visible para revisarla. Copiá desde «Actuá como…» hasta el final.

Origen de cada cambio: comportamiento ya implementado en la aplicación y reflejado en las copias de GitHub (rama `docs/S4-sincronizacion-anteproyecto`). Detalle en [contraste-anteproyecto-rf-us.md](./contraste-anteproyecto-rf-us.md).

---

Actuá como editor técnico del anteproyecto «Sistema de Gestión EOP». Tenés que hacer **solo** las modificaciones listadas abajo, en las secciones indicadas. Todas incorporan comportamiento que la aplicación ya tiene implementado y aprobado.

## Reglas obligatorias

1. No modifiques ningún otro texto, tabla, figura, título, numeración de tablas ni índice. No reformules ni «mejores» la redacción existente.
2. Ubicá cada sección por su identificador y título (por ejemplo, «RF-23 - Seleccionar proveedores existentes…», «Tabla 22. Historia de usuario US-011…»). Si no encontrás el texto de referencia exactamente como figura acá, **no improvises**: indicámelo al final.
3. Respetá el estilo del documento: español formal, verbos en futuro («deberá», «se informará»), las mayúsculas de los términos del dominio (Proveedor, Presupuesto, Margen, Material) y las reglas numeradas.
4. En las historias de usuario, cada escenario nuevo va como **una fila nueva** de la tabla de criterios de aceptación. Usá el mismo formato de dos columnas: a la izquierda «Escenario: <título>» y a la derecha el texto Dado / Cuando / Entonces / Y, cada palabra clave al inicio de su línea.
5. Las reglas nuevas se agregan al final de la lista numerada existente, continuando la numeración, salvo que el cambio indique otra ubicación.
6. Al terminar, listá cada cambio realizado: sección, ubicación y texto insertado o modificado.

## Cambios a realizar

### Cambio 1 — RF-23 (Seleccionar proveedores existentes y registrar proveedores desde su módulo)

En «Reglas de negocio», regla 6, reemplazá:

> Los nombres deberán compararse por denominación completa ignorando mayúsculas, minúsculas y espacios innecesarios.

por:

> Los nombres deberán compararse por denominación completa ignorando mayúsculas, minúsculas, tildes y espacios innecesarios. La ñ y la ü no se consideran tildes: se distinguen de la n y la u.

No cambies la frase parecida de RF-68 (materiales): ahí la comparación no ignora tildes.

### Cambio 2 — US-009 (Tabla 19, Seleccionar proveedores existentes y registrarlos desde Proveedores)

En el escenario cuyo texto empieza «Dado otro Proveedor con igual nombre normalizado, aunque cambie el uso de mayúsculas o espacios», reemplazá «aunque cambie el uso de mayúsculas o espacios» por:

> aunque cambie el uso de mayúsculas, espacios o tildes

No cambies el resto del escenario.

### Cambio 3 — US-011 (Tabla 22, Agregar manualmente conceptos al presupuesto)

**3.a.** En «Reglas de negocio», después de la regla 22, agregá:

> 23. Si un dato editado es inválido, el sistema deberá rechazar el cambio, informar el motivo y conservar el último estado válido del borrador.
> 24. Las cantidades, los precios unitarios y los importes admitirán hasta 18 cifras enteras y 10 decimales; el porcentaje de margen, de 0 a 99.999,9999 con hasta 4 decimales. Un valor fuera de esos límites se rechazará sin modificar el borrador.
> 25. Si un cambio produce subtotales, un margen o totales que superan el mayor valor que el sistema puede calcular, deberá rechazarse con un mensaje comprensible, conservando el último estado válido del borrador y permitiendo al usuario continuar trabajando.

**3.b.** En «Criterios de aceptación», agregá estas dos filas inmediatamente después del escenario «editar el margen»:

> **Escenario: rechazar una edición inválida**
> Dado un concepto existente en un presupuesto editable
> Cuando el usuario ingresa un dato inválido
> Entonces el sistema deberá informar el motivo
> Y deberá conservar el último estado válido del borrador.

> **Escenario: rechazar importes que no se pueden calcular**
> Dado un cambio cuyos subtotales, margen o totales superan el mayor valor que el sistema puede calcular
> Cuando el usuario intenta aplicarlo
> Entonces el sistema deberá rechazarlo con un mensaje comprensible
> Y deberá conservar el último estado válido del borrador
> Y el usuario podrá continuar trabajando.

**3.c.** En el escenario «eliminar un concepto manual», al final del texto agregá una línea:

> Y no se eliminará ni modificará ningún material, proveedor ni referencia del catálogo.

**3.d.** En el escenario «eliminar el margen», al final del texto agregá una línea:

> Y podrá volver a agregarse un Margen.

**3.e.** En el escenario «rechazar operaciones desde información desactualizada», reemplazá:

> Entonces el sistema deberá rechazar la operación sin sobrescribir los otros cambios.

por:

> Entonces el sistema deberá rechazar la operación, incluso si el usuario corrigió previamente un dato inválido, sin sobrescribir los otros cambios
> Y deberá solicitar al usuario que actualice la información.

### Cambio 4 — US-003 (Tabla 13, Guardar avances del presupuesto)

**4.a.** En «Reglas de negocio», regla 2, reemplazá:

> Las modificaciones y eliminaciones de conceptos del mismo presupuesto deberán guardarse en conjunto, sin modificar el catálogo.

por:

> Las modificaciones y eliminaciones de conceptos del mismo presupuesto deberán guardarse en conjunto, sin modificar el catálogo: si ocurre un error, no se guardará ninguna de ellas.

**4.b.** En la regla 6, reemplazá:

> El sistema deberá rechazar las operaciones realizadas desde pestañas con información desactualizada sin sobrescribir otros cambios.

por:

> El sistema deberá rechazar las operaciones realizadas desde pestañas con información desactualizada sin sobrescribir otros cambios y solicitar al usuario que actualice la información.

**4.c.** En el escenario «guardar en conjunto modificaciones y eliminaciones», reemplazá:

> Entonces el sistema deberá guardar en conjunto las modificaciones y eliminaciones de ese presupuesto sin modificar el catálogo.

por:

> Entonces el sistema deberá guardar en conjunto las modificaciones y eliminaciones de ese presupuesto sin modificar el catálogo, o ninguna de ellas si ocurre un error
> Y las filas eliminadas dejarán de existir en el presupuesto.

**4.d.** En el escenario «rechazar operaciones desde una pestaña desactualizada», reemplazá:

> Entonces el sistema deberá rechazarla sin sobrescribir los otros cambios.

por:

> Entonces el sistema deberá rechazarla sin sobrescribir los otros cambios
> Y deberá solicitar al usuario que actualice la información.

**4.e.** En el escenario «conservar cambios si falla el guardado», reemplazá:

> Entonces se mantendrán los cambios pendientes y el indicador.

por:

> Entonces el sistema deberá informar el error
> Y se mantendrán los cambios pendientes y el indicador.

**4.f.** En «Requisitos relacionados», reemplazá «RF: RF-05.» por «RF: RF-05, RF-69.» y «RNF: RNF-4, RNF-10, RNF-14, RNF-19.» por «RNF: RNF-1, RNF-4, RNF-10, RNF-14, RNF-19.»

### Cambio 5 — RF-31 (confirmación de los datos económicos)

En «Reglas de negocio», ubicá la oración que empieza «No se permitirá confirmar los datos económicos si el presupuesto no contiene conceptos» y termina «…o si no se dispone de una cotización válida representable con exactitud conforme a RF-29.». Inmediatamente después agregá:

> Tampoco se permitirá confirmar cuando los subtotales, el margen o los totales no puedan calcularse, o cuando los totales en USD y UYU no puedan conservarse con dos decimales. En ese caso, el presupuesto podrá conservarse como borrador.

### Cambio 6 — US-013 (Consultar y confirmar el resumen)

En «Reglas de negocio», ubicá la oración que empieza «No se permitirá confirmar si el presupuesto no contiene conceptos» y termina «…o si no se dispone de una cotización válida representable con exactitud conforme a RF-29.». Inmediatamente después agregá:

> Tampoco se permitirá confirmar cuando los subtotales, el margen o los totales no puedan calcularse, o cuando los totales en USD y UYU no puedan conservarse con dos decimales; el presupuesto podrá conservarse como borrador.

### Cambio 7 — RF-44 (Cargar propuesta comercial final en formato PDF)

En «Reglas de negocio», inmediatamente después de la regla «La propuesta comercial final deberá cargarse en formato PDF.», agregá esta regla y renumerá las siguientes:

> Solo podrá cargarse la propuesta comercial final cuando los datos económicos del presupuesto estén confirmados y la confirmación esté actualizada, conforme a RF-31. Si nunca se confirmaron, el sistema indicará que primero deben confirmarse desde el resumen del presupuesto; si se guardaron modificaciones económicas después de la última confirmación, indicará que deben confirmarse nuevamente antes de cargar el PDF. En ambos casos no se almacenará ni reemplazará ningún archivo.

### Cambio 8 — US-016 (Cargar propuesta comercial final en PDF)

**8.a.** En «Reglas de negocio», inmediatamente después de «Solo se admite el PDF comercial final.», agregá:

> Solo podrá cargarse cuando los datos económicos estén confirmados y la confirmación esté actualizada (RF-31); en caso contrario, el sistema indicará si falta la primera confirmación o si debe confirmarse nuevamente, sin almacenar ni reemplazar ningún archivo.

**8.b.** En «Criterios de aceptación», agregá esta fila inmediatamente antes del escenario «reemplazar»:

> **Escenario: cargar sin confirmación actualizada**
> Dado un Presupuesto cuyos datos económicos nunca se confirmaron o cuya confirmación está desactualizada
> Cuando un usuario autorizado intenta cargar la propuesta comercial final
> Entonces el sistema deberá rechazar la carga
> Y deberá indicar que primero debe confirmar, o confirmar nuevamente, los datos económicos desde el resumen
> Y no deberá reemplazar el PDF vigente, si existe.

### Cambio 9 — US-042 (Iniciar y cerrar sesión)

En «Requisitos relacionados», reemplazá «RF: RF-69, RF-71.» por «RF: RF-69, RF-71, RF-05.» (la regla 7 ya remite a RF-05).

### Cambio 10 (opcional) — RNF-21 (Validación completa del RUT uruguayo)

Después de la regla 7 («Si el RUT no cumple alguna de estas condiciones…») y antes de «Tipo:», agregá un párrafo:

> Esta validación comprueba el formato del RUT, pero no confirma que exista o esté activo ante la DGI.

## Lo que NO debés cambiar

- RF-68: la frase «Este conjunto de unidades queda sujeto a validación con EOP» se mantiene.
- RF-35, RF-52, RF-87, US-019, US-027 y US-055: no los toques (se ajustan por separado).
- Ningún mockup, figura, tabla de alcance ni estimación de horas.
