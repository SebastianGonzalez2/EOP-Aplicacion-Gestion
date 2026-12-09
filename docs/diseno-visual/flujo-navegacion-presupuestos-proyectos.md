# S4-T30 — Diseño de navegación entre presupuestos y proyectos

## Objetivo y alcance

Definir los accesos básicos entre presupuestos, proyectos y sus formularios, sin implementar pantallas ni anticipar otras tareas. Complementa el [flujo de presupuestos de S3-T26](flujo-pantallas-presupuesto.md) y la [guía visual aprobada](diseno-visual.md). Las decisiones y su seguimiento se registran en [consideraciones de Sprint 4](../sprints/sprint-4/consideraciones-documentacion.md#4-decisiones-de-navegación--s4-t30).

## Recorridos de navegación

| Origen | Acción | Destino o resultado esperado | Referencia | Situación al revisar |
|---|---|---|---|---|
| Inicio / menú lateral | Elegir Presupuestos o Proyectos | Listado del módulo elegido; Inicio permanece como bienvenida sin accesos directos | Guía visual, Parte C y §7; US-001, US-025 | Existente; US-002 se ajusta en A |
| Listado de presupuestos | Abrir un presupuesto | Pantalla del presupuesto, con los accesos existentes a elaboración, resumen y documentos conforme a permisos y estado | US-001, US-003, US-013; S3-T26 | Existente |
| Listado de presupuestos | Crear presupuesto | Formulario de alta | US-002, RF-01 | Existente |
| Formulario de alta de presupuesto | Confirmar alta correctamente | Abrir directamente la elaboración del presupuesto recién creado en Borrador | US-002, RF-01; decisión B | Pendiente de corregir redirección |
| Formulario de alta de presupuesto | Cancelar o seleccionar Presupuestos en la ruta | Regresar al listado de presupuestos sin efectuar el alta | Guía visual §9; decisión C | Pendiente de corrección |
| Elaboración / Resumen / Documentos / selección de material | Navegar por las acciones autorizadas de la pantalla | Destinos definidos en S3-T26, manteniendo Presupuestos como módulo activo | S3-T26; guía visual §7.2; decisión D | Recorridos existentes; pendiente corregir enlace activo |
| Listado de proyectos | Abrir proyecto | Ficha del proyecto seleccionado | US-025 | Existente |
| Listado de proyectos | Crear proyecto manualmente | Formulario de alta (Supervisor o Administrador); tras alta válida, ficha del proyecto creado | US-026, RF-48 | Existente |
| Ficha de proyecto | Abrir sección Presupuesto | Consultar información resumida y documentación disponible del presupuesto asociado; Excel a demanda según su condición de generación | US-028, US-032, RF-57, RF-37/38 | Pendiente de las tareas correspondientes |
| Ficha de proyecto sin presupuesto | Iniciar elaboración de presupuesto | Formulario que reutiliza cliente, nombre y tipo del proyecto, manteniendo la asociación al crear | US-032, RF-53 | Pendiente de las tareas correspondientes |
| Presupuesto sin proyecto asociado | Registrar aprobación con autorización | Iniciar formulario de creación derivada; completar conjuntamente aprobación y creación si es válido | US-027, RF-52 | Pendiente de las tareas correspondientes |
| Presupuesto con proyecto asociado | Registrar aprobación con autorización | No crear otro proyecto ni solicitar nuevamente sus datos | US-027, RF-52 | Pendiente de las tareas correspondientes |

La cancelación del formulario de creación derivada no confirma la aprobación ni crea el proyecto. Se conserva la relación máxima de un presupuesto por proyecto y un proyecto por presupuesto. Esta revisión no fija destinos adicionales que no estén definidos en los requerimientos.

## Permisos y continuidad

- Operador, Supervisor y Administrador tienen acceso a los listados de ambos módulos. La creación manual de presupuesto está permitida a los tres roles; la creación manual de proyecto solo a Supervisor y Administrador.
- Desde un proyecto sin presupuesto, solo el Operador Responsable, Supervisor o Administrador pueden iniciar su elaboración, conforme a RF-53. Se conservan los controles de RF-73 y la autorización del servidor (RNF-4); ocultar enlaces no sustituye esos controles.
- Se mantienen los estados editables y los accesos de retorno aprobados. La navegación libre y la conservación temporal de cambios pendientes de S3-T26 no se modifican.
- Los puntos C y D corresponden a desvíos de implementación de la guía visual. B es una precisión de navegación acordada. Los demás recorridos pendientes de sus tareas no se consideran defectos por no estar aún implementados.

## Verificación pendiente

La revisión documental no acredita la ejecución en navegador ni la corrección de B, C y D. Las correcciones se comprobarán en la rama de implementación correspondiente, incluyendo alta exitosa, alta inválida, retorno sin alta, marcado activo del menú y ausencia de regresiones de permisos o del flujo de presupuestos. No se modifica producción en esta tarea de análisis.
