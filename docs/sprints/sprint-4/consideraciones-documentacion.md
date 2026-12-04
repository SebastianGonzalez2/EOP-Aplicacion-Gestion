# Consideraciones a la hora de documentar el Sprint 4

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 4  
**Fecha de apertura del registro:** 04/12/2026

## 1. Propósito del registro

Conservar las modificaciones de requerimientos, decisiones y observaciones surgidas durante el desarrollo del Sprint 4 para incorporarlas posteriormente a la documentación del sprint. Este registro es acumulativo, no sustituye el anteproyecto en Word ni modifica por sí mismo la especificación oficial. Antes de cerrar la documentación, verificar la aprobación conforme al proceso de gestión de cambios, la sincronización de las fuentes y las evidencias de implementación y pruebas.

## 2. Cambio funcional — Coherencia cronológica de las fechas de Proyecto

**Fecha:** 04/12/2026  
**Tarea de origen:** S4-T04 — Crear formulario de proyectos (US-026).  
**Clasificación:** modificación de requerimientos existentes; no se crean nuevos RF, RNF ni US.  
**Estado al abrir el registro:** decisión acordada durante el desarrollo; actualización del Word reportada para cuatro secciones, otras dos solicitadas y pendientes de confirmación; copias Markdown pendientes de sincronización; revisión de código y aprobación del cambio según el procedimiento del equipo pendientes de verificar.

### 2.1. Comportamiento previsto originalmente

La especificación contemplaba la Fecha de inicio y la Fecha estimada de finalización al crear un Proyecto manualmente o desde un presupuesto aprobado y permitía modificarlas posteriormente por los usuarios autorizados. No establecía explícitamente la relación cronológica entre ambas.

### 2.2. Motivo del cambio

Durante la implementación de S4-T04 se identificó la necesidad de impedir que un proyecto tenga una fecha estimada de finalización anterior a su fecha de inicio. Esta restricción evita datos cronológicamente incoherentes y admite proyectos cuya duración prevista sea de un solo día.

### 2.3. Regla de negocio acordada

La Fecha estimada de finalización deberá ser igual o posterior a la Fecha de inicio. Si la finalización estimada es anterior, el sistema deberá rechazar la operación e informar al usuario mediante un mensaje de validación. Ambas fechas pueden coincidir. La regla se aplica a la creación manual, a la modificación de una o ambas fechas (considerando sus valores resultantes) y a la creación derivada de la aprobación de un presupuesto sin proyecto asociado.

En la creación derivada, se mantiene la regla existente de completar conjuntamente la aprobación del presupuesto y la creación del proyecto: si las fechas son inválidas, no se crea el proyecto ni se confirma definitivamente la aprobación. No se modifica el flujo de aprobación de un presupuesto ya asociado a un proyecto.

No cambian los permisos, la obligatoriedad de los campos, los estados, las relaciones ni el alcance de las operaciones existentes.

### 2.4. Impacto en requerimientos e historias de usuario

| Artefacto | Cambio |
|---|---|
| RF-048 — Crear proyecto manualmente | Incorporar la restricción cronológica en la creación. |
| US-026 — Crear un proyecto manualmente | Incorporar la regla y los criterios de aceptación. |
| RF-050 — Modificar información general de un proyecto | Validar el orden de las fechas resultantes al modificar una o ambas. |
| US-029 — Modificar información general del proyecto | Incorporar la regla y los criterios de aceptación de modificación. |
| RF-052 — Iniciar creación de proyecto a partir de un presupuesto aprobado | Aplicar la misma restricción al crear el proyecto derivado. |
| US-027 — Crear un proyecto al aprobar un presupuesto | Incorporar la regla y los criterios de aceptación, respetando la consistencia conjunta con la aprobación. |

No se agregan identificadores nuevos. Se mantiene la trazabilidad existente y se respetan las validaciones del servidor (RNF-010 y RNF-018).

### 2.5. Criterios de aceptación a incorporar y verificar

Para cada flujo aplicable, utilizando el formato Dado, Cuando, Entonces:

- Finalización estimada anterior al inicio: rechazar la operación, mostrar un mensaje de validación y no persistir cambios inválidos.
- Finalización estimada igual al inicio: permitir la operación si se cumplen las demás validaciones.
- Finalización estimada posterior al inicio: permitir la operación si se cumplen las demás validaciones.

En la edición, contemplar cambios de una sola fecha y de ambas. En la creación desde presupuesto, verificar que una fecha inválida no confirme la aprobación ni cree un proyecto, conforme a las reglas existentes.

### 2.6. Implementación y pruebas informadas

Claude informó que S4-T04 incorpora `ValidadorFechasProyecto.cs` en Core, utilizado desde `ProyectosController.cs` para la validación del servidor, y una aclaración visual en `Crear.cshtml`. Informó cuatro casos de prueba en `FormularioCrearProyectoTests.cs`: finalización un día anterior, un año anterior, el mismo día y un día posterior.

Resultado informado por Claude: compilación sin errores (12 advertencias preexistentes), 2319 pruebas correctas, 0 fallidas y 2 omitidas. La comprobación posterior del comportamiento en navegador no se repitió. Estos resultados no fueron verificados independientemente al registrar el cambio; la revisión del código y la validación manual siguen pendientes.

Según el mismo informe, la base de datos no impone la restricción. El futuro guardado debe reutilizar la validación del servidor; también deberá considerarse en la modificación y en la creación desde presupuesto cuando correspondan sus tareas. No adelantar esas implementaciones como parte de S4-T04.

### 2.7. Pendientes y seguimiento

- [x] Registrar el motivo, la regla acordada y los artefactos afectados.
- [x] Solicitar y recibir confirmación de GPT en Word sobre RF-048, RF-050, US-026 y US-029 (actualización informada por el usuario; texto final no verificado en esta revisión).
- [ ] Confirmar la actualización de RF-052 y US-027 en Word y guardar la versión oficial.
- [ ] Sincronizar únicamente las secciones afectadas en `docs/requerimientos/requerimientos-funcionales.md` y `docs/historias-de-usuario/user-stories.md` con el Word definitivo.
- [ ] Verificar y registrar la aprobación del cambio según el proceso de gestión de cambios del equipo.
- [ ] Revisar código, compilación, pruebas y comportamiento real de S4-T04 antes de integrar.
- [ ] Verificar la reutilización de la regla al implementar el guardado y los otros flujos en sus respectivas tareas.
- [ ] Incorporar el cambio y su justificación a la documentación final del Sprint 4, diferenciando modificación de requerimientos de nuevos requerimientos y vinculando las evidencias correspondientes.
