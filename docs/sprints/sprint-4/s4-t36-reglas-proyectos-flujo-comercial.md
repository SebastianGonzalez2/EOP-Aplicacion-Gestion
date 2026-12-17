# S4-T36 — Documentación de reglas de proyectos y flujo comercial

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 4  
**Fecha:** 17/12/2026  

## 1. Objetivo

Documentar las reglas de negocio implementadas durante el Sprint 4
para la gestión inicial de proyectos y el flujo comercial de
presupuestos.

El objetivo es facilitar la comprensión, el mantenimiento y la
verificación del funcionamiento del sistema, manteniendo la
trazabilidad con los requerimientos funcionales y las historias
de usuario.

Este documento describe las funcionalidades implementadas y
distingue aquellas que todavía están pendientes de integración
o corresponden a sprints posteriores.

No introduce nuevas reglas de negocio ni modifica los
requerimientos aprobados.

## 2. Gestión de proyectos

### 2.1. Creación manual de proyectos

Un proyecto puede crearse manualmente sin necesidad de contar
con un presupuesto asociado.

La creación está permitida únicamente a usuarios activos con
rol Supervisor o Administrador.

Los datos necesarios son:

- Nombre del proyecto.
- Cliente registrado y activo.
- Tipo de proyecto.
- Responsable activo.
- Fecha de inicio.
- Fecha estimada de finalización.

El nombre es obligatorio y admite hasta 200 caracteres.

El tipo de proyecto debe corresponder a uno de los tipos fijos
definidos por el sistema.

El usuario no selecciona el código interno ni el estado inicial
del proyecto.

Una vez completada correctamente la creación, el sistema
redirige al usuario a la ficha del proyecto.

**Trazabilidad:** US-026, RF-48, RF-49 y RF-73.

### 2.2. Validación de fechas

La fecha de inicio y la fecha estimada de finalización son
obligatorias.

La fecha estimada de finalización debe ser igual o posterior
a la fecha de inicio.

Ejemplos:

| Inicio | Finalización | Resultado |
|---|---|---|
| 10/01/2027 | 15/01/2027 | Válido |
| 10/01/2027 | 10/01/2027 | Válido |
| 10/01/2027 | 09/01/2027 | Inválido |

Esta validación se aplica tanto a la creación manual como a
la creación de proyectos derivados de presupuestos.

La regla se centraliza en ValidadorFechasProyecto y se
utiliza desde PrepararProyectoNuevo.

**Trazabilidad:** RF-48, RF-52, RNF-10 y RNF-18.

### 2.3. Código interno del proyecto

El código es generado automáticamente por el sistema.

Su estructura es:

PRO-AAAAMMDD-NOMBRE DEL PROYECTO-####

Donde:

- PRO identifica un proyecto.
- AAAAMMDD representa su fecha de creación en Uruguay.
- NOMBRE DEL PROYECTO corresponde al nombre registrado.
- #### representa el correlativo global de cuatro cifras.

Ejemplo:

PRO-20261217-INSTALACIÓN ELÉCTRICA-0001

El correlativo es independiente del utilizado por los
presupuestos.

Los proyectos creados manualmente y los derivados de
presupuestos utilizan la misma secuencia de proyectos.

El código permanece asociado al proyecto durante todo
su ciclo de vida y no se modifica al cambiar su nombre.

La generación utiliza GeneradorCodigoProyecto y
RepositorioProyectos.

SQL Server garantiza la unicidad del código y del
correlativo.

La secuencia puede presentar saltos si una transacción
no se completa. No se exige una numeración sin saltos.

**Trazabilidad:** RF-48 y RF-52.

### 2.4. Responsable y participantes

Todo proyecto debe contar con un responsable activo
al momento de su creación.

El responsable se incorpora automáticamente como
participante del proyecto.

No se requiere una segunda acción del usuario.

Un usuario no puede aparecer más de una vez como
participante del mismo proyecto.

La base de datos garantiza esta restricción mediante
la clave compuesta ProyectoId y UsuarioId.

La inactivación posterior de un usuario no elimina
automáticamente sus relaciones históricas.

La administración manual de participantes y el cambio
de responsable tienen reglas adicionales que no se
consideran implementadas por este documento.

**Trazabilidad:** RF-48, RF-52 y RF-56.

### 2.5. Estados del proyecto

El sistema admite exactamente cinco estados:

| Estado | Significado |
|---|---|
| Pendiente de inicio | El proyecto fue creado, pero todavía no comenzó. |
| En ejecución | El proyecto se encuentra en desarrollo. |
| En pausa | La ejecución fue detenida temporalmente. |
| Finalizado | El trabajo previsto fue completado. |
| Cancelado | Se decidió detener anticipadamente el proyecto. |

Todo proyecto nuevo comienza automáticamente en
Pendiente de inicio.

El cambio de estado es manual y debe realizarse
mediante una acción confirmada por el usuario.

Los estados no cambian automáticamente por el
transcurso del tiempo.

No existe un motor que obligue a recorrer los estados
en un orden determinado.

El usuario autorizado puede seleccionar cualquiera
de los estados definidos por el sistema.

La lógica de autorización se encuentra en
PermisosProyecto y CambiarEstadoProyecto.

**Trazabilidad:** US-030, RF-51 y RF-73.

### 2.6. Listado y consulta de proyectos

El listado permite consultar:

- Código.
- Nombre.
- Cliente.
- Estado.
- Tipo de proyecto.
- Responsable.
- Fecha de inicio.

Se permite buscar por nombre y combinar filtros por:

- Cliente.
- Estado.
- Tipo de proyecto.
- Responsable.

Cuando se aplican varios filtros, los resultados
deben cumplir todos los criterios seleccionados.

Las consultas no modifican los datos registrados.

Desde el listado se puede acceder a la ficha del
proyecto correspondiente.

La ficha básica permite consultar los datos generales,
las fechas y los participantes asociados.

Las funcionalidades de las secciones posteriores de
la ficha no se consideran completas por la sola
existencia de sus accesos o pestañas.

**Trazabilidad:** US-025, US-028, RF-46, RF-47,
RF-54 y RF-55.

## 3. Permisos y restricciones

Los roles definidos por el sistema son:

- Operador.
- Supervisor.
- Administrador.

No se permiten excepciones individuales ni la
creación de nuevos roles.

| Operación | Operador | Supervisor | Administrador |
|---|---|---|---|
| Consultar proyectos | Sí | Sí | Sí |
| Crear proyecto manual | No | Sí | Sí |
| Crear proyecto derivado | No | Sí | Sí |
| Cambiar estado de proyecto | Solo responsable | Sí | Sí |
| Cargar PDF comercial | Solo responsable del presupuesto | Sí | Sí |
| Enviar a revisión interna | Solo responsable del presupuesto | Sí | Sí |
| Registrar envío comercial | No | Sí | Sí |
| Registrar respuesta comercial | No | Sí | Sí |

Todas las operaciones están sujetas a sus condiciones
funcionales y a la habilitación del usuario.

Ser participante de un proyecto no autoriza por sí
solo a un Operador a cambiar su estado.

Ocultar una acción en la interfaz no sustituye
la comprobación de permisos en el servidor.

**Trazabilidad:** RF-73, RNF-4, RNF-10 y RNF-18.

## 4. Flujo comercial del presupuesto

### 4.1. Confirmación de datos económicos

Antes de continuar hacia la documentación comercial,
el usuario debe confirmar los datos económicos del
presupuesto.

La confirmación conserva:

- Total confirmado en UYU.
- Total confirmado en USD.
- Cotización utilizada.
- Fecha de publicación de la cotización.
- Fecha de confirmación.

Confirmar los datos no implica enviar el presupuesto
a revisión interna ni al cliente.

Si posteriormente se guardan modificaciones económicas,
la confirmación queda desactualizada y debe repetirse.

Los últimos valores confirmados se conservan hasta
una nueva confirmación exitosa.

**Trazabilidad:** US-013, RF-29 y RF-31.

### 4.2. Generación del Excel

La planilla económica se genera y descarga a demanda
cuando existe una confirmación económica actualizada.

El Excel conserva los datos históricos y los valores
económicos correspondientes al presupuesto.

No se guarda una copia ni un historial de versiones
del Excel dentro de la aplicación.

Generar o descargar el Excel no cambia el estado
del presupuesto.

**Trazabilidad:** US-014, RF-37 y RF-38.

### 4.3. Carga del PDF comercial

La propuesta comercial es elaborada externamente por EOP.

La aplicación permite cargar el documento final en
formato PDF cuando existe una confirmación económica
actualizada y el presupuesto admite edición.

El archivo se almacena de forma privada en Azure
Blob Storage.

En la base de datos se conservan los datos necesarios
para identificar el documento, su referencia, fecha
de carga y vigencia.

No se almacena el contenido binario del PDF en SQL Server.

El sistema no genera automáticamente el Word comercial
ni verifica automáticamente el contenido económico
del PDF cargado.

Al cargar un nuevo PDF se sustituye la referencia de
la propuesta vigente, sin implementar un historial
de versiones consultable por el usuario.

**Trazabilidad:** US-016, RF-44, RNF-5 y RNF-6.

### 4.4. Vigencia del PDF comercial

El PDF puede quedar desactualizado cuando:

- Se guardan modificaciones técnicas o económicas
  después de su carga.
- Se confirma nuevamente con importes o cotización
  diferentes.
- Se registra una solicitud de modificación del cliente.

Un PDF desactualizado se conserva, pero no permite
completar las operaciones que requieren una propuesta
vigente.

Confirmar nuevamente los datos económicos no devuelve
por sí solo la vigencia al PDF.

Para recuperar su vigencia debe cargarse una propuesta
comercial actualizada, cumpliendo las condiciones
correspondientes.

Guardar sin modificaciones reales no desactualiza
por sí solo la confirmación ni el PDF.

**Trazabilidad:** US-013, US-016, US-019 y RF-44.

## 5. Revisión interna

Un presupuesto puede enviarse a revisión interna
desde los estados:

- Borrador.
- Solicitud de modificación del cliente.

Para realizar esta operación se requiere:

- Usuario autorizado.
- Datos económicos confirmados y actualizados.
- PDF comercial vigente.

Al completar la acción, el presupuesto pasa a
Para revisión interna.

Esta operación no envía documentación al cliente.

El presupuesto continúa siendo editable según
las restricciones de estado y permisos.

Las condiciones se verifican nuevamente en el
servidor antes de guardar el cambio.

La regla se encuentra centralizada en
ReglasRevisionInternaPresupuesto.

**Trazabilidad:** US-017, RF-32 y RF-73.

## 6. Registro del envío comercial

### 6.1. Confirmación de revisión interna

Solo Supervisor y Administrador pueden registrar
el envío comercial al cliente.

El presupuesto debe encontrarse en Para revisión
interna y disponer de un PDF vigente.

La revisión interna se confirma en el mismo acto
en que se registra el envío externo.

No existe una confirmación independiente que
deba conservarse antes del registro del envío.

### 6.2. Medios de envío

Los medios admitidos son:

- Correo electrónico.
- WhatsApp.

El envío real se realiza fuera de la aplicación.

El sistema no envía automáticamente correos,
mensajes ni archivos PDF al cliente.

La opción Abrir WhatsApp permite abrir la
conversación mediante Click to Chat con un
mensaje precargado y editable.

El mensaje no contiene enlaces públicos a
documentos privados.

Abrir WhatsApp o seleccionar un medio no
constituye una confirmación del envío.

### 6.3. Validación de la fecha

La fecha de envío:

- Es obligatoria.
- No puede ser posterior a la fecha actual.
- No puede ser anterior a la fecha de carga
  del PDF vigente.

Las comparaciones utilizan el día calendario
correspondiente a Uruguay.

### 6.4. Confirmación del envío

Al confirmar expresamente que el envío fue
realizado, el sistema registra:

- Medio de envío.
- Fecha de envío.
- Fecha de vencimiento.

El presupuesto pasa a:

Enviado / pendiente de respuesta del cliente.

Se conservan los importes, la cotización
confirmada y el PDF comercial.

Si el usuario cancela o no confirma, no se
registra un nuevo envío ni cambia el estado.

En caso de un nuevo envío válido, se conservan
los datos correspondientes al último envío
registrado.

**Trazabilidad:** US-018, RF-33, RF-34 y RF-36.

## 7. Respuesta del cliente

Las respuestas comerciales se registran manualmente
por un Supervisor o Administrador activo.

El presupuesto debe encontrarse en estado
Enviado / pendiente de respuesta del cliente.

Las acciones disponibles son:

- Aprobar.
- Rechazar.
- Solicitud de modificación.

Todas requieren confirmación explícita.

Cancelar la confirmación no debe producir
cambios en el presupuesto.

### 7.1. Aprobación

Si el presupuesto ya tiene un proyecto asociado,
se registra la aprobación sin crear otro proyecto.

La inactivación del cliente no impide por sí sola
aprobar un presupuesto que ya tiene proyecto.

El sistema no reactiva automáticamente al cliente.

Si el presupuesto no tiene proyecto, se inicia el
formulario de creación derivada.

La aprobación definitiva se registra únicamente
cuando la creación del proyecto se completa
correctamente.

### 7.2. Rechazo

Para registrar un rechazo debe seleccionarse
obligatoriamente uno de los ocho motivos:

1. Precio elevado.
2. Falta de presupuesto o recursos del cliente.
3. Proyecto postergado / no es prioridad actualmente.
4. Selección de otro proveedor o competidor.
5. La propuesta no se ajusta a la necesidad del cliente.
6. Falta de aprobación interna del cliente.
7. El cliente ya cuenta con otra solución o proveedor.
8. Otro.

La categoría Otro no exige un texto libre adicional.

El estado Rechazado y el motivo seleccionado se
guardan conjuntamente.

No se crea un proyecto como consecuencia del rechazo.

El motivo permanece asociado al presupuesto.

Su visualización posterior en la información general
es parte de S4-T21, pendiente de integración
mediante el PR #173 al momento de esta revisión.

### 7.3. Solicitud de modificación

Al registrar esta respuesta, el presupuesto pasa a
Solicitud de modificación del cliente.

El presupuesto vuelve a admitir edición según
los permisos correspondientes.

El PDF comercial queda desactualizado, incluso
si todavía no se guardaron modificaciones.

Para enviar nuevamente la propuesta se debe:

1. Realizar las modificaciones necesarias.
2. Confirmar nuevamente los datos económicos si
   se guardaron cambios económicos.
3. Cargar un PDF actualizado.
4. Enviar a revisión interna.
5. Registrar el nuevo envío externo.

No se exige repetir la confirmación económica
si permanece actualizada.

**Trazabilidad:** US-019, RF-35 y RF-44.

## 8. Vencimiento de presupuestos

### 8.1. Cálculo de la fecha

La fecha de vencimiento se calcula al registrar
el envío externo.

Fecha de vencimiento = Fecha de envío + Plazo de vigencia

El plazo se expresa en días corridos, incluyendo
fines de semana y feriados.

Ejemplo:

- Fecha de envío: 13/12/2026.
- Plazo de vigencia: 30 días.
- Fecha de vencimiento: 12/01/2027.

La fecha efectiva de vencimiento no existe antes
del primer envío registrado.

### 8.2. Control del vencimiento

La decisión registrada en S4-T29 establece que,
al intentar registrar una respuesta comercial,
debe comprobarse la fecha actual de Uruguay.

Si la fecha actual es igual o posterior a la
fecha de vencimiento y el presupuesto sigue
pendiente de respuesta, debe pasar a Vencido.

No se permite registrar una aprobación, rechazo
o solicitud de modificación en ese caso.

La comprobación no debe modificar otros estados
del presupuesto ni atribuir un motivo de rechazo.

La implementación de S4-T24 centraliza la regla
en CalculadorVencimientoPresupuesto y utiliza
TimeProvider y ZonaHorariaUruguay.

También comprueba el vencimiento al completar
la aprobación con creación de proyecto.

Al momento de esta revisión, S4-T24 se encuentra
implementada en el PR #174, pendiente de revisión
e integración en main.

### 8.3. Reapertura

La reapertura de presupuestos vencidos corresponde
a US-020, planificada para el Sprint 7.

También queda para dicho sprint la comprobación
general del vencimiento al listar y consultar.

No se implementa una tarea programada dedicada
al vencimiento de presupuestos.

Hasta incorporar la reapertura, no se permite
registrar directamente respuestas de presupuestos
en estado Vencido.

**Trazabilidad:** US-019, US-020, RF-35 y RF-36.

## 9. Creación de proyectos desde presupuestos

### 9.1. Datos reutilizados

Cuando se aprueba un presupuesto sin proyecto,
el sistema reutiliza:

- Nombre del proyecto.
- Cliente asociado.
- Tipo de proyecto.

El usuario debe completar:

- Responsable activo.
- Fecha de inicio.
- Fecha estimada de finalización.

No se solicita nuevamente el medio de comunicación.

Ese dato pertenece al envío comercial registrado
en el presupuesto y no constituye un campo
independiente del proyecto.

### 9.2. Validaciones

El cliente debe estar activo al completar
la creación del proyecto derivado.

Si está inactivo, debe reactivarse mediante
el procedimiento correspondiente antes de
completar la aprobación.

El sistema no realiza una reactivación automática.

El responsable debe estar activo y las fechas
deben cumplir las mismas condiciones utilizadas
en la creación manual.

El proyecto comienza en Pendiente de inicio.

El responsable se incorpora automáticamente
como participante.

### 9.3. Relación entre proyecto y presupuesto

Un presupuesto puede estar asociado como máximo
a un proyecto.

Un proyecto puede tener como máximo un presupuesto.

La relación se representa mediante ProyectoId
en la entidad Presupuesto.

La base de datos utiliza una clave foránea y
un índice único filtrado para impedir que dos
presupuestos se asocien al mismo proyecto.

### 9.4. Creación transaccional

La creación del proyecto y la aprobación del
presupuesto deben completarse conjuntamente.

El caso de uso AprobarPresupuestoCreandoProyecto
coordina la operación:

1. Bloquea el presupuesto.
2. Verifica los permisos actuales del usuario.
3. Valida el presupuesto y los datos del proyecto.
4. Crea el proyecto y su participante inicial.
5. Asocia el proyecto al presupuesto.
6. Actualiza el presupuesto a Aprobado.
7. Confirma la transacción.

Si ocurre un error durante la creación o la
asociación, se revierten los cambios parciales.

Cancelar el formulario no crea el proyecto ni
registra la aprobación.

Las operaciones concurrentes no deben generar
proyectos duplicados para un mismo presupuesto.

S4-T27 implementa esta operación transaccional
y fue integrada mediante el PR #172.

S4-T24 agrega el control de vencimiento dentro
de esta operación, antes de crear el proyecto.
Ese agregado permanece pendiente de integración.

**Trazabilidad:** US-027, RF-35, RF-48, RF-52
y RF-56.

## 10. Transiciones del flujo comercial

| Estado de origen | Acción | Estado resultante |
|---|---|---|
| Borrador | Enviar a revisión interna | Para revisión interna |
| Para revisión interna | Confirmar envío externo | Enviado / pendiente de respuesta del cliente |
| Enviado / pendiente de respuesta del cliente | Aprobar correctamente | Aprobado |
| Enviado / pendiente de respuesta del cliente | Rechazar con motivo | Rechazado |
| Enviado / pendiente de respuesta del cliente | Registrar solicitud de modificación | Solicitud de modificación del cliente |
| Solicitud de modificación del cliente | Enviar nuevamente a revisión interna | Para revisión interna |
| Enviado / pendiente de respuesta del cliente | Detectar vencimiento al intentar responder | Vencido |

La última transición corresponde a S4-T24,
pendiente de integración al momento de la revisión.

El estado Cancelado también forma parte del modelo
de presupuestos, pero su flujo de cancelación no
forma parte de esta implementación del Sprint 4.

## 11. Organización técnica

Las reglas respetan la separación de responsabilidades
establecida en AGENTS.md.

### Core

Contiene las entidades, reglas de negocio, casos de
uso e interfaces.

Clases principales:

- Presupuesto.
- Proyecto.
- PrepararProyectoNuevo.
- PrepararProyectoDerivado.
- PermisosProyecto.
- PermisosConceptosPresupuesto.
- ValidadorFechasProyecto.
- GeneradorCodigoProyecto.
- ReglasRevisionInternaPresupuesto.
- ReglasEnvioPresupuesto.
- ReglasRespuestaPresupuesto.
- CalculadorVencimientoPresupuesto.
- RegistrarEnvioPresupuesto.
- RegistrarRespuestaPresupuesto.
- AprobarPresupuestoCreandoProyecto.

### Infrastructure

Contiene la persistencia, las consultas y las
integraciones externas.

Componentes principales:

- EopDbContext.
- RepositorioPresupuestos.
- RepositorioProyectos.
- ConsultarProyectos.
- ConsultarProyectoDetalle.
- PresupuestoConfiguracion.
- ProyectoConfiguracion.
- ParticipanteProyectoConfiguracion.

SQL Server garantiza la integridad de las
relaciones y las restricciones correspondientes.

Azure Blob Storage conserva los documentos
comerciales privados.

### WebApp

Contiene los controladores, vistas y modelos de
presentación que permiten al usuario operar
las funcionalidades.

Los controladores coordinan las solicitudes
y verifican la autorización correspondiente.

Las reglas de negocio se reutilizan desde Core.

## 12. Verificación y pruebas

Las funcionalidades cuentan con pruebas unitarias,
de integración con SQL Server y recorridos de
aplicación web con autenticación simulada.

Se consideran, entre otros, los siguientes escenarios:

- Creación de proyectos con datos válidos e inválidos.
- Validación cronológica de fechas.
- Restricciones por rol y responsabilidad.
- Incorporación automática del responsable.
- Generación de códigos únicos.
- Revisión interna con PDF vigente o desactualizado.
- Registro y cancelación del envío comercial.
- Aprobación con proyecto existente.
- Rechazo con motivo obligatorio.
- Solicitud de modificación.
- Creación transaccional de proyectos.
- Reversión ante errores y operaciones concurrentes.
- Control del vencimiento en la rama S4-T24.

La ejecución local informada para S4-T24 obtuvo:

- Total: 2984 pruebas.
- Correctas: 2982.
- Fallidas: 0.
- Omitidas: 2.

Estos resultados corresponden a la rama de trabajo
de S4-T24 y no certifican por sí solos el estado
integrado de main.

La evidencia final del Sprint 4 deberá incorporar
los resultados de las tareas QA correspondientes
y de la integración continua.

Este documento no acredita una nueva verificación
manual sobre el entorno publicado en Azure.

## 13. Alcance pendiente

Al momento de esta revisión:

- S4-T21: PR #173 pendiente de integración.
- S4-T24: PR #174 pendiente de integración.
- S4-T33 y S4-T34: completar las verificaciones QA
  correspondientes.
- S4-T37: consolidar los resultados del sprint.

La reapertura de presupuestos vencidos y la
comprobación general del vencimiento al listar
y consultar se mantienen para el Sprint 7.

Las funcionalidades posteriores de gestión
de proyectos no se consideran completadas
por este documento.

## 14. Referencias

- [Instrucciones técnicas del proyecto](../../../AGENTS.md).
- [Requerimientos funcionales](../../requerimientos/requerimientos-funcionales.md).
- [Requerimientos no funcionales](../../requerimientos/requerimientos-no-funcionales.md).
- [Historias de usuario](../../historias-de-usuario/user-stories.md).
- [Alcance funcional](../../requerimientos/alcance.md).
- [Revisión del modelo de proyectos](../../arquitectura/revision-modelo-proyectos.md).
- [Revisión del flujo comercial y documental](../../arquitectura/revision-flujo-comercial-documental.md).
- [Consideraciones de documentación del Sprint 4](./consideraciones-documentacion.md).
- [Pruebas de gestión inicial de proyectos](./s4-t31-pruebas-gestion-inicial-proyectos.md).
- [Pruebas de Excel y PDF](./s4-t32-pruebas-excel-pdf.md).
- [Guía de generación de Excel](../../guias/generacion-de-excel.md).
- [Guía de almacenamiento privado](../../guias/almacenamiento-privado.md).
- [PR #164 — Registro del envío](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/164).
- [PR #168 — Acciones de respuesta](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/168).
- [PR #172 — Creación transaccional](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/172).
- [PR #173 — Registro y consulta del rechazo](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/173).
- [PR #174 — Validaciones de respuestas](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/174).

## 15. Conclusión

El Sprint 4 incorpora las funcionalidades iniciales
de gestión de proyectos y el flujo comercial de
presupuestos, desde la documentación y revisión
interna hasta el registro del envío y las
respuestas del cliente.

Las reglas documentadas buscan mantener la
consistencia de los datos, controlar las operaciones
según los permisos definidos y evitar cambios
parciales o proyectos duplicados.

La aceptación definitiva de las funcionalidades
pendientes queda sujeta a la revisión del equipo,
la integración continua y las verificaciones QA
correspondientes.