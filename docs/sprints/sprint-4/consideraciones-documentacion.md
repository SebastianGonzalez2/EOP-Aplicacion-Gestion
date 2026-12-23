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

## 7. Decisiones de la revisión del flujo comercial y documental — S4-T29

**Fecha:** 12/12/2026.  
**Tarea:** S4-T29 [ANA] — Revisar flujo comercial y documental ([Trello](https://trello.com/c/UmI6UPAA)). Revisión completa en [revision-flujo-comercial-documental.md](../../arquitectura/revision-flujo-comercial-documental.md).  
**Tareas relacionadas:** S4-T15 (PR #158), S4-T17, S4-T18, S4-T19, S4-T22, S4-T24, S4-T33 y US-020 (Sprint 7).  
**Clasificación:** una modificación de requerimientos existentes (7.2), una precisión de requerimientos existentes (7.4), una decisión de diseño (7.1) y una decisión de planificación (7.3). No se crean nuevos RF, RNF ni US.  
**Estado:** decisiones acordadas por el integrante del equipo el 12/12/2026. Copias Markdown de RF-34, RF-35, RF-44, US-016, US-018 y US-019 actualizadas en la rama `docs/S4-T29-revision-flujo-comercial`; Word actualizado y contrastado el 12/12/2026 en dos pasadas (instrucciones en [prompt-gpt-word-s4-t29.md](./prompt-gpt-word-s4-t29.md)). Implementación y pruebas pendientes de las tareas correspondientes.

### 7.1. Fecha de carga del PDF comercial (decisión de diseño)

RF-34 y US-018 exigen que la fecha del envío externo no sea anterior a la carga del PDF final vigente. El MER del anteproyecto incluye la fecha de carga del PDF en Presupuesto, pero lo implementado hasta S4-T15 solo guarda la referencia, el nombre y la marca de desactualizado.

Se decide agregar la fecha de carga en S4-T15 (PR #158), antes de integrarla, para que todo PDF tenga su fecha desde el inicio y no haga falta una migración posterior con valores vacíos. Se guarda en UTC, se actualiza al sustituir el PDF y se compara en hora de Uruguay. No cambian el Word ni las copias Markdown: los requerimientos y el MER ya la contemplan.

### 7.2. La Solicitud de modificación deja desactualizado el PDF (modificación de requerimientos)

**Comportamiento previsto originalmente.** RF-44 y US-016 establecían que el PDF vigente queda desactualizado al guardar modificaciones técnicas o económicas, o al reconfirmar con valores económicos distintos. RF-32 pedía que un presupuesto en Solicitud de modificación del cliente dispusiera nuevamente de un PDF actualizado antes de volver a revisión interna, y RF-35 y US-019 pedían repetir el resumen, la confirmación, la carga del PDF, la revisión y el envío.

**Motivo.** Si después de la solicitud no se guardaba ningún cambio en el sistema (por ejemplo, porque el cliente pidió cambios que solo afectan la redacción de la propuesta), el PDF rechazado por el cliente seguía vigente y podía volver a revisión sin cargar uno nuevo, en contra de RF-32 y RF-35.

**Regla acordada.**

- Al registrar la Solicitud de modificación del cliente, el PDF vigente, si existe, queda desactualizado: se conserva, pero hay que cargar uno actualizado antes de volver a Para revisión interna.
- La confirmación económica se repite solo si se guardaron modificaciones económicas después de la última confirmación. Si no se guardaron, la confirmación existente sigue vigente y alcanza con cargar el PDF actualizado. El transcurso del tiempo no invalida los valores confirmados (RF-44).
- No cambian los estados, los permisos, la sustitución del PDF ni las demás causas de desactualización.

**Artefactos afectados.**

| Artefacto | Cambio |
|---|---|
| RF-035 | El PDF vigente queda desactualizado al registrar la solicitud; la confirmación se repite solo si hubo modificaciones económicas. |
| RF-044 | Nueva causa de desactualización: registrar una Solicitud de modificación del cliente. |
| US-016 | Regla y dos escenarios nuevos; RF-35 en requisitos relacionados. |
| US-019 | Reglas, escenario «modificación» y escenario «reenviar después de modificar» ajustados; un escenario nuevo; RF-44 en requisitos relacionados. |

RF-032 y US-017 no cambian: la decisión hace cumplir lo que ya establecían. La implementación corresponde a S4-T22, reutilizando `Presupuesto.MarcarPdfComercialDesactualizado` de S4-T15.

### 7.3. Vencimiento en el Sprint 4 (decisión de planificación)

S4-T18 calcula la fecha de vencimiento al registrar el envío y S4-T24 controla los presupuestos vencidos, pero la reapertura y la comprobación al listar o consultar pertenecen a US-020 (Sprint 7).

Se decide que S4-T24 compruebe el vencimiento al intentar registrar una respuesta del cliente: si la fecha actual es igual o posterior a la de vencimiento, marca el presupuesto como Vencido y no permite la respuesta (RF-35 y RF-36). Hasta el Sprint 7 un presupuesto vencido no puede reabrirse; la limitación se acepta de forma deliberada y temporal.

No cambian los RF ni las US: RF-36 ya establece la comprobación al operar. Se registra para documentar el sprint y se agrega a la descripción de S4-T24 en Trello. La regla que decide si un presupuesto está vencido debe quedar como servicio de dominio reutilizable por US-020. S4-T18 debe resolver además el tope técnico del plazo de vigencia, pendiente desde S2-T30 (DT-11, aspectos sin definir, punto 2).

### 7.4. Mensaje precargado de WhatsApp (precisión de requerimientos)

RF-34 y US-018 mencionaban un «mensaje precargado» sin definir su texto. Se acuerda como texto predeterminado:

> Hola, te enviamos la propuesta comercial del proyecto [Nombre del proyecto]. Quedamos a disposición.

[Nombre del proyecto] se reemplaza por el nombre registrado en el presupuesto. El usuario puede modificar o borrar el mensaje en WhatsApp antes de enviarlo, por lo que no requiere validación de EOP. No incluye enlaces al PDF ni a otros documentos, que se conservan privados (RNF-5). Se precisan RF-034 y US-018. La implementación corresponde a S4-T17.

### 7.5. Pruebas a verificar en las tareas correspondientes

- Cargar y sustituir el PDF registra la fecha de la última carga (S4-T15).
- Fecha de envío anterior a la carga del PDF vigente: se rechaza el registro (S4-T19).
- Registrar Solicitud de modificación con PDF vigente: el PDF queda desactualizado y no se puede volver a revisión interna hasta cargar uno nuevo (S4-T22).
- Solicitud de modificación sin modificaciones económicas: se carga el PDF actualizado sin reconfirmar y se puede volver a revisión interna (S4-T22 y S4-T16).
- Solicitud de modificación con modificaciones económicas: se exige reconfirmar y cargar un PDF actualizado (S4-T22).
- Responder un presupuesto Enviado cuya fecha de vencimiento es igual o anterior a hoy: se marca Vencido y se rechaza la respuesta (S4-T24).
- Abrir WhatsApp: el mensaje contiene el nombre del proyecto y ningún enlace (S4-T17).

### 7.6. Seguimiento

- [x] Registrar el hallazgo, las decisiones y los artefactos afectados.
- [x] Actualizar las copias Markdown de RF-034, RF-035, RF-044, US-016, US-018 y US-019 en la rama `docs/S4-T29-revision-flujo-comercial`.
- [x] Preparar las instrucciones para actualizar el Word.
- [x] Actualizar el Word, contrastarlo con las copias Markdown y ajustar diferencias (12/12/2026). Primera pasada: 13 de 16 cambios; segunda pasada: 3.a (RF-44), 4.a y 4.c (US-016) y un punto de más en US-019. Contenido equivalente al de GitHub (PDF del 12/12/2026: RF-34 p. 151, RF-35 p. 152, RF-44 p. 162, US-016 p. 296, US-018 p. 302, US-019 p. 305). Revisiones aceptadas e índice actualizado en el Word.
- [x] Revisar e integrar la PR documental conforme al proceso de gestión de cambios (PR #161, integrada el 12/12/2026; el registro del Word va en una PR complementaria).
- [x] Agregar la fecha de carga del PDF en la rama de S4-T15 (PR #158, commit 4a83581) y llevarla a la rama de S4-T16 (PR #159, commit 854cb9e).
- [x] Actualizar en Trello las descripciones de S4-T15, S4-T22 y S4-T24 (12/12/2026).
- [ ] Implementar y probar las decisiones en sus tareas, sin adelantar funcionalidades.
- [ ] Incorporar las decisiones y sus evidencias al documentar el Sprint 4.

## 8. Observación de planificación — S4-T22 resuelta dentro de S4-T20

**Fecha:** 15/12/2026.  
**Tareas relacionadas:** S4-T20 (PR #168), S4-T22 (PR #170).  
**Clasificación:** observación sobre la planificación y las horas reales; no cambia requerimientos, historias de usuario ni código.

### 8.1. Qué ocurrió

S4-T20 implementó las tres respuestas del cliente (Aprobar, Rechazar y Solicitud de modificación) en una única operación. Con eso, el trabajo de S4-T22 quedó hecho prácticamente en su totalidad dentro de S4-T20: el cambio de estado a Solicitud de modificación del cliente, la habilitación de la edición, la confirmación previa, los permisos verificados en el servidor y el PDF comercial vigente marcado como desactualizado con `Presupuesto.MarcarPdfComercialDesactualizado`, en la misma transacción que el cambio de estado (sección 7.2).

### 8.2. Horas reales

Por ese motivo, las horas reales de S4-T22 se registran en **0 horas** en Trello. En S4-T22 solo se agregaron las pruebas del recorrido posterior a la solicitud que la sección 7.5 le asignaba (PR #170): PDF nuevo obligatorio antes de volver a revisión interna, reconfirmación económica solo cuando se guardaron modificaciones económicas y permisos por rol. No se modificó código de producción.

### 8.3. Seguimiento

- [x] Registrar las horas reales de S4-T22 en Trello (0 horas).
- [x] Registrar el motivo en este documento.
- [ ] Incorporar la observación al documentar el Sprint 4.

## 9. Observación de planificación — S4-T23 resuelta dentro de S4-T20

**Fecha:** 15/12/2026.  
**Tareas relacionadas:** S4-T20 (PR #168), S4-T23 (PR #171).  
**Clasificación:** observación sobre la planificación y las horas reales; no cambia requerimientos, historias de usuario ni código.

### 9.1. Qué ocurrió

S4-T20 implementó las tres respuestas del cliente (Aprobar, Rechazar y Solicitud de modificación) en una única operación. Con eso, el desarrollo de S4-T23 quedó completado en su totalidad, prácticamente, dentro de S4-T20: la acción Aprobar disponible solo para Supervisor y Administrador desde Enviado / pendiente de respuesta del cliente, la confirmación explícita previa, la aprobación directa de un presupuesto que ya tiene proyecto asociado (sin crear otro y sin que un cliente inactivo lo impida ni se reactive solo), el envío al formulario de creación derivada de S4-T25 cuando no tiene proyecto y el cliente está activo, el bloqueo con aviso de reactivación cuando el cliente está inactivo, y la conservación del estado anterior mientras la creación del proyecto no se complete. Los permisos y las validaciones se comprueban en el servidor.

### 9.2. Horas reales

Por ese motivo, las horas reales de S4-T23 se registran en **0 horas** en Trello. En S4-T23 solo se verificó la implementación existente contra US-019, US-027 y RF-35 y se agregaron las pruebas que faltaban (PR #171): aprobación con proyecto asociado y cliente activo o inactivo, cliente inactivo sin proyecto y nuevo intento tras reactivarlo, cancelación en el formulario de creación, aprobación sin confirmación y presupuesto que dejó de estar pendiente. No se modificó código de producción.

La creación del proyecto y la aprobación en una sola transacción siguen pendientes y corresponden a S4-T27; el control del vencimiento al responder, a S4-T24.

### 9.3. Seguimiento

- [ ] Registrar las horas reales de S4-T23 en Trello (0 horas).
- [x] Registrar el motivo en este documento.
- [ ] Incorporar la observación al documentar el Sprint 4.

## 10. Observación de planificación — S4-T18 cerrada en Trello después de su fecha real

**Fecha:** 17/12/2026.  
**Tareas relacionadas:** S4-T18 (PR #164), S4-T19 (PR #167).  
**Clasificación:** observación sobre la planificación, las horas reales y las fechas de cierre; no cambia requerimientos, historias de usuario ni código.

### 10.1. Qué ocurrió

S4-T18 (registro del envío comercial) se implementó y se integró el **14/12/2026**: commit `b27a3f4` a las 03:35 y PR #164 aprobada e integrada ese mismo día a las 14:03 (hora de Uruguay). Sin embargo, su tarjeta de Trello no se pasó a Done. Quien la implementó la devolvió a Sprint Backlog el 15/12/2026 a las 00:26, sin cargar las horas reales, y quedó así hasta que se detectó el 17/12/2026.

### 10.2. Fecha real de la tarea

Trello toma como fecha de cierre el momento en que la tarjeta pasa a Done, que en este caso será el **17/12/2026**. Esa fecha **no es la fecha en que se hizo la tarea**. Al reconstruir gráficos o cualquier análisis de avance a partir de Trello (por ejemplo, un burndown), S4-T18 debe contarse con fecha **14/12/2026**, no con la del movimiento de la tarjeta.

### 10.3. Horas reales

Quien implementó la tarea no recuerda cuántas horas le llevó, y git y Trello solo permiten reconstruir fechas, no esfuerzo. Se registran **2 h 40 min (2,67 h)** como estimación del equipo, contra 3 h estimadas. No es una medición.

Las validaciones del envío (permiso, estado, PDF vigente, fecha futura y fecha anterior a la carga del PDF) ya estaban implementadas dentro de S4-T18 (`Presupuesto.RegistrarEnvio` y `RegistrarEnvioPresupuesto`). S4-T19 solo agregó pruebas de integración (`RegistroEnvioComercialSqlServerTests`, commit `648eb25`, 14/12/2026 a las 22:44). Es la misma situación que se registra en las secciones 8 y 9.

### 10.4. Seguimiento

- [ ] Pasar la tarjeta de S4-T18 a Done y registrar 2 h 40 min como horas reales en Trello.
- [x] Registrar en este documento que la fecha real de S4-T18 es el 14/12/2026 y no la de su cierre en Trello.
- [ ] Tener en cuenta esta fecha al reconstruir los gráficos del Sprint 4.
- [ ] Incorporar la observación al documentar el Sprint 4.

## 11. Observación de planificación — S4-T38 (planificar el sprint) con 0 horas reales

**Fecha:** 17/12/2026.  
**Tarea relacionada:** S4-T38 [GES] — Planificar el sprint.  
**Clasificación:** observación sobre la planificación y las horas reales; no cambia requerimientos, historias de usuario ni código.

### 11.1. Qué ocurrió

Planificar el sprint no fue algo que hicimos en un día puntual. Fuimos armando y ajustando el sprint a lo largo de todo el Sprint 4: repartir tareas, acomodar Trello, mover cosas cuando aparecían cambios. No hubo una "reunión de planificación" con un horario concreto que se pueda medir aparte.

### 11.2. Horas reales

Por eso las horas reales de S4-T38 se registran en **0 horas** en Trello. No es que no se haya trabajado: el tiempo que llevó planificar ya está metido adentro de las horas que anotamos día a día en las demás tareas del sprint. Si además lo cargáramos acá, estaríamos contando dos veces el mismo tiempo.

### 11.3. Seguimiento

- [x] Registrar las horas reales de S4-T38 en Trello (0 horas) y pasar la tarjeta a Done.
- [x] Registrar el motivo en la tarjeta de Trello.
- [x] Registrar el motivo en este documento.
- [ ] Incorporar la observación al documentar el Sprint 4.

## 12. Observación de planificación — S4-T39 (seguimiento interno) con 0 horas reales

**Fecha:** 17/12/2026.  
**Tarea relacionada:** S4-T39 [GES] — Realizar seguimiento interno.  
**Clasificación:** observación sobre la planificación y las horas reales; no cambia requerimientos, historias de usuario ni código.

### 12.1. Qué ocurrió

Igual que pasó con la planificación (sección 11), el seguimiento interno no fue algo que hicimos en un día puntual. Lo fuimos haciendo a lo largo de todo el Sprint 4: ver cómo venía cada tarea, qué se estaba trabando y qué dependía de qué. No hubo una instancia de seguimiento con un horario concreto que se pueda medir aparte.

### 12.2. Horas reales

Por eso las horas reales de S4-T39 se registran en **0 horas** en Trello. No es que no se haya hecho: el tiempo que llevó ya está metido adentro de las horas que anotamos día a día en las demás tareas del sprint. Si además lo cargáramos acá, estaríamos contando dos veces el mismo tiempo.

### 12.3. Seguimiento

- [x] Registrar las horas reales de S4-T39 en Trello (0 horas) y pasar la tarjeta a Done.
- [x] Registrar el motivo en la tarjeta de Trello.
- [x] Registrar el motivo en este documento.
- [ ] Incorporar la observación al documentar el Sprint 4.
