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

## 3. Cambio funcional — Confirmación económica actualizada para generar y descargar Excel

**Fecha:** 07/12/2026  
**Tarea de origen:** S4-T10 — Implementar generación del Excel (US-014).  
**Tareas relacionadas:** S4-T11 — descarga del Excel; S4-T12 — validación de consistencia; posterior acceso desde la pestaña Presupuesto del proyecto (US-032).  
**Clasificación:** modificación de requerimientos existentes y definición de la estructura visual de la planilla; no se crean nuevos RF, RNF ni US.  
**Estado al registrar el cambio:** decisión funcional acordada con el integrante del equipo durante la preparación de S4-T10. Actualización del Word informada como completada por GPT en Word y comunicada por el usuario el 07/12/2026, sin verificación independiente del texto definitivo. Copias Markdown modificadas y verificadas en la rama `docs/S4-confirmacion-excel`, pendientes de revisión e integración a main. Implementación y pruebas de Excel pendientes de verificar.

### 3.1. Comportamiento previsto originalmente

RF-37, RF-38 y US-014 definían la generación y descarga de una planilla Excel a demanda con los datos guardados del presupuesto, sin conservar el archivo ni sus versiones. US-032 y RF-57 contemplaban el acceso a la misma funcionalidad desde la pestaña Presupuesto de un proyecto asociado. No exigían expresamente que la confirmación económica estuviera actualizada en el momento de generar el archivo.

RF-31 y US-013 ya establecían que Confirmar datos y continuar permite acceder a Documentos y conserva los totales USD/UYU, la cotización aplicada, su fecha de publicación y la fecha de confirmación. Si se guardan modificaciones económicas posteriores, los valores previamente confirmados se conservan y se marca la confirmación como desactualizada hasta una nueva confirmación exitosa.

En el código y las pruebas del Sprint 3 se comprobó que, si nunca se confirmó el presupuesto, el acceso a Documentos redirige al resumen. Si ya se confirmó y después se guardan modificaciones, se permite consultar Documentos con una advertencia de confirmación desactualizada. Esto permite guardar borradores sin obligar a confirmar inmediatamente. La prueba `GuardarCambiosDespuesDeConfirmar_LaMarcaDesactualizadaHastaVolverAConfirmar`, en `tests/EOP.Gestion.Tests/Integracion/ConfirmarDatosSqlServerTests.cs`, contempla este último comportamiento. Se revisó el código de las pruebas, no se ejecutaron nuevamente para este registro.

### 3.2. Motivo del cambio

Evitar que se genere una planilla con conceptos modificados que todavía no fueron confirmados o que se mezclen esos conceptos con los totales y la cotización de una confirmación anterior. La planilla se utiliza como detalle económico interno del presupuesto y debe ser coherente con los datos revisados y confirmados.

También se busca simplificar el documento: si la generación requiere una confirmación actualizada, no es necesario mostrar un estado de confirmación o de vigencia de la confirmación en el archivo Excel.

### 3.3. Regla de negocio acordada

- Solo se permite generar y descargar el Excel cuando el presupuesto tiene datos económicos confirmados y la confirmación está actualizada.
- Si nunca se confirmó, o se guardaron modificaciones económicas después de confirmar, no se genera el archivo hasta una confirmación exitosa. Cuando el usuario pueda consultar la sección que ofrece la generación, la acción estará deshabilitada y se informará el motivo.
- Una nueva confirmación exitosa vuelve a habilitar la generación para los usuarios autorizados. Guardar sin modificaciones o recibir una nueva publicación de la cotización no invalida por sí solo una confirmación existente.
- La generación utiliza los conceptos guardados que corresponden a la confirmación actualizada, los precios y monedas históricos, los importes confirmados y la cotización conservada; no consulta una nueva cotización para sustituir la confirmada ni mezcla conceptos pendientes de confirmar con totales anteriores.
- Los controles se verifican en el servidor, incluso ante solicitudes directas, además de la interfaz. Se aplican igualmente desde Documentos del presupuesto y desde Presupuesto del proyecto asociado, respetando los permisos existentes.
- El Excel continúa siendo una operación de consulta, generada a demanda en memoria y descargada sin guardar archivos, versiones ni estados de vigencia del Excel. Puede generarse reiteradamente, con o sin cambios previos, si se cumplen las condiciones.
- Se mantiene la posibilidad de editar y guardar borradores según las reglas actuales, sin exigir confirmación para guardar. Los cambios que aún no se guardaron no forman parte de los datos económicos exportados; el tratamiento visual de cambios pendientes debe respetar el flujo existente, sin inventar restricciones adicionales.

Mensajes orientativos, no textos obligatorios e invariables:

- Sin confirmación: «Primero debés confirmar los datos económicos del presupuesto para poder generar el Excel».
- Confirmación desactualizada: «Se realizaron modificaciones en el presupuesto después de la última confirmación. Confirmá nuevamente los datos económicos para poder generar el Excel».

No cambia el funcionamiento del PDF comercial (RF-44 y US-016): se almacena, puede quedar desactualizado y debe reemplazarse cuando corresponda. Una nueva confirmación económica no restablece automáticamente la vigencia del PDF. Tampoco se hace obligatoria la generación del Excel para avanzar a revisión interna, aprobar un presupuesto o crear un proyecto.

### 3.4. Requerimientos e historias de usuario afectados

| Artefacto | Modificación |
|---|---|
| RF-037 — Generar planilla de costos y materiales del presupuesto | Exigir confirmación actualizada y utilizar conceptos guardados, valores confirmados y cotización conservada. |
| RF-038 — Generar y descargar Excel del presupuesto a demanda | Condicionar la generación y descarga, informar el motivo de bloqueo y verificar la condición en el servidor, desde ambos puntos de acceso. |
| RF-057 — Acceder a la documentación del presupuesto asociado al proyecto | Aplicar la misma condición al generar desde la pestaña Presupuesto del proyecto. |
| US-014 — Generar y descargar la planilla Excel | Ajustar descripción, reglas de negocio, referencias y criterios existentes; incorporar seis criterios de aceptación. |
| US-032 — Consultar y gestionar el presupuesto asociado al proyecto | Ajustar reglas y criterio de consulta; incorporar dos criterios de aceptación para la generación desde proyectos. |

RF-31 y US-013 se mantienen como base de la confirmación económica; no requieren un cambio funcional. Se mantienen los estados, permisos, reglas de cálculo, guardado de borradores, catálogo, gestión de cotizaciones, creación de proyectos y gestión documental. No se crean nuevas entidades ni se prevé una migración por esta condición: el modelo existente de Presupuesto dispone de `TieneDatosConfirmados` y `ConfirmacionDesactualizada`. La implementación debe verificarlo y respetar las convenciones de AGENTS.md.

### 3.5. Criterios de aceptación y pruebas a verificar

| Escenario | Resultado esperado |
|---|---|
| Presupuesto nunca confirmado | No se genera ni descarga el Excel; se informa que primero deben confirmarse los datos. |
| Confirmación actualizada | El usuario autorizado puede generar y descargar el archivo. |
| Modificaciones económicas guardadas después de confirmar | Se deshabilita la acción y se informa que debe volver a confirmar. |
| Nueva confirmación exitosa | Se restablece la posibilidad de generar y descargar. |
| Guardado sin cambios | La confirmación no queda desactualizada y la acción sigue disponible. |
| Nueva publicación de cotización | Se permite generar con los valores y la cotización conservados en la confirmación existente. |
| Solicitud directa sin confirmación actualizada | El servidor rechaza la operación sin generar el archivo ni modificar el presupuesto. |
| Proyecto con presupuesto y confirmación actualizada | Se permite generar y descargar desde la pestaña Presupuesto sin exigir un archivo almacenado. |
| Proyecto con presupuesto sin confirmación actualizada | Se deshabilita la acción y se informa el motivo. |

Conservar los criterios existentes de precios históricos, regeneración sin cambios, ausencia de almacenamiento/versionado, acceso autorizado y prevención de solicitudes repetidas durante la generación. Considerar también consistencia entre las cuatro hojas, importes USD/UYU, margen, precisión, cotización confirmada y ausencia de modificación del presupuesto. No presentar estos escenarios como pruebas aprobadas hasta contar con evidencias de ejecución.

### 3.6. Decisión de diseño de la planilla Excel

Se acordó una referencia visual de cuatro hojas para un informe económico interno. Se preparó un prototipo con datos ficticios (`EOP_Presupuesto_Ejemplo_v2.xlsx`, archivo de referencia externo al repositorio); deberá corregirse antes de la implementación para retirar los campos redundantes de confirmación. El prototipo no constituye un archivo generado por la aplicación ni una validación formal del cliente. RF-37 conserva el pendiente de validación del formato con EOP; no afirmar que se realizó esa validación.

| Hoja | Contenido acordado |
|---|---|
| Resumen | Código, proyecto, cliente, tipo, responsable, estado del presupuesto, fecha de creación, plazo de vigencia, fecha de confirmación y generación; totales USD/UYU, costo antes del margen, margen, composición por tipo de concepto y representación visual en UYU. |
| Detalle económico | N.º, tipo, concepto detectado, concepto, proveedor, cantidad, unidad, precio unitario/importe con moneda explícita, margen %, subtotal USD y subtotal UYU. Separar los importes originales de los totales expresados en ambas monedas. |
| Materiales y proveedores | Material, proveedor, cantidad, unidad, precio unitario histórico, subtotal USD y subtotal UYU; totales de materiales y agrupación por proveedor con cantidad de materiales distintos e importes por moneda. |
| Margen y cotización | Tipos incluidos o no en la base del margen, subtotales originales, equivalentes y aportes a la base en UYU, base, porcentaje, margen, fuente y cotización aplicada, fecha de publicación y confirmación, subtotales originales y totales en ambas monedas. |

Criterios visuales y numéricos acordados:

- Todas las celdas centradas horizontal y verticalmente, incluidos títulos, encabezados, textos, cantidades e importes.
- Encabezados principales azul oscuro (#173B50), encabezados de tablas verde azulado (#176B75), texto blanco sobre encabezados oscuros, fondos blancos, filas alternadas claras, bordes sutiles y totales destacados. Mantener una presentación uniforme, columnas y alturas ajustadas, filtros y encabezados congelados en tablas de detalle, cuadrícula oculta y configuración de impresión adecuada.
- Mostrar USD o UYU explícitamente en los importes mediante formatos numéricos; mantener celdas numéricas y separar físicamente los subtotales por moneda original. Dejar vacíos los campos no aplicables. Usar fechas dd/MM/yyyy y formatos compatibles con Uruguay.
- Identificar los totales USD y UYU como el mismo presupuesto expresado en dos monedas; no sumarlos. Mantener precisión en los valores intermedios y dos decimales en los totales finales conforme a RF-29. Reutilizar la lógica económica del sistema, sin fórmulas independientes de Excel que recalculen el presupuesto.
- Retirar Estado de confirmación y Estado de vigencia de la confirmación de todas las hojas donde aparezcan. Conservar fecha de confirmación, fecha de generación, estado general del presupuesto, plazo de vigencia comercial, cotización y fecha de publicación.
- No incorporar datos ficticios, identificadores técnicos innecesarios, macros ni el texto completo del relevamiento al archivo real. La estructura acordada es una referencia de diseño, no un nuevo requisito de almacenamiento o versionado.

### 3.7. Alcance técnico y documentación del sprint

- S4-T10: generación dinámica en memoria con ClosedXML, respetando AGENTS.md (implementación de la biblioteca en Infrastructure/Excel), reutilización de cálculos y datos históricos y validación de la condición económica. No adelantar descarga ni interfaz.
- S4-T11: integración de descarga, habilitación/deshabilitación de la acción, mensaje explicativo, control de permisos y validaciones del servidor, indicador de procesamiento y prevención de solicitudes repetidas.
- S4-T12: comprobar consistencia de datos y monedas con el presupuesto; conservar la trazabilidad y registrar los resultados reales de las pruebas.
- US-032/RF-57: al implementar la consulta desde proyectos, reutilizar la generación con la misma condición y los permisos de consulta existentes. El proyecto accede al presupuesto vinculado y su PDF almacenado; no se copia ni se almacena el Excel en Documentos del proyecto.

Documentar la modificación como ajuste funcional de requerimientos existentes, con su motivo, impacto, decisión y evidencias. Distinguir explícitamente la decisión del equipo, la actualización documental y la implementación efectiva. Incluir el prototipo definitivo o evidencia visual de la planilla real cuando esté disponible y aclarar si el formato aún está pendiente de validación formal por EOP.

### 3.8. Pendientes y seguimiento

- [x] Registrar la decisión funcional y la estructura visual acordadas.
- [x] Preparar instrucciones para actualizar RF-037, RF-038, RF-057, US-014 y US-032 en el Word del anteproyecto.
- [x] Aplicar y verificar cambios en las cinco secciones de las copias Markdown en la rama `docs/S4-confirmacion-excel` (commits `11d0ddd13d8db1e83cfae46e2dd054ef807d91f2` y `febc06b9d59555710e39b67ddc88f8615fbab143`).
- [x] Recibir confirmación de la actualización de RF-037, RF-038, RF-057, US-014 y US-032 en Word (informe: ocho escenarios nuevos, criterios anteriores conservados y sin contradicciones detectadas con RF-31 ni US-013).
- [ ] Comprobar el texto definitivo del Word contra las copias Markdown y ajustar diferencias si corresponde.
- [ ] Revisar e integrar los cambios documentales mediante Pull Request con la autorización correspondiente; verificar la aprobación conforme al proceso de gestión de cambios del equipo.
- [ ] Actualizar el Excel de referencia y el prompt de S4-T10 con la condición de generación y la eliminación de los campos redundantes.
- [ ] Implementar y revisar S4-T10, S4-T11 y S4-T12 en sus ramas correspondientes, sin adelantar tareas; verificar compilación, pruebas y funcionamiento real.
- [ ] Verificar la aplicación de la misma regla al acceder desde el proyecto cuando se implemente US-032.
- [ ] Incorporar el cambio, su justificación, referencias, evidencias visuales y resultados reales a la documentación final del Sprint 4. Revisar el pendiente de validación del formato por EOP.

### 3.9. Observaciones sobre la planificación

El informe de GPT en Word señaló dos descripciones de tareas del anteproyecto que convendría precisar, sin haberlas modificado: T10 (generación de Excel) debe mencionar los datos económicos confirmados y actualizados, y T19 (identificada en el informe como consulta del presupuesto asociado) debe evitar dar a entender que se conserva un archivo Excel.

Al contrastar con Trello, S4-T10 corresponde efectivamente a la generación de Excel, pero S4-T19 corresponde a US-018 — Implementar validaciones del envío. Por lo tanto, no se debe modificar S4-T19 por esta observación sin identificar primero la tarea exacta de planificación del Word y su correspondencia en Trello. US-032 mantiene la generación a demanda desde el proyecto. Pendiente revisar las descripciones de planificación correspondientes; no se modificaron tareas ni tarjetas en este registro.

## 4. Decisiones de navegación — S4-T30

**Fecha:** 09/12/2026.  
**Tarea:** S4-T30 [ANA] — Revisar diseño de navegación ([Trello](https://trello.com/c/lsYFxnkW)).  
**Estado:** A y B acordadas por el usuario; C y D identificadas como desvíos del diseño aprobado. Word actualizado según confirmación del usuario; cambios de navegación de RF-01 y US-002 contrastados con el PDF exportado, y copias Markdown sincronizadas en la rama de la tarea (PR #148). Correcciones de código pendientes de implementación y verificación. No se crean RF ni US nuevos.

### 4.1. A — Acceso al alta de presupuestos desde Inicio

La descripción de US-002 mencionaba una tarjeta Crear Presupuesto en Inicio y el botón de la sección Presupuestos. La Parte C de la guía visual aprobada y la pantalla existente establecen Inicio como panel de bienvenida sin accesos directos. Se acuerda conservar esa pantalla y eliminar de US-002 la referencia a la tarjeta. RF-001 no menciona esa tarjeta; A no exige modificarlo. El acceso futuro desde un Proyecto se mantiene conforme a RF-53 y US-032. No se modifica la pantalla de Inicio.

### 4.2. B — Destino después de crear un presupuesto

El POST de creación redirigía al formulario vacío tras guardar, obligando al usuario a localizar manualmente el nuevo presupuesto. Se acuerda que el alta exitosa iniciada desde la sección Presupuestos abra directamente la pantalla de elaboración del registro recién creado, sin pasar por el listado ni por un formulario vacío. El estado inicial Borrador, responsable, código, validaciones, permisos y mensaje de éxito no cambian. Si falla el alta, se mantiene el formulario y sus errores. No se define aquí la navegación posterior del flujo futuro desde un proyecto (RF-53).

Actualizar RF-001, la descripción y el criterio de aceptación de alta correcta de US-002, y el diseño de navegación. No se modifican los demás criterios. La implementación de B y sus pruebas se realizarán mediante una corrección autorizada, separada del análisis.

### 4.3. C y D — Desvíos respecto de la guía visual

- **C:** el formulario de alta de Presupuestos muestra Inicio como sección padre y Cancelar vuelve a Inicio. La ruta debe ser «Presupuestos > Crear presupuesto», con enlace al listado; Cancelar debe volver al listado sin registrar un presupuesto. Referencia: guía visual, sección 9, y acceso acordado en A.
- **D:** el menú lateral no reconoce las pantallas de `ConceptosPresupuestoController` como pertenecientes a Presupuestos. Debe marcar Presupuestos como sección activa durante elaboración, resumen, documentos y selección de material, manteniendo la indicación accesible de sección actual. Referencia: guía visual, sección 7.2. No se alteran roles ni autorización del servidor.

Ambos puntos son correcciones de implementación del diseño existente, no cambios funcionales que requieran nuevos RF/US. No se modificó código en S4-T30.

### 4.4. Alcance y seguimiento

El diseño de accesos y la distinción entre recorridos existentes y pendientes se encuentran en [flujo-navegacion-presupuestos-proyectos.md](../../diseno-visual/flujo-navegacion-presupuestos-proyectos.md). No adelantar vínculos, secciones de ficha, creación derivada ni gestión de participantes asignados a otras tareas.

- [x] Registrar A y B y los desvíos C y D.
- [x] Preparar la actualización de RF-001 y US-002 en las copias Markdown de trabajo, conservando la trazabilidad.
- [x] Actualizar RF-001 y US-002 en Word (confirmación del usuario) y contrastar los cambios de navegación con el PDF «20261022-AP-ATI-336757-321664 Final 2026(5).pdf»: RF-01 p. 118; US-002 descripción p. 242 y criterio de alta exitosa p. 243. Figura 8 (p. 241) revisada visualmente: muestra el formulario dentro de Presupuestos, con acceso de retorno al listado, y no contradice A ni B; no requiere modificación por estas decisiones. No se realizó una auditoría integral del anteproyecto.
- [ ] Revisar y aprobar la documentación según el proceso de gestión de cambios; integrar por PR a main.
- [ ] Implementar y verificar B, C y D en una rama de corrección autorizada; registrar PR y resultados reales de compilación, pruebas y comprobación de navegación.
- [ ] Incorporar estas decisiones, su justificación y las evidencias efectivas al documentar el Sprint 4.

## 5. Aclaración funcional — Cliente activo en la creación derivada de proyectos

**Fecha:** 09/12/2026  
**Origen:** S4-T28 — Revisar modelo de proyectos (PR #146).  
**Tareas relacionadas:** S4-T23 a S4-T27, S4-T34 y US-055.  
**Clasificación:** aclaración de requerimientos existentes, sin nuevos RF, RNF ni US.  
**Estado:** decisión aceptada por el integrante del equipo; Word actualizado según su confirmación y contrastado con el PDF exportado de 466 páginas. Validación formal con EOP pendiente de acreditar. Implementación y pruebas pendientes de las tareas correspondientes.

### 5.1. Motivo y regla acordada

La creación manual ya exige cliente activo, pero RF-52 no explicitaba qué ocurre si el cliente del presupuesto existente se inactiva antes de la creación derivada. Se exige que esté activo al confirmar la creación del proyecto. El servidor debe verificarlo nuevamente al confirmar, aunque ya lo haya comprobado al iniciar el proceso. Si está inactivo, se impide la creación y el registro definitivo de la aprobación, se informa el motivo y se exige reactivación explícita conforme a RF-87 y US-055, sin reactivación automática. Una vez reactivado, se permite un nuevo intento sujeto a las demás validaciones.

Si el presupuesto ya tiene proyecto asociado, la inactivación por sí sola no impide aprobarlo; no se crea otro proyecto ni se modifica automáticamente el estado del cliente. No se modifican las reglas de rechazo, solicitud de modificación, vencimiento, permisos ni conservación de relaciones históricas.

### 5.2. Artefactos afectados

| Artefacto | Cambio | Páginas del PDF actualizado |
|---|---|---|
| RF-035 | Aclarar aprobación con y sin proyecto asociado y requisito de reactivación cuando corresponde. | 152–155 |
| RF-052 | Exigir cliente activo y reactivación explícita antes de completar la creación derivada. | 171–173 |
| RF-087 | Aplicar la restricción a creación manual y derivada. | 207–208 |
| US-019 | Ajustar reglas y criterio existente; agregar dos escenarios. | 301–306 |
| US-027 | Ajustar reglas y criterios existentes; agregar cuatro escenarios y comprobación del servidor al confirmar. | 325–329 |
| US-055 | Ampliar regla y criterio de utilización de clientes inactivos. | 409–410 |

Se trasladan los cambios textuales de los seis apartados a las copias Markdown, conservando el formato del repositorio. La revisión del modelo (PR #146) es el antecedente histórico de esta decisión; no constituye un defecto del modelo actual.

### 5.3. Pruebas a verificar

- Cliente activo sin proyecto: creación y aprobación conjuntas si se cumplen las demás condiciones.
- Cliente inactivo sin proyecto: bloquear ambas operaciones e informar la necesidad de reactivación.
- Cliente inactivado con el formulario abierto: comprobar nuevamente en el servidor antes de completar la operación.
- Cliente reactivado: permitir un nuevo intento sujeto a las demás validaciones.
- Presupuesto con proyecto existente y cliente inactivo: permitir aprobación si corresponde, sin duplicar proyecto ni reactivar al cliente.
- Conservar restricciones de selección para nuevos presupuestos y proyectos manuales, permisos de reactivación y registros históricos.

### 5.4. Seguimiento

- [x] Identificar la ambigüedad y acordar la aclaración con el integrante del equipo.
- [x] Verificar los seis apartados del anteproyecto exportado a PDF y trasladar sus cambios a las copias Markdown en esta rama.
- [ ] Revisar e integrar la PR documental conforme a SCM.
- [ ] Registrar validación formal con EOP cuando exista evidencia.
- [ ] Implementar la regla y ejecutar pruebas en las tareas correspondientes, sin adelantar funcionalidades.
- [ ] Incorporar la aclaración y las evidencias al cierre del Sprint 4.

## 6. Decisión de diseño — Avisos como mensajes flotantes (toast)

**Fecha:** 10/12/2026.  
**Origen:** pedido del integrante del equipo.  
**Clasificación:** decisión de diseño de la interfaz; no se crean ni modifican RF, RNF ni US.  
**Estado:** acordada e implementada en la rama `feat/S4-avisos-toast`, con la guía visual actualizada; pendiente de revisión e integración a `main`.

### 6.1. Cambio acordado

Antes, los avisos de resultado (éxito, advertencia y error) aparecían dentro de la página, debajo del encabezado, y desplazaban el contenido. Pasan a mostrarse como mensajes flotantes (toast), arriba y al centro de la pantalla, sin mover el contenido ([guía de diseño visual](../../diseno-visual/diseno-visual.md), sección 16):

- Éxito: se cierra solo a los 5 segundos y también puede cerrarse a mano.
- Advertencia y error: permanecen hasta que el usuario los cierra.

No cambian los mensajes de validación debajo de cada campo, que indican qué hay que corregir, ni los avisos informativos fijos de cada pantalla.

### 6.2. Por qué no se crea un requerimiento no funcional

Los RNF no establecen dónde ni cómo se presentan estos avisos, y el cambio no altera lo que el sistema informa: se siguen cumpliendo RNF-018 (mensajes claros) y RNF-020 (retroalimentación visual). Es una decisión de presentación, que corresponde a la guía de diseño visual. No requiere modificar el anteproyecto en Word.

### 6.3. Seguimiento

- [x] Registrar la decisión.
- [x] Actualizar la sección 16 de la guía de diseño visual.
- [x] Implementar los toast y probarlos en escritorio y celular (RNF-014): `AvisosFlotantesNavegadorTests`, a 1366 y 375 px.
- [ ] Revisar e integrar mediante Pull Request.
- [ ] Incorporar la decisión y una captura al documentar el Sprint 4.
