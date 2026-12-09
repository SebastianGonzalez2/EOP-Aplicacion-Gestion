# Contraste del anteproyecto con los RF, RNF y US del repositorio

**Fecha:** 09/12/2026
**Estado:** grupo 1 aplicado en las copias de GitHub (rama `docs/S4-sincronizacion-anteproyecto`, sin commit). Se agregaron también tres precisiones que surgen del contraste con el código (sección 6). El código no se modificó. El Word se actualiza con el [prompt](./prompt-gpt-word-sincronizacion.md).
**Fuentes comparadas:**

- PDF del anteproyecto `20261022-AP-ATI-336757-321664 Final 2026.pdf` (versión del 09/12/2026).
- `docs/requerimientos/requerimientos-funcionales.md`, `requerimientos-no-funcionales.md` y `docs/historias-de-usuario/user-stories.md` en `main`.
- PR #147 (rama `docs/S4-cliente-activo-proyecto-derivado`), todavía sin integrar.

**Objetivo:** que el Word y GitHub sean funcionalmente equivalentes, aunque la redacción difiera. No se pierden criterios de aceptación ni decisiones aprobadas.

---

## 1. Resultado general

| | PDF | GitHub | Iguales o equivalentes | A corregir en GitHub | A corregir en Word | Cubiertos por PR #147 |
|---|---|---|---|---|---|---|
| RF | 109 | 109 | 99 | 6 (RF-05, 18, 20, 37, 38, 68) | 1 (RF-23) | 3 (RF-35, 52, 87) |
| RNF | 21 | 21 | 21 | 0 (solo una nota) | 0 (una aclaración opcional) | — |
| US | 76 | 76 | 68 | 4 (US-003, 011, 012, 042) | 3 (US-003, 009, 011) | 3 (US-019, 027, 055) |

Además, GitHub tiene notas viejas en RF-27, RF-69 y RNF-001 cuyo contenido ya coincide con el PDF (G11).

- La PR #147 deja RF-35, RF-52, RF-87, US-019, US-027 y US-055 **iguales al PDF**: contrastada con el mismo método, no queda ninguna diferencia de contenido. No se repite ese trabajo.
- Una US puede quedar en los dos grupos: US-003 y US-011 reciben del PDF lo que les falta y le pasan al Word lo que solo tiene GitHub. **Ninguna US se reemplaza entera.**
- Las 18 US fuera de alcance coinciden.

---

## 2. Grupo 1 — Cambios en GitHub para alinearlo con el Word

Todos son incorporaciones o precisiones del PDF. No se quita ningún criterio de GitHub que el PDF no cubra.

| # | Ítem | Cambio en GitHub | Pág. PDF |
|---|---|---|---|
| G1 | **RF-05** | Regla de guardado: agregar que Guardar borrador respeta la confirmación económica de **RF-31**. Cierre de sesión: los guardados son **independientes por presupuesto**, el cierre se completa solo si todos salen bien o se confirma el descarte, y «Continuar editando» deja la sesión activa. Recuperación: «si sigue disponible el **almacenamiento temporal**». Se conservan las precisiones de GitHub que ya son equivalentes (aislamiento entre usuarios, ejemplos de secciones). | 121 |
| G2 | **RF-18** | Regla 1 según el PDF: eliminar **cualquier** elemento de la tabla afecta solo a esa fila; solo se omite la confirmación al revisar las propuestas de la IA; los conceptos manuales piden confirmación (RNF-1). Es la misma decisión de S3-T37, con otra redacción. | 135 |
| G3 | **RF-20** | Solo el título: «Seleccionar referencia de proveedor y conservar **precio histórico**». El cuerpo es funcionalmente equivalente: que nombre y unidad no se editen desde la tabla lo garantiza también la regla 14 de US-011 del PDF (en un Material solo se edita la cantidad). | 136 |
| G4 | **RF-37** | Descripción: la planilla se genera «a partir de los **conceptos guardados y los valores económicos de una confirmación actualizada**». Regla 2: una nueva cotización **no desactualiza por sí sola la confirmación**. | 156 |
| G5 | **RF-38** | Regla 3: el sistema informa **si falta la primera confirmación o si hubo cambios económicos después**. Regla 4: el servidor rechaza **sin generar, sin descargar y sin modificar** el presupuesto. Regla 5: guardar sin modificaciones no desactualiza la confirmación. Dependencias: RF-37, RF-29 y RF-73. | 157 |
| G6 | **RF-68** | Volver a «Este conjunto de unidades **queda sujeto a validación con EOP**». Ver sección 4. Mismo ajuste en `docs/arquitectura/decisiones-tecnicas.md` (DT de `UnidadMedida`, línea 265), que dice «validadas con EOP». La lista de 14 unidades no cambia. | 186 |
| G7 | **US-003** | Se mantienen los 20 escenarios de GitHub. Se agregan del PDF: el PARA nuevo («…navegar a otras secciones y continuar posteriormente con los cambios que aún estén disponibles…»); en la descripción, que los **datos de formularios no enviados no forman parte del borrador** y que se respeta RF-31; la regla de **formulario sin enviar** (regresar o continuar sin incorporarlos), que es la decisión aprobada 2.8.3 de S3-T15, ya implementada; «**Solo puede editarse en estados editables**»; los guardados independientes al cerrar sesión; y el escenario «**salir de la pantalla con un formulario sin enviar**». | 245–250 |
| G8 | **US-011** | Se mantienen todos los escenarios de GitHub. Se agregan las reglas 20 a 22 del PDF: los recálculos siguen US-012; las operaciones respetan permisos y solo se hacen en presupuestos editables; **los cambios quedan pendientes hasta guardar el borrador o confirmar los datos económicos (RF-31)**, salvo descarte; y las operaciones desde información desactualizada se rechazan. Esto coincide con la decisión 8.2 de S3-T37. | 273–277 |
| G9 | **US-012** | Reglas 7, 8, 9 y 12 según el PDF. En particular, modificar o eliminar un concepto que **no es de la base no cambia el margen por ese solo hecho**. El escenario genérico «eliminar un concepto» se reemplaza por los tres del PDF: eliminar un concepto de un tipo base; eliminar uno que no es de la base; impedir eliminar el último de un tipo base. Los tres cubren todo lo que decía el de GitHub, así que no se pierde nada. | 278–283 |
| G10 | **US-042** | Si un guardado falla o el usuario elige «Continuar editando», la sesión sigue activa. Tras el cierre no quedan cambios temporales. Las referencias pasan a US-003 **y RF-05**. | 373 |
| G11 | **Notas viejas** | Reemplazar «el Word todavía no lo refleja» por «incorporado al anteproyecto (PDF del 09/12/2026)» en RF-05, RF-18, RF-27, RF-69, RNF-001, US-003 (dos notas), US-006, US-011, US-012 y US-042. Marcar como trasladada la tabla 8.4 de `sprint-3/consideraciones-documentacion.md` (RF-029 ya figura en el PDF). | — |
| G12 | **user-stories.md** | Quitar el texto sobrante después de US-074: «Evidencia de testing», «Manual de deploy», «Manual de Usuario», «Inventario de recursos utilizados» y «Tabla 82». | — |

### Equivalentes: no requieren cambio

- **RF:** RF-31, RF-44, RF-50, RF-57 y el cuerpo de RF-20.
- **RNF:** RNF-001 (misma decisión de S3-T37; solo hay que actualizar su nota en G11) y RNF-021. RNF-021 en GitHub agrega una aclaración y la referencia a DT-04.
- **US:** US-006, US-010A (mismo alcance que RF-20 + US-011), US-013, US-014, US-016 y US-032.

---

## 3. Grupo 2 — Cambios en el Word para alinearlo con decisiones válidas de GitHub

El prompt para GPT está en [`prompt-gpt-word-sincronizacion.md`](./prompt-gpt-word-sincronizacion.md).

| # | Ítem del Word | Qué falta | Respaldo de la decisión |
|---|---|---|---|
| W1 | **RF-23** regla 6 y **US-009** (escenario de nombre duplicado) | La comparación de nombres de Proveedor también ignora **tildes**. La ñ y la ü no se consideran tildes. | Decisión del equipo en S2-T10, implementada en `Proveedor.cs` (`NombreNormalizado` e índice único). RF-109 y US-072 la heredan porque remiten a las mismas reglas de unicidad. |
| W2 | **US-011** | Dos reglas y dos escenarios: **edición inválida** (informa el motivo y conserva el último estado válido) y **importes que no se pueden calcular** (rechazo con mensaje y conserva el borrador). Precisiones en tres escenarios: eliminar un concepto manual no toca el catálogo; tras eliminar el Margen se puede volver a agregar; conflicto entre pestañas incluso después de corregir un dato inválido, pidiendo actualizar la información. | S3-T37, decisiones 8.2 y 8.3 (auditorías) de `sprint-3/consideraciones-documentacion.md`; implementado y probado. |
| W3 | **US-003** | Guardar modificaciones y eliminaciones es **todo o nada**, y las filas eliminadas dejan de existir al guardar. Ante un conflicto entre pestañas se **pide actualizar la información**. Si el guardado falla, **se informa el error**. Requisitos relacionados: agregar **RF-69** y **RNF-1**. | S3-T15 (2.8) y S3-T37 (8.2); implementado. |
| W5 | **US-011** | Límites de cantidades, precios, importes y porcentaje de margen. | S3-T37, decisión 8.3; validado en el código (sección 6). |
| W6 | **RF-31 y US-013** | No se puede confirmar si los importes no se pueden calcular o si los totales no se pueden conservar con dos decimales. | S3-T37, decisión 8.3; validado en el código (sección 6). |
| W7 | **RF-44 y US-016** | La carga del PDF comercial exige una confirmación económica actualizada. | S4-T13; validado en el código (sección 6). |
| W8 | **US-042** | Agregar RF-05 a requisitos relacionados. | La regla 7 del PDF ya remite a RF-05. |
| W4 (opcional) | **RNF-21** | Aclaración: la validación comprueba el formato, **no que el RUT exista o esté activo ante la DGI**. | DT-04. No cambia el comportamiento; evita una lectura más amplia del requisito. |

---

## 4. Unidades de medida (RF-68): evidencia

| Fuente | Qué dice |
|---|---|
| PDF actual, RF-68 regla 2 (p. 186) | «Este conjunto de unidades queda sujeto a validación con EOP.» |
| PDF actual, informe del Sprint 1 (p. 81) | Se amplió de 5 a 14 unidades «manteniendo pendiente la validación definitiva de las unidades con EOP». |
| Commit `0babea9` (08/11/2026, S1-T35, PR #48) | Cambió el texto a «fue validada con EOP», con el mensaje «reflejar aprobación EOP de unidades RF-068». **No adjunta ni cita evidencia.** |
| Actas 1 a 5 (31/08 al 19/10/2026) | Son anteriores a la ampliación a 14 unidades (Sprint 1, noviembre); no pueden respaldarla. |
| Gmail | Sin resultados de EOP sobre unidades después del 15/10/2026. |
| `consideraciones-documentacion.md` de Sprint 3 y Sprint 4 | Sin registro de esa validación. |

**Conclusión:** no hay evidencia documental de la validación. Corresponde que GitHub diga «sujeto a validación», como el Word (G6). Si la aprobación existió por otro canal (reunión, WhatsApp, llamada), hay que registrarla con fecha y medio. Recién ahí se actualiza el Word, y GitHub queda como está hoy.

**Actualización (09/12/2026): validación confirmada.** Sebastián confirmó que EOP validó las 14 unidades que ofrece el formulario (mm, cm, m, km, cm², m², cm³, m³, ml, litro, g, kg, t y unidad). Queda pendiente registrar la fecha y el medio en que EOP dio esa validación. En consecuencia:

- RF-68 (regla 2) y `decisiones-tecnicas.md` pasan a decir que el conjunto **fue validado con EOP**.
- En el Word se cambia la misma frase de RF-68. El informe del Sprint 1 conserva su texto, porque en ese momento la validación estaba pendiente, y se le agrega una oración que indica que después se confirmó. El prompt está en [prompt-gpt-word-unidades.md](./prompt-gpt-word-unidades.md).
- El código no cambia: el enum `UnidadMedida` ya tiene esas 14 unidades.

---

## 5. Avisos para la implementación (no se tocó código)

- **US-003, formulario sin enviar:** el PDF la pide y la decisión 2.8.3 dice que S3-T15 la implementó. Conviene confirmar que la evidencia de testing del Sprint 3 la cubre.
- **US-012 y US-011:** los escenarios del PDF sobre eliminar un concepto fuera de la base, y sobre que los cambios quedan pendientes hasta confirmar, describen lo que hace S3-T37. Revisar que haya casos de prueba que los nombren.
- **RF-23:** el código queda igual. El cambio va en el Word (W1).

---

## 6. Contraste con lo implementado

Criterio acordado el 09/12/2026: lo implementado es correcto. Si un RF o una US no coincide con el código, se corrige el documento, en GitHub y en el Word.

**Alcance revisado.** Los RF y US con implementación en los sprints 1 a 4, según las matrices de trazabilidad y las PR de Sprint 4: Usuarios y acceso, Clientes, Proveedores y cuentas, Catálogo de materiales, alta y elaboración de presupuestos, guardado y navegación libre, conceptos y margen, cálculos y confirmación, Excel, carga del PDF comercial (validaciones) y Proyectos (alta, listado, filtros, ficha y estado). El análisis con IA (RF-11) no tiene implementación, así que no se contrastó.

**Cómo.** Se compararon las reglas de cada RF y US con las validaciones del servidor, sus mensajes, los permisos (`[Authorize]` y controles por Responsable), los casos de uso y los límites de la base.

**Coincide con lo implementado:**
- Usuarios: protección del último Administrador activo (rol e inactivación).
- Clientes: datos obligatorios, RUT, WhatsApp E.164 y al menos un correo.
- Proveedores: datos obligatorios, unicidad, lista fija de bancos y al menos una cuenta completa.
- Materiales: nombre único (ignora mayúsculas y espacios, no tildes, como dice RF-68), 14 unidades, búsqueda y filtros, edición de referencias.
- Presupuestos: Responsable automático, cliente activo, estados editables, código y correlativo de cuatro cifras.
- Guardado (US-003): todo lo que el PDF agregó está implementado, incluido el formulario sin enviar (S3-T15, decisión 2.8.3), los guardados independientes al cerrar sesión y la limpieza de la sesión.
- Confirmación (US-011, regla 21): confirmar guarda los cambios pendientes y la confirmación en una sola transacción.
- Eliminación del último concepto de un tipo base (US-012): el mensaje indica quitar el tipo de la base o eliminar el margen.
- Excel: requiere confirmación actualizada, permisos de consulta, solo lectura y sin archivo persistido.
- Proyectos: estados fijos sin restricciones de transición, permisos por Responsable, código `PRO-…`, coherencia de fechas, cliente y Responsable activos, y alta de cliente desde el formulario.

**El código hacía más de lo que decían los documentos.** Ni GitHub ni el Word lo mencionaban. Ya se agregó a GitHub; el Word se actualiza con los cambios 3, 5, 6, 7 y 8 del prompt.

| Comportamiento implementado | Dónde se documentó |
|---|---|
| Cantidades, precios e importes: hasta 18 cifras enteras y 10 decimales; margen de 0 a 99.999,9999 con 4 decimales. | US-011 |
| No se confirma si los importes no se pueden calcular o los totales no entran con dos decimales; se puede guardar el borrador. | RF-31, US-013 |
| Cargar el PDF comercial exige una confirmación económica vigente; si falta, se indica confirmar primero o de nuevo. | RF-44, US-016 |

**Observaciones sin cambio de documento:**
- Los correlativos de presupuestos y proyectos llegan hasta 9999, lo mismo que piden RF-01 y RF-48. Falta definir qué pasa al agotarse; la pregunta ya está abierta en `decisiones-tecnicas.md`.
- Los largos máximos de texto (nombres de 200 caracteres, nombre de usuario de 150, correos de 254 y número de cuenta de 50) son validaciones técnicas comunes (S1-T27). No se agregan a cada RF.
- La redirección al presupuesto recién creado (S4-T30) está en la PR #149.

## 7. Método

- Texto del PDF extraído con `pdftotext`, en modo normal y en modo `-layout` para las tablas de las US. Se separó por RF (desde la p. 118), por RNF y por US (desde la p. 239).
- Cada oración se buscó del otro lado, ignorando formato, numeración, mayúsculas y tildes. Las diferencias se revisaron a mano, lado a lado.
- Se descartaron como falsos positivos los números de página pegados al texto, los guiones perdidos al cortar línea y los títulos de escenarios partidos entre columnas.
- La PR #147 se contrastó con el mismo método sobre su rama remota.
