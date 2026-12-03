# Consideraciones para la documentación del Sprint 3

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 3 — Elaboración económica de presupuestos  
**Fecha de apertura del registro:** 25/11/2026

## 1. Propósito del registro

Conservar las decisiones, modificaciones de requerimientos y observaciones surgidas durante el desarrollo del sprint para incorporarlas posteriormente a los apartados correspondientes de la documentación del Sprint 3: modificaciones de requerimientos, seguimiento del cronograma y del trabajo, pruebas, revisión y retrospectiva, según corresponda.

Este archivo es un registro de trabajo acumulativo. No sustituye el anteproyecto en Word ni modifica por sí mismo los requerimientos aprobados. Para cada cambio se deberá verificar su aprobación por el procedimiento de gestión de cambios del proyecto, su implementación real y sus evidencias antes de presentar la documentación final. Se podrán incorporar nuevas entradas conforme avance el sprint.

## 2. Cambio funcional — Navegación libre durante la elaboración de presupuestos

**Fecha:** 25/11/2026  
**Tareas:** S3-T14 (guardado de borradores, antecedente), S3-T15 (gestión de cambios sin guardar), S3-T16 (restricciones de edición, antecedente).  
**Estado:** cambio aprobado (ver 2.8); copias Markdown de RF-005, RF-069, US-003, US-042 y del flujo de pantallas actualizadas en la rama `feat/S3-T15-gestion-cambios-pendientes`; anteproyecto en Word pendiente de actualizar; implementación y pruebas de S3-T15 en curso.

### 2.1. Comportamiento previsto originalmente

RF-005 establecía que, al intentar cerrar la aplicación o acceder a otra sección con cambios sin guardar, se debía mostrar una advertencia con tres opciones: Guardar, Descartar cambios y Continuar editando.

US-003 reflejaba esa regla en su descripción, reglas de negocio y criterios de aceptación. El guardado definitivo se realizaba mediante la acción explícita Guardar borrador.

### 2.2. Motivo del cambio

Durante el desarrollo de S3-T14 y el análisis de S3-T15 se observó que el flujo original obligaría a interrumpir la elaboración del presupuesto cada vez que el usuario necesitara consultar o registrar información en otro módulo (por ejemplo, un material o un proveedor).

La S3-T14 ya utiliza almacenamiento temporal en sesión, separado de la persistencia definitiva en SQL Server. Aprovechar este mecanismo permite reducir las interrupciones y evitar guardados innecesarios, sin convertir el avance temporal en información definitivamente guardada.

### 2.3. Nuevo comportamiento acordado en la conversación

- Permitir la navegación libre entre módulos de EOP sin obligar a guardar o descartar los cambios pendientes del presupuesto.
- Al regresar al mismo presupuesto, recuperar el avance temporal si la sesión y el almacenamiento siguen disponibles y el usuario mantiene autorización para editarlo.
- Conservar los borradores de distintos presupuestos de forma independiente y aislada por usuario.
- Mantener el guardado definitivo exclusivamente mediante una acción explícita de guardado. No introducir guardado automático ni modificar el estado del presupuesto por guardar el borrador.
- Mantener un indicador visible mientras existan cambios pendientes. Texto propuesto: «Tenés cambios sin guardar. Tus cambios se conservan temporalmente. Guardá el borrador para conservarlos definitivamente».
- Permitir el descarte voluntario con confirmación explícita, sin modificar los datos previamente persistidos ni afectar a otros usuarios o presupuestos.
- Al intentar cerrar sesión desde EOP con cambios pendientes, advertir al usuario y ofrecer Guardar, Descartar cambios y Continuar editando. Si el guardado falla, no cerrar sesión y conservar los cambios que continúen disponibles. La advertencia deberá contemplar también el cierre de sesión desde otros módulos.
- Ante el cierre de pestaña o navegador, recarga o salida externa, evaluar la advertencia nativa del navegador mediante beforeunload, sin interrumpir la navegación interna permitida. No se puede garantizar su aparición ni personalizar sus botones. No guardar ni descartar automáticamente al cerrar el navegador.

### 2.4. Decisión técnica sobre la sesión

Se mantiene la configuración existente de ocho horas de inactividad (IdleTimeout de ASP.NET Core Session). Se consideró ampliarla a 24 horas, pero se descartó por ahora. No se incorpora Redis ni otra infraestructura de persistencia temporal.

Actualmente la aplicación utiliza AddDistributedMemoryCache: el almacenamiento reside en memoria del proceso, no constituye un respaldo durable y puede perderse al expirar la sesión, reiniciarse el proceso o desplegarse una nueva versión. Ocho horas de inactividad no equivalen a una garantía de conservación durante ocho horas. Se mantienen los mecanismos de identificación, versionado, sincronización y control de conflictos de S3-T14.

### 2.5. Impacto en requerimientos e historias de usuario

| Artefacto | Acción a incorporar en la documentación |
|---|---|
| RF-005 — Continuar la elaboración o modificación de un presupuesto editable | Modificar la regla de advertencia obligatoria al navegar hacia otra sección. Diferenciar conservación temporal de guardado definitivo, incorporar recuperación condicionada del avance, indicador y descarte voluntario, y precisar el comportamiento de cierre de sesión y salida del navegador. Mantener estados editables, permisos y conservación histórica. |
| US-003 — Guardar avances del presupuesto | Actualizar descripción, reglas de negocio y criterios de aceptación. Sustituir la advertencia obligatoria al abandonar la pantalla por navegación libre; incluir recuperación temporal, indicador, descarte voluntario, aislamiento y advertencia de cierre de sesión. Mantener guardado explícito, estado y referencias históricas. |
| RF-069 — Iniciar sesión en el sistema | Complementar la regla de cierre de sesión con una referencia a RF-005 cuando existan cambios pendientes. No cambiar autenticación ni vinculación de identidad. |
| US-042 — Iniciar y cerrar sesión | Actualizar el escenario de cierre de sesión: distinguir el cierre normal del cierre con cambios pendientes; contemplar cancelación, guardado y descarte. |
| S3-T15 (Trello) | Ajustar la descripción y los criterios de la tarea una vez formalizado el cambio. |
| RNF | No se propone modificar su redacción ni agregar nuevos RNF. Verificar el cumplimiento de RNF-001, RNF-004, RNF-010, RNF-014, RNF-019 y RNF-020; revisar la conveniencia de agregar una referencia a RF-005 en RNF-001 por trazabilidad. RNF-019 corresponde al indicador de etapas, que debe mantenerse independiente. |
| Diseño y pruebas | Actualizar los mockups, flujo de navegación, casos de prueba y evidencias que resulten afectados; registrar la decisión en el diseño final y mantener la trazabilidad. |

No se propone incorporar un nuevo RF numerado: se trata de una modificación del comportamiento de requerimientos existentes, con impacto en usabilidad y cierre de sesión. No cambia el objetivo del producto, la arquitectura general, los roles, los estados editables ni la política de guardado definitivo.

### 2.6. Criterios de aceptación a revisar o incorporar

- Navegar a otro módulo y volver conserva los avances temporales disponibles sin escribirlos en SQL Server.
- Abrir otro presupuesto no elimina ni mezcla el avance del anterior; los usuarios no acceden a borradores ajenos.
- El indicador representa el estado real y desaparece tras un guardado exitoso o descarte confirmado.
- Guardar conserva los datos, los precios históricos y el estado conforme a las reglas vigentes. Si falla, informar sin provocar pérdida silenciosa ni cerrar sesión.
- Descartar voluntariamente elimina solo cambios pendientes del presupuesto correspondiente; cancelar conserva el avance.
- Cerrar sesión sin cambios sigue el flujo normal; con cambios pendientes se ofrece la decisión indicada y se respetan las autorizaciones.
- Verificar recarga, expiración o pérdida de sesión, conflictos entre pestañas, navegaciones internas permitidas y limitaciones de la advertencia nativa.
- Revisar valores de formularios que aún no fueron enviados al servidor: no confundirlos con los cambios que ya se incorporaron al borrador en sesión ni asumir que están conservados.

Estos son escenarios a especificar y verificar; no constituyen resultados de pruebas ejecutadas.

### 2.7. Decisiones pendientes antes de cerrar la documentación

- ~~Formalizar el cambio conforme al proceso de gestión de cambios y registrar la validación correspondiente.~~ Resuelto el 25/11/2026 (ver 2.8).
- ~~Definir y aprobar el comportamiento al cerrar sesión con varios presupuestos pendientes.~~ Resuelto el 25/11/2026 (ver 2.8).
- ~~Definir el tratamiento de datos de formularios aún no enviados.~~ Resuelto el 25/11/2026 (ver 2.8). La advertencia ante la pérdida del almacenamiento temporal se conserva tal como la implementó S3-T14. **Actualización del 30/11/2026 (S3-T27):** las pruebas mostraron que no aparecía al volver desde el listado ni al recargar, como pide US-003. Se corrigió con una marca de cambios pendientes fuera de la sesión, sin cambiar el criterio ni la configuración de sesión ([DT-13](../../arquitectura/decisiones-tecnicas.md)). El informe del resultado de cada presupuesto al «Guardar todo y cerrar sesión» ante un error inesperado (2.8, decisión 1) se corrigió en la misma tarea ([DT-14](../../arquitectura/decisiones-tecnicas.md)).
- Verificar el comportamiento real de S3-T15 y sus pruebas, incluyendo regresiones de S3-T14 y S3-T16; incorporar enlaces a los PR y evidencias cuando estén disponibles.
- Actualizar el anteproyecto original en Word y sincronizar las copias Markdown afectadas. No declarar actualizado el original si solo se modificaron las copias.

### 2.8. Aprobación y decisiones aprobadas (25/11/2026)

**Aprobación del cambio.** El 25/11/2026 Sebastián confirmó que el cambio de navegación libre quedó aprobado por el equipo y autorizó actualizar la documentación e implementar S3-T15. La aprobación del cliente, si corresponde, no consta en este registro y deberá agregarse cuando exista.

**Decisiones de diseño aprobadas junto con el cambio:**

1. **Cierre de sesión con varios presupuestos pendientes.** La advertencia lista cada presupuesto con cambios sin guardar (código y nombre), con enlace para abrirlo, y ofrece:
   - *Guardar todo y cerrar sesión:* guarda los presupuestos uno por uno con el mismo caso de uso de «Guardar borrador». Cada guardado es una transacción independiente (no es todo o nada). Si alguno falla, la sesión no se cierra y se informa el resultado de cada presupuesto: los guardados quedan guardados y los que fallaron conservan sus cambios temporales.
   - *Descartar todo y cerrar sesión:* exige una segunda confirmación que nombra los presupuestos afectados.
   - *Continuar editando:* cierra la advertencia sin cambiar nada.
   - Para evitar conflictos entre pestañas, la advertencia envía la versión y el identificador de cada borrador que mostró. Si alguno ya no coincide, no se guarda, no se descarta y no se cierra la sesión.
   - El servidor controla los pendientes al cerrar sesión: un pedido sin decisión explícita, por ejemplo sin JavaScript, se redirige a una pantalla de confirmación equivalente.
2. **Limpieza de la sesión al cerrar sesión.** Después de un cierre de sesión correcto se vacía la sesión temporal (`Session.Clear()`), para que ningún cambio temporal quede almacenado para otra identidad en el mismo navegador.
3. **Datos de formularios escritos y no enviados.** No forman parte del borrador ni se conservan. En la pantalla de elaboración, si hay datos escritos y no enviados y el usuario navega dentro de EOP, se muestra un modal de Bootstrap («Tenés datos escritos que todavía no agregaste») con *Volver al formulario* y *Seguir sin agregarlos*. No se usa `sessionStorage` ni otro almacenamiento temporal nuevo.
4. **Advertencia nativa (`beforeunload`).** Se activa desde la plantilla general solo si el usuario tiene borradores pendientes, porque cerrar el navegador elimina la cookie de sesión y con ella los cambios temporales. No se activa en los enlaces ni formularios internos de EOP. Su texto, botones y aparición dependen del navegador.

### 2.9. Referencias

- [RF-005 y RF-069](../../requerimientos/requerimientos-funcionales.md)
- [US-003 y US-042](../../historias-de-usuario/user-stories.md)
- [Requerimientos no funcionales](../../requerimientos/requerimientos-no-funcionales.md)
- [Decisiones técnicas](../../arquitectura/decisiones-tecnicas.md)
- [Decisiones y dependencias del Sprint 3](decisiones-tecnicas-y-dependencias.md)
- [Configuración de sesión en Program.cs](../../../src/EOP.Gestion.WebApp/Program.cs)
- [PR #99 — S3-T14](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/99)
- [Tarjeta S3-T15](https://trello.com/c/n159gvnC)

## 3. Incidencia de dedicación — viernes 27/11/2026

**Integrante:** Sebastián Gonzalez  
**Fecha:** viernes 27/11/2026  
**Dedicación prevista para la jornada:** 5 horas  
**Dedicación real:** 1 hora y 30 minutos  
**Desvío:** 3 horas y 30 minutos menos de dedicación.

Por motivos de salud, Sebastián se encontraba enfermo y no pudo cumplir con la dedicación prevista para esa jornada. Únicamente pudo completar el trabajo correspondiente a S3-T28 [QA] — Probar materiales y precios, entregado mediante el [PR #112](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/112).

Al documentar el Sprint 3, registrar esta incidencia en el seguimiento del esfuerzo real y explicar su impacto en el avance de la jornada. La finalización del trabajo y la integración del PR deben registrarse por separado.

## 4. Incidencia de dedicación — sábado 28/11/2026

**Integrante:** Sebastián Gonzalez  
**Fecha:** sábado 28/11/2026  
**Dedicación real:** 0 horas  
**Dedicación prevista y desvío:** pendientes de confirmar.

Por motivos de salud, Sebastián continuó enfermo y no pudo dedicar tiempo al proyecto durante esa jornada. No realizó tareas del Sprint 3 ese día.

Al documentar el Sprint 3, registrar esta incidencia junto con la del viernes 27/11/2026 en el seguimiento del esfuerzo real. No imputar un desvío horario hasta confirmar la dedicación prevista para el sábado.

## 5. Control para la documentación de cierre del Sprint 3

- [ ] Revisar todas las entradas de este registro y confirmar su estado.
- [ ] Incorporar los cambios aprobados en el apartado de modificaciones de requerimientos funcionales del Sprint 3.
- [ ] Justificar cada cambio mediante el problema detectado, decisión tomada y efecto en el sistema.
- [ ] Actualizar los artefactos afectados y comprobar su consistencia con la versión efectivamente implementada.
- [ ] Incorporar evidencia verificable y dejar expresamente identificados los puntos pendientes o no aprobados.

## 6. Precisiones funcionales — Confirmación de datos económicos

**Fecha:** 01/12/2026  
**Tarea:** S3-T23 (US-013, RF-029 y RF-031).  
**Estado:** decisiones tomadas por Sebastián al comenzar la tarea e implementadas en la rama `feat/S3-T23-confirmacion-datos`; pendientes de la revisión técnica del otro integrante. La aprobación del cliente, si corresponde, no consta en este registro. No se modificaron las copias Markdown de los requerimientos ni el anteproyecto en Word.

### 6.1. Qué presupuestos se pueden confirmar

US-013 pide rechazar la confirmación de un presupuesto «con errores que impiden la confirmación», sin enumerarlos. Se acordó impedirla cuando:

- el presupuesto no tiene conceptos;
- algún concepto no suma en los totales porque le falta el importe, la cantidad, el precio o la moneda;
- hay datos inválidos según las reglas que ya aplica el borrador (incluido el margen);
- no hay una cotización válida (ya previsto en RF-031).

Guardar el borrador sigue permitido en todos esos casos, según sus propias reglas.

### 6.2. Cambios guardados después de confirmar

RF-031 dice que los valores confirmados se conservan hasta una nueva confirmación, pero no indica qué pasa si se guardan cambios en los conceptos sin volver a confirmar. Se acordó **conservar los valores confirmados, marcar la confirmación como desactualizada y pedir que se confirme de nuevo**. La marca se muestra en el resumen y en Documentos. Guardar sin cambios no la activa.

### 6.3. Comportamientos de implementación a reflejar en la documentación

- Si la cotización cambia entre la consulta del resumen y la confirmación, no se confirma: se muestran los totales actualizados para revisarlos.
- La sección Documentos muestra por ahora solo los valores confirmados. La planilla Excel (US-014) y la carga del PDF comercial (US-016) quedan para sus tareas.
- Confirmar no cambia el estado del presupuesto ni escribe en el catálogo.

### 6.4. Puntos identificados durante S3-T23

- **Vigencia del PDF comercial (RF-044).** Todavía no existe el PDF en el sistema. Quedan guardadas la fecha de confirmación y la marca de confirmación desactualizada. US-016 deberá definir cómo determina la vigencia, teniendo en cuenta que volver a confirmar actualiza esa fecha y borra la marca. RF-044 habla de datos «modificados» y RF-031 de datos «modificados y confirmados»: conviene precisar cuál de los dos criterios deja desactualizado el PDF. El escenario «PDF comercial desactualizado» de US-013 no se puede probar de punta a punta hasta entonces.
- US-013 y US-016 se declaran dependencia una de la otra.
- Se mantiene pendiente la diferencia entre RF-029 y `AGENTS.md` sobre guardar sin cotización ([decisiones del Sprint 3](decisiones-tecnicas-y-dependencias.md), 4.4). S3-T23 siguió RF-029: permite guardar el borrador e impide confirmar.

**Actualización documental del 03/12/2026:** ver sección 10 para la resolución de estas diferencias. La verificación integrada de vigencia del PDF continúa pendiente de US-016 en el Sprint 4.

## 7. Corrección visual — Columna de acciones en Elaboración

**Fecha:** 02/12/2026  
**Origen:** observación de las pruebas manuales de [S3-T30](s3-t30-qa-resumen-confirmacion.md).  
**Estado:** corregida en dos pasos: por debajo de 992 px en el [PR #122](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/122), ya integrado, y en todas las resoluciones en S3-T37 (ver 7.4), verificada en la segunda auditoría.

### 7.1. Problema

En la etapa 1, Elaboración del presupuesto, la última columna de la tabla de conceptos (acciones, con el botón «Cambiar material») queda fija a la derecha. En celulares y tablets, al desplazar la tabla, ocupa una parte excesiva del espacio disponible.

### 7.2. Comportamiento deseado

- En celulares y tablets, la columna de acciones se desplaza junto con las demás.
- En computadora se conserva el comportamiento actual.
- Todas las acciones siguen disponibles.
- Se respetan la guía de diseño visual y los breakpoints existentes.
- No se modifican la lógica de negocio ni las reglas del presupuesto.

### 7.3. A tener en cuenta al corregir

- **La guía de diseño dice otra cosa.** La [sección 13.2](../../diseno-visual/diseno-visual.md) define `.col-acciones` como fija a la derecha e indica que en pantallas más chicas sigue a la vista. La corrección tiene que registrar en la guía la excepción acordada.
- **La clase es compartida.** `.col-acciones` (`wwwroot/css/site.css`) también se usa en el listado de usuarios y en el selector de materiales. La observación se refiere solo a la tabla de conceptos de Elaboración (`Views/ConceptosPresupuesto/Index.cshtml`).
- **Corte entre tablet y computadora.** El corte existente que cambia la distribución general es 992 px. Con ese valor, una tablet apaisada de 992 px o más se comporta como computadora; hay que confirmarlo al probar.

### 7.4. Ampliación a todas las resoluciones (S3-T37, 02/12/2026)

La auditoría de S3-T37 comprobó que desde 992 px la columna fija también tapaba parte de los importes. Se decidió que **no quede fija en ninguna resolución**, solo en la tabla de conceptos de Elaboración. Esto reemplaza el punto «En computadora se conserva el comportamiento actual» de 7.2. El listado de usuarios y el selector de materiales no cambian. La excepción quedó en la sección 13.2 de la guía de diseño.

## 8. Incorporación de una tarea adicional — Edición de conceptos del presupuesto

**Fecha:** 02/12/2026  
**Tarea:** [S3-T37 — Completar edición y eliminación de conceptos del presupuesto](https://trello.com/c/lMvzVpnQ).  
**Estado:** incorporación autorizada por Sebastián; implementación, pruebas y correcciones de la primera, segunda y tercera auditorías realizadas en la rama `feat/S3-T37-edicion-conceptos-presupuesto`; copias Markdown de los artefactos afectados (incluido RF-029) actualizadas, pendientes de traslado al anteproyecto en Word. El 03/12/2026 se decidió finalizar S3-T37 tras las últimas correcciones y sus pruebas automatizadas, sin una cuarta auditoría ni aprobación final de Codex. Pendiente de revisión e integración del PR #125.

Al documentar las pruebas del Sprint 3 (S3-T33), nos dimos cuenta de que podíamos agregar conceptos al presupuesto, pero no editar o eliminar las filas ya cargadas ni cambiar el porcentaje o la base de un margen existente (CP-S3-131 y CP-S3-132). Esto dificultaba corregir un presupuesto y comprobar el recálculo automático previsto en RF-030 y US-012.

Por eso decidimos agregar la tarea S3-T37 para completar la edición de conceptos y márgenes, permitir eliminar filas y actualizar automáticamente los importes. Aunque la edición y eliminación de filas también aparece en el Sprint 6 dentro del flujo de IA, acordamos completar estas operaciones ahora para que la elaboración manual del presupuesto quede funcional. El análisis mediante IA sigue previsto para el Sprint 6.

Al documentar el cierre del sprint, registrar la incorporación de esta tarea al cronograma y sus resultados una vez que se hayan verificado la implementación y las pruebas. No darla por terminada antes de esa verificación.

### 8.1. Decisiones funcionales (02/12/2026)

Tomadas por Sebastián durante la tarea. La aprobación del cliente, si corresponde, no consta en este registro.

1. **Confirmación al eliminar.** RNF-001, RF-018, US-006 y la guía de diseño (18.1) decían que quitar una fila durante la elaboración no pide confirmación. Se acordó que eliminar un concepto manual, incluido el margen, **sí la pide**, también en el servidor. La excepción queda solo para las filas propuestas por la IA.
2. **Último concepto de un tipo usado como base del margen.** RF-027 no definía qué pasa al eliminarlo. Se acordó **impedirlo y explicar el motivo**: primero hay que sacar ese tipo de la base o eliminar el margen. La base no cambia sola.

### 8.2. Comportamientos de implementación

- De un Material se edita solo la cantidad. De los conceptos con importe manual, la descripción, el importe y la moneda. Del margen, el porcentaje y los tipos base. El tipo de una fila no cambia.
- Los cambios quedan pendientes hasta «Guardar borrador» o «Confirmar datos y continuar». Cualquiera de los dos los guarda en la base y recién ahí se borran las filas eliminadas. Hasta entonces, «Descartar cambios» las recupera.
- **Guardar borrador** acepta un presupuesto a medio completar y no necesita cotización. **Confirmar datos y continuar** guarda los cambios pendientes junto con la confirmación, en una sola operación, y solo si se cumplen las condiciones de 6.1 y 8.3. Si no, no guarda nada y los cambios siguen pendientes.
- Guardar una edición o eliminación después de confirmar marca la confirmación como desactualizada, según 6.2.

### 8.3. Auditorías independientes y restricciones numéricas

**Restricciones numéricas efectivas.** Son límites técnicos, no comerciales.

| Dato | Límite | Si no se cumple |
|---|---|---|
| Cantidad, precio e importe | 18 cifras enteras y 10 decimales (`decimal(28,10)`) | No se acepta el cambio |
| Porcentaje de margen | De 0 a 99999,9999, con 4 decimales (`decimal(9,4)`) | No se acepta el cambio |
| Subtotal de una fila, suma de un tipo, margen y totales | Unos 7,9 × 10²⁸ (el mayor `decimal` de C#) | No se acepta el cambio |
| Total en UYU y total en USD, para confirmar | 792.281.625.142.643.375.935.439.503,35, positivo o negativo | Se puede guardar el borrador, pero no confirmar |
| Cotización, para confirmar | Representable con exactitud al leerse y hasta 18 cifras enteras y 10 decimales (`decimal(28,10)`) | Se puede guardar el borrador, pero no confirmar |

La columna de los totales es `decimal(38,2)` y admite más, pero SqlClient los envía como un `decimal` de C# con dos decimales. Por eso el máximo real es `decimal.MaxValue / 100`. Cuando existe cualquier impedimento económico para confirmar (faltan conceptos o datos, falta cotización válida, la cotización no es representable o guardable con exactitud, los totales no se pueden calcular o superan el límite de guardado), el resumen informa el motivo y mantiene deshabilitado el botón de confirmación; el servidor también rechaza la operación.

Las cuentas se hacen con fracciones exactas (`ImporteExacto`) y se redondea una sola vez, al final, como pide RF-029. Para mostrar importes en pantalla se formatea directamente desde `ImporteExacto` con aritmética exacta, evitando cualquier pérdida silenciosa de precisión cuando un valor supera lo que `decimal` puede expresar con escala 2.

**Decisión aprobada sobre cotizaciones positivas no representables (02/12/2026).** Aprobada por Sebastián e incorporada expresamente a la copia Markdown de **RF-029**: las cotizaciones positivas que no pueden representarse o conservarse con exactitud (ya sea por perder precisión al leer el JSON o por superar `decimal(28,10)`) no se redondean, truncan ni sustituyen por una publicación anterior; impiden confirmar el presupuesto, pero permiten editar y conservar el borrador.

**Tercera auditoría (02/12/2026).** Confirmó la resolución de los hallazgos anteriores y detectó tres defectos técnicos y una omisión documental, ya corregidos:

1. **Pérdida silenciosa de precisión al presentar totales (`UYU 10²⁷ + 0,01`).** `ImporteExacto.Redondear(2)` reducía la escala para forzar la conversión a `decimal` y la pantalla mostraba `,00` en lugar de `,01`. Se corrigió `ImporteExacto.Redondear` para no reducir la escala con pérdida de precisión (devuelve `null` si no entra exacto) y se formatean los importes desde `ImporteExacto` con aritmética exacta (`FormatearRedondeado` / `FormatearHastaDecimales`), manteniendo bloqueada la confirmación y permitiendo guardar y corregir el borrador.
2. **Botón de confirmación habilitado con cotización `10⁻²⁸`.** Cuando la cotización extrema impedía calcular ambos totales, el resumen mostraba una advertencia genérica y dejaba habilitado el botón porque `MotivoNoConfirmable` exigía ambos totales. Se corrigió la condición en `ResumenPresupuestoViewModel` y en la validación del servidor (`ConfirmarDatosPresupuesto` / `ValidadorConfirmacionPresupuesto`) para deshabilitar el botón ante cualquier impedimento económico e informar el motivo correspondiente (`MensajeCotizacionNoGuardable`), verificado además mediante prueba de navegador.
3. **Lectura de cotizaciones JSON con pérdida de precisión (`40,00000000000000000000000000001`).** Al deserializar directamente a `decimal`, el valor se redondeaba a `40` antes de validarse. `ClienteDatosUruguay` ahora inspecciona el texto numérico crudo del JSON (`JsonElement.GetRawText()`) antes de convertirlo, marca la pérdida de precisión (`PerdioPrecisionAlLeer` y `ValorOriginal`) en `CotizacionUsd` sin alterar las reglas de otros módulos y rechaza positivos truncados a cero (por ejemplo `10⁻²⁹`) sin sustituirlos por fechas anteriores. El flujo completo impide confirmar y permite conservar el borrador.
4. **Omisión documental en RF-029 y secciones 8.3–8.5.** Se incorporó expresamente en la copia Markdown de **RF-029** la decisión aprobada sobre cotizaciones no representables y se actualizó este registro con su estado aprobado y traslado pendiente al anteproyecto en Word.

**Segunda auditoría (02/12/2026).** Resultado de Codex: **no aprobado**. La sobrescritura entre pestañas, la columna de acciones, la edición y la eliminación quedaron verificadas. Hallazgos:

1. **Total que se mostraba pero no se podía confirmar.** Con un total de 1,1 × 10²⁷, SqlClient fallaba al preparar el dato. Ahora se comprueba antes, según la tabla.
2. **Redondeo del margen.** Un `decimal` redondea solo a unas 28 cifras. Un total apenas menor que UYU 0,005 podía mostrarse como 0,01 en vez de 0,00. Se corrigió con las cuentas exactas, que también evitan los desbordes en pasos intermedios.
3. **Cotización distinta de la usada.** Una de 40,12345678901 se guardaba como 40,1234567890, y una de 10¹⁸ hacía fallar la confirmación. RF-029 no define este caso. **Decisión aprobada por Sebastián (02/12/2026): bloquear solo la confirmación.** Se conserva la cotización publicada sin redondearla ni reemplazarla por una anterior, y se puede guardar el borrador. Incorporada a la copia Markdown de RF-029.

**Primera auditoría (02/12/2026).** Resultado de Codex: **no aprobado**. Hallazgos:

1. **Sobrescritura entre pestañas.** Después de un dato inválido, el formulario volvía con la versión actual del borrador y al corregirlo se pisaba el cambio de otra pestaña. Ahora se comprueba primero si la pantalla quedó vieja y el formulario conserva su versión original. El mismo problema estaba en «Agregar concepto» y en el cambio de material, de proveedor y de valores, y también se corrigió.
2. **Números que no se pueden calcular.** Un precio de 10¹² con una cantidad de 10¹⁷ daba error 500 y dejaba inaccesible la pantalla. Ahora el cambio se rechaza con un mensaje y el borrador queda como estaba. Se controla en todas las operaciones que cambian conceptos, incluida «Agregar concepto». Un presupuesto que ya tuviera guardado un importe así se puede abrir y corregir, pero no confirmar.
3. **Columna de acciones.** Ver 7.4.

### 8.4. Cambios a trasladar al anteproyecto en Word

Se actualizaron solamente las copias Markdown. **El documento original en Word no se modificó.** Falta trasladar:

| Artefacto | Cambio |
|---|---|
| RNF-001 | La excepción de confirmación alcanza solo a las filas propuestas por la IA. |
| RF-018 | Ídem; los conceptos manuales piden confirmación. |
| RF-027 | No se puede eliminar el último concepto de un tipo base del margen. |
| RF-029 | Cotizaciones positivas no representables o no guardables con exactitud: no se redondean, truncan ni sustituyen por una publicación anterior; permiten editar y guardar el borrador, pero impiden confirmar los datos económicos (RF-31). |
| US-003 | Guardar y descartar modificaciones y eliminaciones de conceptos. |
| US-006 | El escenario «eliminar fila» se refiere a las filas propuestas por la IA. |
| US-011 | Reglas y escenarios para editar y eliminar conceptos manuales. |
| US-012 | Recálculo al eliminar y restricción del último concepto de un tipo base. |

### 8.5. Puntos a definir

- **Filas propuestas por la IA (Sprint 6).** Falta definir si una fila propuesta por la IA sigue sin pedir confirmación después de guardarla o de corregirla a mano. Hoy no existen filas así y la pantalla pide confirmación para todas.
- ~~**RF-029 y la cotización que no se puede guardar exacta.**~~ **Aprobado y resuelto (02/12/2026):** la decisión quedó incorporada expresamente en la copia Markdown de **RF-029** y registrada en 8.4 para su traslado pendiente al anteproyecto en Word.
- ~~**Cotización con más de 28 cifras.**~~ **Resuelto en la tercera auditoría (02/12/2026):** se inspecciona el valor numérico crudo del JSON antes de convertirlo a `decimal`, detectando cualquier pérdida silenciosa de precisión; impide confirmar el presupuesto y permite conservar el borrador.
- **Importes negativos.** Se siguen aceptando en los conceptos con importe manual, como al agregarlos. Ningún requerimiento lo define.

## 9. Desvío en la duración del Sprint 3 y aprendizaje para los próximos sprints

**Fecha de registro:** 03/12/2026  
**Estado:** cierre previsto para hoy, pendiente de confirmar.

El Sprint 3 comenzó el miércoles 18 de noviembre y estaba previsto que terminara el martes 1 de diciembre. La preparación de las tarjetas comenzó la noche anterior y el inicio del trabajo del día 18 se puede comprobar en el [historial de S3-T05](https://trello.com/c/Lc1Y7F3P).

Llegada la fecha de cierre, todavía quedaban actividades pendientes. Decidimos seguir trabajando para completar el sprint, en lugar de cerrarlo el día previsto. Al 3 de diciembre quedan tareas de documentación y cierre que queremos terminar durante la jornada. También hay que tener en cuenta que el 2 de diciembre se incorporó S3-T37, que figura en Done ese mismo día en Trello (ver punto 8). Por eso, al reconstruir el avance, no corresponde afirmar que desde el 1 de diciembre solamente se trabajó en documentación: hay que distinguir el trabajo funcional adicional de las actividades de cierre.

Al revisar lo ocurrido, entendimos que lo correcto hubiera sido cerrar el sprint en la fecha establecida, evaluar el objetivo alcanzado y devolver las tareas no terminadas al Product Backlog para replanificarlas. Esto es lo que habíamos definido en el apartado 2.10.1 del anteproyecto y coincide con la recomendación del tutor de mantener fija la duración de los sprints. No se trata de cambiar ahora las fechas para que coincidan con la planificación, sino de dejar constancia de lo que realmente pasó y aprender de ello.


### 9.1. Datos para el seguimiento del cronograma

| Concepto | Fecha o valor |
|---|---|
| Inicio real | 18/11/2026 |
| Cierre previsto | 01/12/2026 |
| Cierre real | Pendiente de confirmar (previsto para el 03/12/2026) |
| Duración prevista | 14 días calendario |
| Duración real si se cierra el 03/12 | 16 días calendario |
| Desvío si se cierra el 03/12 | +2 días (+14,29 %) |
| Inicio propuesto del Sprint 4 | 04/12/2026, sujeto al cierre efectivo del Sprint 3 |

Las duraciones se cuentan incluyendo las fechas de inicio y cierre. Al preparar la documentación definitiva, confirmar las fechas reales, identificar qué tareas estaban terminadas al cierre previsto y cuáles se completaron después, y evaluar si se alcanzó el objetivo del sprint. No dar por cumplida una historia de usuario solo porque su implementación esté lista: también debe cumplir los criterios de aceptación y calidad que correspondan. Distinguir la documentación de gestión del sprint de la documentación necesaria para considerar terminado el incremento.

### 9.2. Consideraciones para la retrospectiva

Para los próximos sprints queremos ir haciendo la documentación a medida que avanzamos, sin dejar todo para los últimos días. También tenemos que contemplar las actividades de revisión y cierre dentro del período del sprint. Si al llegar la fecha de finalización todavía hay tareas pendientes, lo correcto es cerrar el sprint igualmente, registrar lo que se alcanzó y lo que quedó pendiente, y replanificar esas tareas según su prioridad. No extender el sprint para terminar todo.

Al documentar la retrospectiva, registrar este desvío como una oportunidad de mejora del equipo. Confirmar con ambos integrantes las causas, las medidas acordadas y los resultados de la revisión antes de presentarlos como acuerdos definitivos. Conservar las evidencias de Trello y GitHub y actualizar el seguimiento del cronograma sin modificar retroactivamente la planificación original.

## 10. Sincronización de requerimientos y cierre de definiciones del Sprint 3

**Fecha:** 03/12/2026.  
**Alcance:** documentación, sin cambios en el código ni adelanto de la implementación de US-016.

Durante la preparación del cierre del Sprint 3 se revisaron los cambios pendientes de trasladar al anteproyecto en Word. Se mantienen las modificaciones ya registradas en las secciones 2 y 8. El equipo trasladó los cambios al Word en dos etapas el 03/12/2026; se revisaron las exportaciones a PDF de ambas etapas. Véase 10.4.

### 10.1. Confirmación económica

Se incorporan en RF-031 y US-013 las precisiones registradas en la sección 6: condiciones de confirmación, conservación de los últimos valores confirmados ante modificaciones guardadas, indicación de confirmación desactualizada y revisión de los totales si cambia la cotización entre consulta y confirmación. No se cambia el comportamiento implementado en S3-T23 y S3-T37.

### 10.2. Vigencia de la propuesta comercial

El 03/12/2026 Sebastián aprobó el criterio de que el PDF comercial quede desactualizado desde que se guardan modificaciones técnicas o económicas del presupuesto, sin esperar una nueva confirmación. Los cambios temporales, su descarte y los guardados sin modificaciones no alteran por sí solos su vigencia. El PDF desactualizado se conserva, pero no permite avanzar a revisión interna; una nueva confirmación no recupera por sí sola su vigencia, y será necesario cargar un PDF actualizado. Se mantiene la conservación de los valores económicos confirmados frente al mero paso del tiempo o a nuevas publicaciones de cotización. Se alinea RF-031 con RF-044 y se aclara la referencia de RF-029 a este último.

Se actualizan también US-013 y US-016. US-013 depende de US-012; la comprobación integrada del escenario de vigencia del PDF requiere US-016, pero esto no constituye una dependencia para implementar la confirmación económica. US-016 mantiene su dependencia de US-013.

La definición de negocio queda registrada; falta la revisión del otro integrante y, si corresponde conforme al procedimiento de cambios, la validación de EOP. La implementación de carga y vigencia del PDF y la prueba integrada correspondiente pertenecen al Sprint 4. No se declara ejecutada ni aprobada esa prueba.

### 10.3. Consistencia de instrucciones técnicas

Se corrige la regla de monedas de AGENTS.md para reconocer la excepción específica de RF-029 y RF-031: puede editarse y guardarse el borrador de presupuesto sin una cotización válida representable, pero no confirmarse ni presentar los totales convertidos como definitivos. Se mantiene el tratamiento general de las operaciones que requieren una conversión válida. También se precisa la excepción de confirmación destructiva de RNF-001 y RF-018, limitada a filas propuestas por IA.

### 10.4. Verificación documental y pendientes

El 03/12/2026 se revisó la segunda exportación del anteproyecto (455 páginas) y se contrastaron RF-029, RF-031, RF-044, US-013 y US-016 con la rama de sincronización. La comparación del texto normalizado de las fichas respecto de la primera exportación (452 páginas) confirmó que únicamente cambiaron esos cinco elementos y se mantuvieron los identificadores de las demás fichas. Se ajustaron las copias Markdown para recoger las precisiones de redacción del Word, sin introducir reglas nuevas. La revisión se limita a las fichas afectadas; no constituye una auditoría integral del documento ni una validación funcional de US-016.

- Revisar el [PR #129](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/129) y obtener autorización antes de integrarlo en main.
- Incorporar la evidencia de revisión y las aprobaciones que correspondan.
- Mantener pendiente la prueba integrada de vigencia del PDF y las cuestiones todavía abiertas de la sección 8.5 que no fueron objeto de esta decisión.
