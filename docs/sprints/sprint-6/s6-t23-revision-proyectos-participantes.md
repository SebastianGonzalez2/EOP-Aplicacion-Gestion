# S6-T23 — Revisión de reglas de proyectos y participantes

## 1. Objetivo

Revisar las reglas de negocio, los permisos, los cambios
de responsable y las relaciones entre proyectos,
participantes y tareas antes de implementar las
funcionalidades correspondientes al Sprint 6.

## 2. Requerimientos relacionados

- US-029: Modificar información general del proyecto.
- US-031: Gestionar participantes del proyecto.
- RF-50: Modificación de proyectos.
- RF-56: Gestión de participantes.
- RF-62, RF-63 y RF-64: Gestión de tareas.
- RF-73: Permisos por rol.
- RF-75: Estado de los usuarios.
- RNF-1, RNF-4, RNF-10 y RNF-18.

## 3. Permisos por rol

| Acción | Operador responsable | Operador no responsable | Supervisor | Administrador |
|---|---|---|---|---|
| Consultar participantes | Sí | Sí | Sí | Sí |
| Modificar datos generales | Sí | No | Sí | Sí |
| Cambiar responsable | No | No | Sí | Sí |
| Agregar participantes | Sí | No | Sí | Sí |
| Quitar participantes | Sí | No | Sí | Sí |

Todos los permisos deberán comprobarse en el servidor.
Ser participante no otorga por sí mismo permisos de
administración sobre el proyecto.

## 4. Modificación de proyectos

Los datos modificables son:

- Nombre.
- Tipo de proyecto.
- Fecha de inicio.
- Fecha estimada de finalización.
- Responsable, exclusivamente por Supervisor o Administrador.

El cliente, el código interno y el medio de comunicación
del presupuesto asociado no podrán modificarse desde
la edición del proyecto.

Ambas fechas son obligatorias. La fecha estimada de
finalización debe ser igual o posterior a la fecha de inicio.

La modificación deberá realizarse sobre el mismo proyecto.

## 5. Cambio de responsable

- El nuevo responsable deberá ser un usuario activo.
- El responsable anterior dejará de ser participante.
- El nuevo responsable quedará incorporado como participante.
- Si ya participa, no deberá duplicarse su asociación.
- Si el responsable anterior tiene tareas asignadas en
  ese proyecto, deberá impedirse el cambio.
- No se reasignarán ni eliminarán tareas automáticamente.
- El cambio de responsable y las asociaciones de
  participantes deberán guardarse de forma consistente,
  sin modificaciones parciales.

## 6. Gestión de participantes

- Solo se podrán incorporar usuarios activos.
- No se permitirán participantes duplicados.
- El responsable actual no podrá retirarse manualmente.
- No se podrá retirar un participante que tenga tareas
  asignadas en el mismo proyecto, incluso si tienen
  un 100 % de avance.
- El retiro requerirá confirmación explícita.
- Quitar un participante eliminará únicamente su
  asociación con el proyecto, no al usuario.
- Inactivar un participante no eliminará sus relaciones
  existentes.

## 7. Revisión del código existente

- Proyecto.cs contiene el responsable y los participantes.
- ParticipanteProyecto.cs representa la relación entre
  un proyecto y un usuario.
- ParticipanteProyectoConfiguracion.cs utiliza una clave
  compuesta que impide participantes duplicados.
- PrepararProyectoNuevo incorpora automáticamente al
  responsable como participante.
- PermisosProyecto.cs centraliza reglas de autorización
  que podrán ampliarse en las tareas correspondientes.
- ValidadorFechasProyecto.cs permite reutilizar la
  validación del orden de las fechas.
- ConsultarProyectoDetalle y _SeccionParticipantes.cshtml
  permiten actualmente consultar los participantes.

## 8. Dependencias pendientes

El modelo de tareas del proyecto todavía no se encuentra
implementado en EopDbContext.

Deberá coordinarse esta dependencia antes de implementar
y dar por completas las restricciones de cambio de
responsable y retiro de participantes (S6-T14 y S6-T18).

La restricción de inactivación de usuarios responsables
de proyectos, correspondiente a RF-75 y S2-T08, fue
replanificada para el Sprint 7.

## 9. Escenarios de prueba a considerar

- Modificación por un operador responsable.
- Rechazo de modificación por un operador no responsable.
- Rechazo del cambio de responsable por un operador.
- Validación de tipos de proyecto y fechas.
- Protección de los campos no modificables.
- Cambio de responsable por Supervisor o Administrador.
- Rechazo de usuarios inactivos y participantes duplicados.
- Incorporación de un responsable que ya era participante.
- Rechazo del retiro del responsable actual.
- Rechazo del cambio de responsable con tareas asignadas.
- Rechazo del retiro de participantes con tareas asignadas.
- Comprobación de que no existan cambios parciales.
- Verificación de permisos mediante solicitudes directas
  al servidor.

## 10. Conclusión

Se revisaron los requerimientos funcionales y el código
existente, identificando las reglas y dependencias que
deberán respetarse durante la implementación.

Esta tarea es exclusivamente de análisis. No se modificó
código de producción ni se acredita la implementación
de las funcionalidades posteriores.