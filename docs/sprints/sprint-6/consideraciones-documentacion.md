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
