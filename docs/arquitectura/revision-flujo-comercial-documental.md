# S4-T29 — Revisión del flujo comercial y documental

Revisión de análisis y diseño ([Trello](https://trello.com/c/UmI6UPAA)): no se modificó código. Se contrastó el flujo de presupuestos desde la confirmación económica hasta la aprobación (resumen, Excel, PDF comercial, revisión interna, envío externo, respuestas del cliente, vencimiento y creación derivada del proyecto) con US-013, US-014, US-016 a US-020 y US-027 y con RF-02, RF-31 a RF-38, RF-44, RF-52 y RF-91.

Las decisiones tomadas a partir de esta revisión están registradas en [consideraciones-documentacion.md](../sprints/sprint-4/consideraciones-documentacion.md#7-decisiones-de-la-revisión-del-flujo-comercial-y-documental--s4-t29), sección 7.

## 1. Resultado

No se encontraron defectos en lo implementado por S4-T15, S4-T16 y S4-T25. Se detectó un dato faltante para el registro del envío (sección 4.1) y tres puntos que requerían una decisión antes de implementar las tareas siguientes (sección 4.2). Lo que todavía no existe corresponde a tareas posteriores y no se considera un defecto.

## 2. Estado revisado (12/12/2026)

| Tarea | Estado | Referencia |
|---|---|---|
| S4-T15 — Sustitución y vigencia del PDF (US-016) | Implementada, pendiente de revisión e integración | PR #158, contra `main`, CI aprobada |
| S4-T16 — Solicitud de revisión interna (US-017) | Implementada, pendiente de revisión e integración | PR #159, apilada sobre la rama de S4-T15; se integra después de la #158 |
| S4-T25 — Formulario de creación derivada (US-027) | Implementada, pendiente de revisión e integración | PR #160, contra `main`, CI aprobada |
| S4-T17 a S4-T24 y S4-T27 | Pendientes de implementación (sin ramas) | — |

## 3. Qué se verificó

| Tema | Resultado | Dónde |
|---|---|---|
| Vigencia del PDF comercial | Correcto. Queda desactualizado al guardar cambios reales en los conceptos y al reconfirmar con importes o cotización distintos. Guardar sin cambios no lo afecta y una nueva confirmación no le devuelve la vigencia (RF-44). La vigencia se decide en un solo lugar. | `Presupuesto.PdfComercialVigente`, `ConfirmarDatosEconomicos`, `RepositorioConceptosPresupuesto` |
| Relación entre PDF y confirmación | Correcto. Cargar el PDF exige una confirmación al día y todo guardado económico desactualiza ambos en la misma operación; por lo tanto, un PDF vigente implica una confirmación al día. | `GuardarPdfComercialPresupuesto` |
| Sustitución del PDF | Correcto. Reemplaza sin historial, conserva la nomenclatura `Pres. AAAAMMDD - Nombre del Proyecto.pdf` y no borra el archivo anterior de Azure. Solo se puede cargar en estados editables, así que el PDF enviado no se reemplaza después del envío (RF-34). | `GuardarPdfComercialPresupuesto`, `PermisosConceptosPresupuesto.PuedeEditar` |
| Envío a revisión interna | Correcto. Solo desde Borrador o Solicitud de modificación del cliente, con datos confirmados al día y PDF vigente; el Operador debe ser el Responsable. El servidor vuelve a comprobarlo todo con la fila bloqueada. | `ReglasRevisionInternaPresupuesto`, `RepositorioPresupuestos.EnviarARevisionInternaSiCumpleAsync` |
| Creación derivada (formulario) | Correcto. Solo Supervisor y Administrador, en el GET y en el POST. Exige presupuesto Enviado / pendiente de respuesta, sin proyecto y con cliente activo, y lo vuelve a comprobar al enviar. Todavía no guarda nada: la operación conjunta corresponde a S4-T27. | `PrepararProyectoDerivado`, `ProyectosController.CrearDesdePresupuesto` |
| Vínculo presupuesto–proyecto | Correcto. `Presupuesto.ProyectoId` anulable, uno a uno, clave foránea `Restrict` e índice único filtrado, como anticipó S4-T28. | `PresupuestoConfiguracion`, migración `S4_T25_VincularPresupuestoConProyecto` |
| Integración de las tres PR | Sin conflictos. Las ramas de S4-T15/S4-T16 y S4-T25 modifican `Presupuesto` y el snapshot del modelo; al combinarlas compila y EF no detecta cambios de modelo sin migración. | Sección 7 |

## 4. Hallazgo y decisiones

### 4.1. Fecha de carga del PDF

RF-34 y US-018 exigen rechazar una fecha de envío anterior a la carga del PDF final vigente, pero el presupuesto no guarda esa fecha. El MER del anteproyecto sí la incluye en Presupuesto. **Decisión:** agregarla en S4-T15 (PR #158), antes de integrarla.

### 4.2. Puntos que requerían una decisión

1. **Solicitud de modificación sin cambios guardados.** RF-32 y RF-35 piden un PDF actualizado después de una solicitud de modificación, pero según RF-44 el PDF solo perdía vigencia al guardar cambios. **Decisión:** registrar la Solicitud de modificación deja desactualizado el PDF vigente; la reconfirmación económica se exige solo si se guardaron modificaciones económicas. Modifica RF-35, RF-44, US-016 y US-019.
2. **Vencimiento en el Sprint 4.** S4-T18 calcula el vencimiento y S4-T24 controla los vencidos, pero la reapertura (US-020) es del Sprint 7. **Decisión:** S4-T24 comprueba el vencimiento al intentar responder, marca Vencido y bloquea la respuesta; hasta el Sprint 7 un presupuesto vencido no puede reabrirse. No cambian los requerimientos (RF-36 ya lo establece).
3. **Mensaje precargado de WhatsApp.** RF-34 no definía el texto. **Decisión:** «Hola, te enviamos la propuesta comercial del proyecto [Nombre del proyecto]. Quedamos a disposición.», editable por el usuario en WhatsApp y sin enlaces al PDF (RNF-5). Precisa RF-34 y US-018.

## 5. Recomendaciones para las tareas pendientes

No modifican requerimientos: aplican lo que RF-33, RF-34, RF-36, RF-44 y RF-52 ya establecen.

**S4-T17 — Acceso al registro del envío**
- RF-33 y RF-35 piden que «Confirmar presupuesto» y las respuestas del cliente estén disponibles desde el **listado** de presupuestos; pueden ofrecerse además desde el presupuesto.
- Falta una acción para **descargar el PDF vigente** (RF-44, RF-33). Debe servirse a través de la aplicación con control de permisos, nunca con una URL pública (RNF-5).
- El número de WhatsApp se guarda en E.164 con «+»; Click to Chat lo necesita solo con dígitos.
- Si el PDF quedó desactualizado con el presupuesto en Para revisión interna, el botón debe aparecer deshabilitado e informar que falta un PDF vigente, como hace hoy el envío a revisión interna.

**S4-T18 y S4-T19 — Registro y validaciones del envío**
- Guardar medio (Correo electrónico o WhatsApp), fecha de envío y fecha de vencimiento. Las fechas se comparan en hora de Uruguay (`ZonaHorariaUruguay`), y «hoy» sale del reloj inyectable (`TimeProvider`).
- Mientras está en Para revisión interna, el presupuesto sigue siendo editable. El registro del envío debe bloquear la fila del presupuesto, como S4-T16, y volver a exigir «Para revisión interna y PDF vigente» al guardar.
- El plazo de vigencia no tiene tope ([DT-11, aspectos sin definir, punto 2](decisiones-tecnicas.md)); al sumarlo a la fecha de envío hace falta un límite técnico.

**S4-T22 y S4-T24 — Solicitud de modificación y validaciones de respuestas**
- S4-T22 marca el PDF desactualizado reutilizando `Presupuesto.MarcarPdfComercialDesactualizado` (S4-T15).
- La decisión de si un presupuesto está vencido es una regla pura: corresponde a un servicio de dominio reutilizable por US-020.

**S4-T27 — Aprobación y creación transaccional**
- Crear el proyecto y pasar el presupuesto a Aprobado con su `ProyectoId` en una sola transacción. La actualización del presupuesto debe exigir que siga Enviado / pendiente de respuesta y sin proyecto, para que un doble envío no cree dos proyectos.
- Volver a comprobar que el cliente esté activo dentro de la misma transacción (RF-52).
- Al terminar, dirigir a la ficha del nuevo proyecto (RF-52).

## 6. Observaciones menores

- El indicador de etapas de Documentos no marca la etapa de revisión interna como actual (H1 de la verificación de S4-T16). Es informativo.
- RF-91 no permite cancelar desde Solicitud de modificación del cliente ni desde Vencido. Es coherente con el texto; conviene confirmarlo al implementar US-021 (Sprint 7).

## 7. Pruebas

Se combinaron las ramas de las tres PR en una copia temporal: sin conflictos, compilación sin errores y `dotnet ef migrations has-pending-model-changes` sin cambios pendientes. Se ejecutó la suite completa contra SQL Server real (LocalDB): 2697 correctas, 0 fallidas y 2 omitidas (ninguna de SQL Server).
