# Consideraciones a la hora de documentar el Sprint 6

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 6  
**Fecha de apertura del registro:** 29/12/2026

## 1. Propósito del registro

Conservar las decisiones, aclaraciones y observaciones surgidas durante el Sprint 6 que deberán tenerse en cuenta al elaborar su documentación de cierre. Este registro es acumulativo y complementa la información de Trello.

## 2. Decisiones de S6-T01 — Registro textual del relevamiento

**Fecha de registro:** 29/12/2026  
**Fuente:** decisiones del integrante del equipo responsable de la tarea.  
**Trazabilidad:** US-004; RF-06 y RF-09; RNF-4, RNF-10 y RNF-14.

| Tema | Decisión |
|---|---|
| Dónde se escribe | En un panel «Relevamiento» de la pantalla de elaboración del presupuesto. El texto se guarda con «Guardar borrador», junto con los conceptos. |
| Largo del texto | Sin límite, como el campo `TextoActual` del modelo de datos (`nvarchar(max)`). |
| PDF comercial y datos confirmados | Cambiar solamente el relevamiento **no** los marca como desactualizados: son observaciones, no modificaciones técnicas ni económicas (RF-44). |

El panel muestra el texto y el botón «Editar relevamiento» abre un diálogo. «Aplicar cambios» deja el texto en el borrador temporal, con el mismo recorrido que la edición de un concepto.

### Diferencias con el anteproyecto para revisar en la documentación de cierre

- El boceto de US-004 muestra una pantalla separada, un contador «198/1000» y una lista de «Observaciones registradas». La implementación usa un panel en la pantalla existente, no tiene límite de caracteres y conserva **un único contenido textual**, como pide la historia de usuario.
- El boceto de US-005 muestra un contador «612/5000». Conviene actualizarlo o aclararlo al documentar las tareas de audio y transcripción.
- El modelo de datos se respeta: la entidad `Relevamiento` es 1 a 1 con `Presupuesto` y guarda `TextoActual` y `FechaUltimaModificacion`.

## 3. Decisiones de S6-T02 — Grabación de audio

**Fecha de registro:** 29/12/2026  
**Fuente:** decisiones del integrante del equipo responsable de la tarea.  
**Trazabilidad:** US-004; RF-07; RNF-4, RNF-9, RNF-10, RNF-13, RNF-14, RNF-17 y RNF-20.

| Tema | Decisión |
|---|---|
| Ubicación en pantalla | Integrada en el panel «Relevamiento» de la elaboración del presupuesto, con el botón «Grabar audio» junto a «Editar relevamiento» y la zona de grabación/vista previa debajo del texto. |
| Alcance del audio en S6-T02 | La grabación se realiza en el navegador con `MediaRecorder API` y se conserva preparada en memoria (`Blob`/`File`) marcada como «Pendiente de transcripción», con reproducción previa y opción de quitar para volver a grabar. La gestión temporal en servidor queda para S6-T04 y la transcripción para S6-T05. |
| Compatibilidad de formatos (RF-07 y dispositivos móviles) | Se selecciona automáticamente un formato admitido por RF-07 según el navegador: `audio/webm` (`.webm`) en Chrome, Edge, Firefox y Android; `audio/mp4` (`.m4a`) en Safari de iOS y macOS; o `audio/mpeg` (`.mp3`) / `audio/wav` (`.wav`) si estuvieran disponibles. Si el navegador solo graba en un formato fuera de RF-07, se rechaza e informa al usuario. |
| Límite técnico de grabación | Tope técnico preventivo de **25 MB** (límite de la API de transcripción de OpenAI), sin fijar un tope arbitrario de minutos. Al acercarse al límite, la grabación se detiene automáticamente con aviso y conserva el audio preparado. |

### Notas para la integración con S6-T03, S6-T04 y S6-T05

- La vista parcial `_GrabadorAudioRelevamiento.cshtml` y `grabacion-audio-relevamiento.js` exponen el estado (`data-estado-audio`), el gancho `data-audio-externo-pendiente`, los eventos personalizados (`eop:audio-grabacion-*`) y `window.eopGrabadorAudioRelevamiento` para conectar la carga de archivos (S6-T03), la gestión temporal en servidor (S6-T04) y la transcripción (S6-T05) sin reescribir la grabación.
- El límite de 25 MB y las extensiones admitidas (`.mp3`, `.m4a`, `.wav`, `.webm`) quedaron centralizados en `ReglasAudioRelevamiento` (`Core/ServiciosDominio/Presupuestos`) para reutilizarlos en las validaciones del servidor de las tareas siguientes.
