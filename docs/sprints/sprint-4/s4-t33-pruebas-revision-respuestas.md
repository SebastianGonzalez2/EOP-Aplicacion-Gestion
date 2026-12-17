# S4-T33 — Pruebas de revisión interna, registro del envío y respuestas del cliente

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 4  
**Fecha de revisión:** 17/12/2026  
**Referencia:** [PR #178](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/178), rama `test/S4-T33-revision-respuestas`, creada desde `main` en el commit [d6d7f09](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/commit/d6d7f09).

## 1. Objetivo y alcance

Verificar estados, permisos, confirmación del envío, rechazo y solicitud de modificación del flujo comercial implementado en S4-T16 a S4-T24. Se revisaron las pruebas existentes contra los criterios de aceptación y se agregaron 19 pruebas (70 casos) automatizadas para los escenarios que no estaban cubiertos de punta a punta. No se encontraron defectos y no se modificó código de producción.

Trazabilidad: US-017 (RF-32), US-018 (RF-33, RF-34, RF-36), US-019 (RF-35, RF-36), RF-44 en lo que afecta al PDF vigente y la matriz de autorización de RF-73. RNF-001, RNF-004, RNF-005 y RNF-010. Se aplican las decisiones de [consideraciones-documentacion.md](consideraciones-documentacion.md), sección 7 (7.1 fecha de carga del PDF, 7.2 solicitud de modificación con y sin cambios económicos, 7.3 vencimiento al responder, 7.4 mensaje de WhatsApp) y secciones 8 y 9 (S4-T22 y S4-T23 resueltas dentro de S4-T20).

Fuera de alcance: la reapertura de presupuestos vencidos y la comprobación del vencimiento al listar o consultar (US-020, Sprint 7), el acceso desde el proyecto (US-032), la creación del proyecto al aprobar, su transacción y su concurrencia (ya cubiertas en [S4-T34](s4-t34-pruebas-aprobacion-proyectos.md)) y el Excel y el PDF comercial (ya cubiertos en [S4-T32](s4-t32-pruebas-excel-pdf.md)).

## 2. Entorno y método

- xUnit con la aplicación ASP.NET Core real (`WebApplicationFactory`), solicitudes HTTP con los formularios reales de cada pantalla (incluido el token antifalsificación) y solicitudes armadas a mano para simular el acceso directo, y SQL Server LocalDB con migraciones aplicadas en una base aislada por prueba.
- Microsoft Entra ID y datosUruguay simulados.
- **Azure Blob Storage simulado** (`AlmacenamientoPdfDePrueba`). Ninguna prueba de esta tarea usa el Azure real.
- Reloj fijo (`RelojFijo`) en las pruebas que dependen de la hora de Uruguay; las demás usan el reloj real.
- Las fallas de SQL Server se provocan con una restricción `CHECK` temporal que impide el estado de destino; después se quita y se reintenta.

## 3. Casos nuevos

Los identificadores son locales a este informe. Todos están en [ConfirmarDatosSqlServerTests.QaRevisionRespuestas.cs](../../../tests/EOP.Gestion.Tests/Integracion/ConfirmarDatosSqlServerTests.QaRevisionRespuestas.cs).

**Registro del envío (US-018)**

| ID | Caso | Resultado esperado |
|---|---|---|
| T33-01 | Supervisor y Administrador, con Correo electrónico y con WhatsApp, abren el registro desde Para revisión interna y lo confirman con la fecha propuesta (4 casos). | Abrir la pantalla no cambia el estado y propone el día de hoy. Al confirmar: Enviado, medio y fecha guardados, vencimiento = fecha + plazo en días corridos; importes, cotización, fecha de confirmación, referencia, nombre y fecha de carga del PDF sin cambios; conceptos intactos; el almacenamiento no se lee. |
| T33-02 | Se abre la pantalla, se toma el enlace «Abrir WhatsApp» y se cancela. | Enlace `wa.me` con el número del cliente y solo el parámetro `text`; mensaje exacto de la sección 7.4 con el nombre del proyecto; sin `http`, `www`, `.pdf` ni rutas o referencias del PDF; la referencia privada no aparece en la página; nada se registra. |
| T33-03 | Solicitudes directas: sin confirmación, sin medio, medio «Fax», medio «99», sin fecha, fecha de mañana y fecha anterior a la carga del PDF (7 casos). | Vuelve al registro con el motivo de cada caso y la confirmación desmarcada; el presupuesto no cambia. |
| T33-04 | Registro de envío pedido en Borrador, Solicitud de modificación, Aprobado, Rechazado, Vencido y Cancelado (6 casos). | La pantalla redirige a Documentos; la solicitud directa informa «El presupuesto debe estar en revisión interna.» y no cambia nada. |
| T33-05 | Se reenvía el formulario de un envío ya registrado con otro medio. | Se informa que debe estar en revisión interna; se conserva el primer registro. |
| T33-06 | Operador responsable, Operador no responsable, y Supervisor y Administrador inactivados con la pantalla abierta (4 casos). | Acceso denegado a la pantalla y al registro para el Operador; el usuario inactivado no registra; el presupuesto sigue en Para revisión interna. |
| T33-07 | Con la pantalla abierta, el Operador responsable guarda un cambio y el PDF queda desactualizado. | «El presupuesto debe tener un PDF comercial vigente.»; no se guarda medio, fecha ni vencimiento. |
| T33-08 | SQL Server falla al guardar el envío; luego se reintenta. | Mensaje genérico sin detalles internos; nada queda a medias; el reintento registra el envío. |
| T33-09 | Plazo de vigencia en el tope técnico de DT-11 y un día más (2 casos). | En el tope se registra y SQL Server guarda el vencimiento 31/12/9999; con un día más se informa que el plazo no permite calcular el vencimiento, sin error interno ni cambios. |
| T33-10 | Reloj fijo: 22:30 del 9/3/2027 en Uruguay (10/3 en UTC); PDF cargado a las 23:00 del 1/3 en Uruguay (2/3 en UTC). | Propone y limita la fecha al 9/3; rechaza el 10/3 por futura y el 28/2 por anterior a la carga; acepta el 1/3 y calcula el vencimiento 31/3. |

**Respuestas del cliente (US-019)**

| ID | Caso | Resultado esperado |
|---|---|---|
| T33-11 | Rechazo con motivo «Precio elevado»; después, el mismo formulario con otro motivo y pedidos directos de Aprobar, Solicitud de modificación, revisión interna y registro de envío. | Rechazado con su motivo, visible en la información general; ningún pedido posterior cambia el presupuesto ni el motivo; no se crea otro proyecto y el listado no ofrece respuestas. |
| T33-12 | SQL Server falla al registrar el rechazo o la solicitud de modificación; luego se reintenta (2 casos). | Mensaje genérico; estado, motivo y marca del PDF sin cambios parciales; el reintento se registra. |
| T33-13 | Solicitud de modificación enviada sin la confirmación explícita. | «Debés confirmar la respuesta seleccionada.»; el presupuesto y la vigencia del PDF no cambian. |
| T33-14 | Recorrido completo por la aplicación: envío, solicitud de modificación, edición, PDF nuevo, revisión y nuevo envío, sin y con cambios económicos guardados (2 casos). | La solicitud conserva el PDF pero lo desactualiza en la misma operación y habilita la edición; no se puede volver a revisión sin PDF nuevo. Sin cambios económicos alcanza con el PDF nuevo y se conserva la confirmación original. Con cambios, el PDF se rechaza y la revisión pide reconfirmar hasta confirmar de nuevo (totales UYU 6.700 y USD 167,50). En ambos termina en un nuevo envío con el PDF nuevo. |
| T33-15 | Operador responsable con las tres respuestas, Operador no responsable, y Supervisor y Administrador inactivados con la confirmación abierta (7 casos). | Acceso denegado al Operador en la pantalla y en la operación; el inactivado no registra; con proyecto asociado, tampoco se aprueba. |
| T33-16 | Rechazar y Solicitud de modificación desde los siete estados distintos de Enviado, y Aprobar desde Borrador, Para revisión interna, Solicitud de modificación y Cancelado (17 casos). | La pantalla redirige al listado y la solicitud directa no modifica el presupuesto ni crea proyectos. |
| T33-17 | Con la confirmación abierta, otro usuario registra antes una respuesta distinta (4 combinaciones). | La segunda respuesta no pisa la primera: estado, motivo y marca del PDF quedan como los dejó la primera. |
| T33-18 | Solicitudes directas: respuesta «99» o «Cancelar», motivo «99» o inexistente, motivo con Solicitud de modificación o con Aprobar, y rechazo sin token antifalsificación (7 casos). | Ninguna modifica el presupuesto; sin token, 400. |
| T33-19 | Reloj fijo un segundo antes de la medianoche de Uruguay del día del vencimiento. | Todavía no está vencido: la solicitud de modificación se registra. Complementa la prueba existente a la medianoche. |

## 4. Cobertura preexistente reutilizada

**Revisión interna (US-017).** `EnviarARevisionInternaTests` y `ConfirmarDatosSqlServerTests.RevisionInterna` ya cubrían: paso desde Borrador y desde Solicitud de modificación para los tres roles autorizados, rechazo desde los demás estados (incluido el reenvío desde Para revisión interna), sin datos confirmados, con confirmación desactualizada, sin PDF o con PDF desactualizado, Operador no responsable por URL directa, sin token, falla de SQL Server y las comprobaciones repetidas en la transacción (PDF desactualizado, estado cambiado y usuario inactivado antes de guardar). No se agregaron pruebas de revisión interna; T33-14 la recorre después de la solicitud de modificación.

**Registro del envío.** `RegistroEnvioComercialTests`, `RegistrarEnvioPresupuestoTests` y `RegistroEnvioComercialSqlServerTests` ya cubrían el caso de uso, la entidad y el repositorio: permisos, confirmación, medio, fecha futura y anterior al PDF, día de Uruguay, conservación de importes y PDF, cálculo en días corridos, plazo inválido, fecha máxima representable, doble registro, envíos simultáneos, permisos cambiados y restricciones de la base. La matriz de RF-73 (`MatrizDeAutorizacionTests`) verifica los roles de cada acción. La generación del enlace de WhatsApp tenía pruebas unitarias.

**Respuestas.** `RegistroRespuestaComercialTests`, `RegistroRespuestaComercialSqlServerTests`, `SolicitudModificacionTests`, `SolicitudModificacionSqlServerTests`, `CalculadorVencimientoPresupuestoTests` y `ConfirmarDatosSqlServerTests.Respuesta`, `.Aprobacion` y `.Vencimiento` ya cubrían: acciones del listado por rol, rechazo con y sin motivo o confirmación, solicitud de modificación desde el formulario, recorrido posterior a nivel de repositorio, aprobación con y sin proyecto, cliente inactivo, aprobación sin confirmación o ya no pendiente, respuestas simultáneas, vencimiento al responder a la medianoche de Uruguay y restricciones de la base. No se duplicaron esas pruebas.

## 5. Incidencias

No se detectaron defectos en el alcance revisado. Dos observaciones para decisión del equipo, sin cambios en el código:

- **Envío con el vencimiento ya cumplido.** Si el PDF se cargó hace más días que el plazo de vigencia y el envío se registra con una fecha antigua, el presupuesto pasa a Enviado con una fecha de vencimiento ya alcanzada; se marca Vencido recién al intentar responder (sección 7.3). RF-34, RF-36 y US-018 no definen este caso. Conviene tratarlo junto con US-020.
- **Tope del plazo de vigencia.** S4-T18 resolvió el tope técnico de DT-11 como el máximo representable (vencimiento 31/12/9999), lo que evita el error interno. No existe un máximo de negocio para el plazo; DT-11 (punto 2) sugería confirmarlo con EOP.

## 6. Comprobaciones manuales

Las pruebas automatizadas no usan Entra ID ni Azure reales. Por eso se hizo un recorrido manual el 17/12/2026, con la aplicación local, inicio de sesión de Entra ID del entorno de desarrollo, almacenamiento real en Azure y un usuario Administrador. Lo realizó el integrante, que confirmó todos los resultados esperados:

| Paso | Resultado esperado | Resultado |
|---|---|---|
| Cargar un PDF actualizado en un presupuesto con el PDF desactualizado | Se guarda en Azure y queda vigente | Correcto |
| Enviar a revisión interna | Pasa a «Para revisión interna» | Correcto |
| Abrir la pantalla de envío | La fecha viene cargada con el día actual | Correcto |
| Elegir «Correo electrónico» y luego «WhatsApp» (`registrar-envio.js`) | Cambian las indicaciones; con WhatsApp aparecen el número del cliente y el botón «Abrir WhatsApp» | Correcto |
| Abrir WhatsApp con un número de prueba | Se abre la conversación con el mensaje precargado, sin enlaces ni adjuntos | Correcto |
| Cancelar sin confirmar el envío | El presupuesto sigue en revisión interna | Correcto |
| Registrar el envío confirmado | Mensaje de éxito; pasa a «Enviado / pendiente de respuesta del cliente» | Correcto |
| Acciones de respuesta en el listado | Aparecen Aprobar, Rechazar y Solicitud de modificación | Correcto |
| Rechazar sin motivo y con motivo | Sin motivo no se registra; con motivo queda «Rechazado» y el motivo se ve en Documentos | Correcto |

**Incidencia de entorno, no de la aplicación.** La primera carga del PDF falló con «No se pudo guardar el PDF». La causa fue que la cuenta de almacenamiento solo acepta conexiones desde IPs permitidas (acción por defecto «Deny») y la IP del equipo no estaba en la lista. Es la misma situación registrada en [S4-T14](s4-t14-prueba-manual-almacenamiento-privado.md), sección 5. Se agregó la IP temporalmente y se quitó al terminar. Se comprobó que el firewall volvió a su estado inicial: «Deny» con las mismas 22 IPs permitidas. No se registra el valor de la IP.

Quedan pendientes:

1. **Abrir WhatsApp en un celular**: el recorrido se hizo desde la computadora. Falta comprobarlo en un teléfono.
2. **Consulta y descarga del PDF desde Azure real** en la pantalla de registro: sigue pendiente desde [S4-T32](s4-t32-pruebas-excel-pdf.md), sección 6.
3. **Solicitud de modificación y aprobación en el navegador**: no formaron parte de este recorrido. Tienen cobertura automatizada de punta a punta (T33-13, T33-14 y las pruebas de la sección 4).

**Observación de diseño, fuera del alcance de esta tarea.** En el listado de presupuestos, a los botones de respuesta les falta espacio en la columna de acciones, y para abrir un presupuesto hay que usar la flecha. El ajuste se trata en un PR aparte.

## 7. Resultados

Compilación de la solución en Release sin errores. Ejecución local con SQL Server LocalDB:

| Ejecución local | Total | Aprobadas | Fallidas | Omitidas |
|---|---:|---:|---:|---:|
| Pruebas nuevas de S4-T33 | 70 | 70 | 0 | 0 |
| Suite completa (Release) | 3067 | 3065 | 0 | 2 |

Las dos omisiones corresponden a las pruebas contra la API real de datosUruguay, que requieren habilitarse expresamente.

El resultado de la integración continua figura en los [checks del PR #178](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/178/checks); antes de integrar, el del último commit debe estar aprobado.

## 8. Conclusión

Los criterios de aceptación de US-017, US-018 y US-019 que corresponden a funcionalidades implementadas tienen cobertura automatizada, ahora también de punta a punta por HTTP, con almacenamiento y Entra ID simulados. El recorrido manual con Entra ID y Azure reales confirmó el comportamiento en el navegador. Quedan las comprobaciones pendientes de la sección 6 y los escenarios que dependen de US-020 y US-032. Para el cierre del Sprint 4, incorporar la referencia a este informe en la evidencia y matriz de trazabilidad centrales de `docs/testing/`.
