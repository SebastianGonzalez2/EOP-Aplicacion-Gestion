# Prompt para GPT dentro de Word — Decisiones de S4-T29

Uso: activá **Control de cambios** en Word antes de pegarlo, así cada modificación queda visible para revisarla. Copiá desde «Actuá como…» hasta el final.

Origen de cada cambio: decisiones de la revisión S4-T29 del 12/12/2026, registradas en [consideraciones-documentacion.md](./consideraciones-documentacion.md), sección 7, y aplicadas en las copias de GitHub (rama `docs/S4-T29-revision-flujo-comercial`). La fecha de carga del PDF (sección 7.1) y el vencimiento en el Sprint 4 (sección 7.3) **no** modifican el Word: el MER ya incluye la fecha de carga, y RF-36 ya establece la comprobación al operar.

---

Actuá como editor técnico del anteproyecto «Sistema de Gestión EOP». Tenés que hacer **solo** las modificaciones listadas abajo, en las secciones indicadas.

## Reglas obligatorias

1. No modifiques ningún otro texto, tabla, figura, título, numeración de tablas ni índice. No reformules ni «mejores» la redacción existente.
2. Ubicá cada sección por su identificador y título (por ejemplo, «RF-44 - Cargar propuesta comercial final en formato PDF», «Tabla 27. Historia de usuario US-016…»). Si no encontrás el texto de referencia exactamente como figura acá, **no improvises**: indicámelo al final.
3. Respetá el estilo del documento: español formal, verbos en futuro («deberá», «se informará»), las mayúsculas de los términos del dominio (Presupuesto, Cliente, Proyecto) y la numeración de las reglas, si la sección la tiene.
4. En las historias de usuario, cada escenario nuevo va como **una fila nueva** de la tabla de criterios de aceptación. Usá el mismo formato de dos columnas: a la izquierda «Escenario: <título>» y a la derecha el texto Dado / Cuando / Entonces / Y, cada palabra clave al inicio de su línea.
5. Las comillas angulares « » del mensaje de WhatsApp forman parte del texto. «[Nombre del proyecto]» se escribe tal cual, con corchetes.
6. Al terminar, listá cada cambio realizado: sección, ubicación y texto insertado o modificado.

## Cambios a realizar

### Cambio 1 — RF-34 (Registrar envío externo de la propuesta comercial)

En «Reglas de negocio», inmediatamente después de la regla que empieza «El sistema deberá permitir descargar el PDF vigente para facilitar su envío externo», agregá esta regla:

> El mensaje precargado será «Hola, te enviamos la propuesta comercial del proyecto [Nombre del proyecto]. Quedamos a disposición.», reemplazando [Nombre del proyecto] por el nombre del proyecto registrado en el presupuesto. El usuario podrá modificarlo o borrarlo en WhatsApp antes de enviarlo. El mensaje no incluirá enlaces al PDF ni a otros documentos, que se conservan almacenados de forma privada.

### Cambio 2 — RF-35 (Registrar respuesta del cliente al presupuesto)

**2.a.** En «Reglas de negocio», en la regla:

> Al seleccionar Solicitud de modificación, el presupuesto deberá pasar al estado correspondiente y volver a quedar habilitado para edición.

agregá al final, en la misma regla:

> Al registrarse la Solicitud de modificación, la propuesta comercial final PDF vigente, si existe, quedará desactualizada conforme a RF-44: se conservará, pero deberá cargarse un PDF actualizado antes de regresar a Para revisión interna.

**2.b.** Reemplazá la regla:

> Una nueva versión modificada deberá repetir el resumen y la confirmación de los datos económicos, la carga de un PDF final actualizado, la revisión interna y el registro del envío.

por:

> Una nueva versión modificada deberá repetir la carga de un PDF final actualizado, la revisión interna y el registro del envío. El resumen y la confirmación de los datos económicos deberán repetirse cuando se hayan guardado modificaciones económicas después de la última confirmación; si no se guardaron, se mantendrá vigente la confirmación existente.

**2.c.** En «Dependencias», reemplazá «RF-34; RF-02.» por «RF-34; RF-02; RF-44.».

### Cambio 3 — RF-44 (Cargar propuesta comercial final en formato PDF)

**3.a.** En «Reglas de negocio», inmediatamente después de la regla que empieza «Si luego de cargar el PDF final se guardan modificaciones en los datos técnicos o económicos del presupuesto», agregá esta regla:

> El PDF final vigente también deberá considerarse desactualizado cuando se registre una Solicitud de modificación del cliente conforme a RF-35, aunque no se guarden modificaciones en los datos del presupuesto, porque corresponde a la propuesta sobre la que el cliente solicitó cambios. Si no se guardaron modificaciones económicas después de la última confirmación, no será necesario confirmar nuevamente los datos económicos para cargar el PDF actualizado.

**3.b.** En «Dependencias», reemplazá «RF-29; RF-31; gestión documental del Presupuesto.» por «RF-29; RF-31; RF-35; gestión documental del Presupuesto.».

### Cambio 4 — US-016 (Tabla 27, Cargar propuesta comercial final en PDF)

**4.a.** En «Reglas de negocio», después de la oración «Si luego se guardan modificaciones técnicas o económicas, el PDF se considerará desactualizado desde el guardado, incluso antes de una nueva confirmación.», agregá:

> También se considerará desactualizado al registrarse una Solicitud de modificación del cliente (RF-35), aunque no se guarden modificaciones; si no se guardaron modificaciones económicas después de la última confirmación, bastará con cargar un PDF actualizado, sin confirmar nuevamente los datos económicos.

**4.b.** En «Requisitos relacionados», reemplazá «RF-34 para su envío externo.» por «RF-34 para su envío externo; RF-35 para la Solicitud de modificación del cliente.».

**4.c.** En «Criterios de aceptación», agregá estas dos filas inmediatamente después del escenario «cargar PDF actualizado»:

> **Escenario: solicitud de modificación del cliente**
> Dado un Presupuesto Enviado / pendiente de respuesta del cliente con PDF final vigente
> Cuando se registra una Solicitud de modificación del cliente
> Entonces el PDF se conserva y queda marcado como desactualizado
> Y no se permite volver a Para revisión interna hasta cargar uno actualizado.

> **Escenario: PDF actualizado sin modificaciones económicas**
> Dado un Presupuesto en Solicitud de modificación del cliente con PDF desactualizado
> Y sin modificaciones económicas guardadas después de la última confirmación
> Cuando el usuario carga un PDF actualizado conforme a RF-44
> Entonces el nuevo PDF queda vigente sin exigir una nueva confirmación de los datos económicos.

### Cambio 5 — US-018 (Tabla 29, Confirmar revisión y registrar el envío externo al cliente)

**5.a.** En «Reglas de negocio», al final, después de «…ni anterior a la carga del PDF final vigente.», agregá:

> El mensaje precargado de WhatsApp será «Hola, te enviamos la propuesta comercial del proyecto [Nombre del proyecto]. Quedamos a disposición.», con el nombre del proyecto registrado en el presupuesto; el usuario podrá modificarlo o borrarlo antes de enviarlo y no incluirá enlaces al PDF ni a otros documentos.

**5.b.** En el escenario «abrir WhatsApp mediante Click to Chat», reemplazá:

> Entonces se abre la conversación con el número del Cliente y un mensaje precargado

por:

> Entonces se abre la conversación con el número del Cliente y el mensaje precargado «Hola, te enviamos la propuesta comercial del proyecto [Nombre del proyecto]. Quedamos a disposición.», con el nombre del proyecto del presupuesto
> Y el mensaje no incluye enlaces al PDF ni a otros documentos

No cambies la línea final «Y la aplicación no adjunta ni envía ningún documento automáticamente.».

### Cambio 6 — US-019 (Tabla 30, Registrar la respuesta del cliente)

**6.a.** En «Reglas de negocio», reemplazá:

> Si el cliente solicita modificaciones, el presupuesto deberá pasar a estado Solicitud de modificación del cliente y volver a quedar habilitado para edición. Una vez realizadas las modificaciones solicitadas, el presupuesto deberá repetir el resumen y la confirmación de los datos económicos, la carga de un PDF final actualizado, la revisión interna y el registro del envío.

por:

> Si el cliente solicita modificaciones, el presupuesto deberá pasar a estado Solicitud de modificación del cliente y volver a quedar habilitado para edición; el PDF final vigente, si existe, quedará desactualizado conforme a RF-44. Una vez realizadas las modificaciones solicitadas, el presupuesto deberá repetir la carga de un PDF final actualizado, la revisión interna y el registro del envío. El resumen y la confirmación de los datos económicos deberán repetirse cuando se hayan guardado modificaciones económicas después de la última confirmación.

**6.b.** En «Requisitos relacionados», reemplazá «RF-36, RF-52» por «RF-36, RF-44, RF-52».

**6.c.** En el escenario «modificación», al final del texto agregá una línea:

> Y el PDF final vigente, si existe, quedará desactualizado conforme a RF-44.

**6.d.** En el escenario «reenviar después de modificar», reemplazá «Dado que se realizaron cambios» por:

> Dado que se guardaron modificaciones económicas después de la última confirmación

**6.e.** Inmediatamente después del escenario «reenviar después de modificar», agregá esta fila:

> **Escenario: reenviar sin modificaciones económicas**
> Dado un Presupuesto en Solicitud de modificación del cliente sin modificaciones económicas guardadas después de la última confirmación
> Cuando un usuario autorizado intenta reenviarlo al Cliente
> Entonces deberá cargar un PDF final actualizado y superar una nueva revisión antes de registrar un nuevo envío
> Y no se le exigirá confirmar nuevamente los datos económicos.

---

## Segunda pasada — puntos que no se aplicaron

Resultado de la primera pasada (12/12/2026): se aplicaron 13 de los 16 puntos. Quedaron pendientes 3.a, 4.a y 4.c, porque el Word tiene otra redacción que las copias de GitHub (las reglas de RF-44 y US-016 están numeradas y redactadas distinto; ya era así antes de S4-T29 y es aceptado, porque el criterio es la equivalencia funcional, ver [contraste-anteproyecto-rf-us.md](./contraste-anteproyecto-rf-us.md)). Además, en el escenario «modificación» de US-019 quedó un punto de más.

Uso: igual que antes, con **Control de cambios** activado. Copiá desde «Actuá como…» hasta el final.

---

Actuá como editor técnico del anteproyecto «Sistema de Gestión EOP». En la pasada anterior quedaron pendientes tres cambios porque el texto de referencia no coincidía. Ahora las referencias son el texto que figura en el documento. Hacé **solo** estas modificaciones y aplicá las mismas reglas obligatorias de la pasada anterior (no modificar ningún otro texto, no reformular, respetar el estilo, filas nuevas con el formato de dos columnas, no improvisar si una referencia no coincide y listar al final cada cambio).

### Cambio A — RF-44 (Cargar propuesta comercial final en formato PDF), Reglas de negocio

Inmediatamente después de la regla 11, que empieza «Una nueva confirmación que modifique los valores económicos confirmados exigirá revisar la vigencia del PDF», y antes de la regla que empieza «El PDF desactualizado deberá conservarse», agregá esta regla nueva en la misma lista numerada (las reglas siguientes se renumeran solas):

> El PDF final vigente también deberá considerarse desactualizado cuando se registre una Solicitud de modificación del cliente conforme a RF-35, aunque no se guarden modificaciones en los datos del presupuesto, porque corresponde a la propuesta sobre la que el cliente solicitó cambios. Si no se guardaron modificaciones económicas después de la última confirmación, no será necesario confirmar nuevamente los datos económicos para cargar el PDF actualizado.

### Cambio B — US-016 (Tabla 27, Cargar propuesta comercial final en PDF), Reglas de negocio

En la regla 1, al final, después de la oración «Los cambios temporales no guardados, su descarte y los guardados sin modificaciones no alterarán por sí solos la vigencia del PDF.», agregá en la misma regla:

> También quedará desactualizado al registrarse una Solicitud de modificación del cliente (RF-35), aunque no se guarden modificaciones; si no se guardaron modificaciones económicas después de la última confirmación, bastará con cargar un PDF actualizado, sin confirmar nuevamente los datos económicos.

### Cambio C — US-016 (Tabla 27), Criterios de aceptación

Inmediatamente después del escenario «cargar un PDF actualizado» (el último antes de «Prioridad»), agregá estas dos filas:

> **Escenario: solicitud de modificación del cliente**
> Dado un Presupuesto Enviado / pendiente de respuesta del cliente con PDF final vigente
> Cuando se registra una Solicitud de modificación del cliente
> Entonces el PDF se conserva y queda marcado como desactualizado
> Y no se permite volver a Para revisión interna hasta cargar uno actualizado.

> **Escenario: PDF actualizado sin modificaciones económicas**
> Dado un Presupuesto en Solicitud de modificación del cliente con PDF desactualizado
> Y sin modificaciones económicas guardadas después de la última confirmación
> Cuando el usuario carga un PDF actualizado conforme a RF-44
> Entonces el nuevo PDF queda vigente sin exigir una nueva confirmación de los datos económicos.

### Cambio D — US-019 (Tabla 30), escenario «modificación»

En la línea «Y deberá volver a quedar habilitado para edición.», quitá el punto final, porque ahora le sigue la línea «Y el PDF final vigente, si existe, quedará desactualizado conforme a RF-44.». No cambies nada más del escenario.
