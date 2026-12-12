# S4-T16 — Verificación funcional del envío a revisión interna

**Sprint:** 4 · **Fecha:** 11/12/2026 · **Referencia:** [PR #159](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/159)

Este registro conserva la verificación funcional de S4-T16 para incorporarla después a la evidencia y a la matriz de trazabilidad centrales del Sprint 4 (`docs/testing/`). No las reemplaza.

## 1. Alcance y trazabilidad

Comprobar en un navegador real que «Enviar a revisión interna» pasa el presupuesto de Borrador o Solicitud de modificación del cliente a Para revisión interna, solo con datos económicos confirmados y PDF comercial vigente, y solo para quien tiene permiso.

- **Historia de usuario:** US-017 (escenarios «Operador Responsable envía a revisión interna», «PDF disponible», «falta PDF» y «presupuesto modificado»).
- **Requerimientos funcionales:** RF-02, RF-32, RF-44, RF-73.
- **No funcionales:** RNF-4 (control de acceso en el servidor), RNF-10 (validación en el servidor), RNF-19 (retroalimentación visual).

## 2. Entorno y método de ejecución

| Dato | Valor |
|---|---|
| Rama y commit probados | `feat/S4-T16-solicitud-revision-interna`, commit `9e40c35` (código de producción del PR #159). Depende de S4-T15 (`72ca19a`). |
| Método | **Prueba en navegador asistida por IA** (Claude Code manejando Playwright). **No es una prueba manual de un integrante del equipo.** |
| Navegador | Microsoft Edge (canal `msedge` de Playwright), ventana de 1366 × 900, solo escritorio. |
| Aplicación | La aplicación real (controladores, casos de uso, repositorios, vistas, JavaScript) escuchando por HTTPS en un puerto local, con SQL Server LocalDB real y migraciones aplicadas. |
| Datos | Solo datos de prueba, en una base temporal `EOP_Pruebas_*` que se creó y se eliminó en cada caso. No se tocó `EopGestionDev`, Azure ni datos reales. |
| Sustituido | **Microsoft Entra ID** (el inicio de sesión se simula: no hubo contraseña ni MFA), **datosUruguay** (cotización fija de 40 UYU/USD) y **Azure Blob Storage** (almacenamiento en memoria; el PDF no llegó a Azure real). |
| Cómo se ejecutó | Un recorrido temporal de Playwright, que no se incorporó al repositorio. Se conserva una copia como texto ([VerificacionS4T16NavegadorTests.cs.txt](evidencias-s4-t16/VerificacionS4T16NavegadorTests.cs.txt)). Para sustituir el almacenamiento se agregaron dos líneas al arnés de pruebas existente, también temporales ([diferencia](evidencias-s4-t16/ajuste-temporal-almacenamiento-simulado.diff.txt)) y revertidas al terminar. No se modificó código de producción. |
| Herramientas | .NET SDK 10.0.404, Windows 11. |

Los datos mostrados en las capturas son de prueba; no hay credenciales ni datos de clientes reales. Los cuatro perfiles se crearon como usuarios de prueba (Administrador, Supervisor, Operador responsable y Operador no responsable).

**Primera ejecución:** tres casos (2, 3 y 5) fallaron por un error del propio script (el selector del aviso era ambiguo: coincidía con el aviso emergente y con una alerta oculta de la pantalla). No fue un defecto del producto. Se corrigió el selector del script y se ejecutó de nuevo; los resultados de abajo son los de la última ejecución, con los seis casos aprobados.

## 3. Resultados

| ID | Caso | Estado |
|---|---|---|
| S4T16-C1 | Flujo exitoso | **Aprobado** |
| S4T16-C2 | Presupuesto sin PDF | **Aprobado** |
| S4T16-C3 | PDF desactualizado | **Aprobado** |
| S4T16-C4 | Permisos por perfil | **Aprobado** |
| S4T16-C5 | Estado no permitido y envío repetido | **Aprobado** |
| S4T16-C6 | Solicitud de modificación del cliente | **Aprobado**, con la limitación de la sección 5 |

Aprobados: 6. Fallidos: 0. No ejecutados: 0.

### S4T16-C1 — Flujo exitoso (US-017 «Operador Responsable envía» y «PDF disponible»; RF-32, RF-44)

- **Precondiciones:** Operador de prueba; cliente y tipo de proyecto cargados; cotización publicada.
- **Pasos:** crear el presupuesto desde el formulario; agregar «Instalación» (mano de obra, UYU 2.500) y «Andamios» (alquiler, USD 100); guardar el borrador; confirmar en el resumen; en Documentos comprobar el botón sin PDF; cargar un PDF válido; comprobar el botón; enviar a revisión interna; recargar; volver al listado.
- **Esperado:** el botón está deshabilitado sin PDF y habilitado con PDF vigente. Tras enviar, el estado es Para revisión interna, persiste al recargar y en el listado, los demás datos no cambian y no hay envío al cliente.
- **Obtenido:** como se esperaba. Estado antes: Borrador; después: Para revisión interna. Totales confirmados UYU 6.500,00 y USD 162,50, PDF, nombre del PDF, cotización, fecha de confirmación, código, nombre y responsable idénticos antes y después. El estado nunca pasó a «Enviado»; el listado muestra «Para revisión interna» y el aviso dice «Todavía no se envió nada al cliente». Solo se guardó un PDF.
- **Capturas:** [creado](evidencias-s4-t16/c1-01-presupuesto-creado.png), [sin PDF](evidencias-s4-t16/c1-02-documentos-sin-pdf.png), [con PDF vigente](evidencias-s4-t16/c1-03-documentos-con-pdf-vigente.png), [Para revisión interna](evidencias-s4-t16/c1-04-para-revision-interna.png), [listado](evidencias-s4-t16/c1-05-listado.png).

### S4T16-C2 — Presupuesto sin PDF (US-017 «falta PDF»; RF-44)

- **Precondiciones:** presupuesto con datos confirmados y sin PDF.
- **Pasos:** abrir Documentos; luego forzar el envío saltando el botón deshabilitado (se envió desde el navegador el mismo formulario con un token válido).
- **Esperado:** botón deshabilitado con el motivo; el envío forzado se rechaza y el estado se conserva.
- **Obtenido:** como se esperaba. El botón aparece deshabilitado con «tiene que haber una propuesta comercial PDF vigente». El envío forzado mostró ese mismo mensaje y el registro del presupuesto quedó idéntico, en Borrador.
- **Capturas:** [botón deshabilitado](evidencias-s4-t16/c2-01-boton-deshabilitado-sin-pdf.png), [envío forzado rechazado](evidencias-s4-t16/c2-02-envio-forzado-rechazado.png).

### S4T16-C3 — PDF desactualizado (US-017; RF-44)

- **Precondiciones:** datos confirmados y PDF vigente.
- **Pasos:** agregar un traslado de UYU 500 y guardar; ver Documentos; forzar el envío; volver a confirmar; ver Documentos y forzar el envío; sustituir el PDF; enviar.
- **Esperado:** tras guardar, el PDF queda desactualizado y el envío no se permite. Confirmar de nuevo no restablece la vigencia. Al sustituir el PDF se habilita el envío.
- **Obtenido:** como se esperaba. Tras guardar: PDF «Desactualizado» (se conserva asociado), confirmación desactualizada y botón deshabilitado con «Confirmá nuevamente los datos». El envío forzado se rechazó sin cambios. Tras reconfirmar: confirmación al día pero el PDF **sigue desactualizado**, botón deshabilitado y envío forzado rechazado, con el presupuesto en Borrador. Al sustituir el PDF aparece «Vigente», se habilita el botón y el envío lleva a Para revisión interna (se guardaron dos PDF en total).
- **Capturas:** [PDF desactualizado](evidencias-s4-t16/c3-01-pdf-desactualizado.png), [reconfirmado, sigue desactualizado](evidencias-s4-t16/c3-02-reconfirmado-pdf-sigue-desactualizado.png), [PDF sustituido](evidencias-s4-t16/c3-03-pdf-sustituido-boton-habilitado.png).

### S4T16-C4 — Permisos (US-017 «Operador Responsable envía»; RF-73; RNF-4)

- **Precondiciones:** un Operador responsable prepara cuatro presupuestos con datos confirmados y PDF vigente (uno para cada perfil).
- **Pasos:** el Operador responsable, un Supervisor y un Administrador (estos dos sobre presupuestos de otro usuario) abren Documentos y envían. Un Operador que no es responsable intenta abrir Documentos y enviar por acceso directo.
- **Esperado:** los tres primeros ven el botón habilitado y pasan el presupuesto a Para revisión interna. El Operador no responsable es rechazado por el servidor y el presupuesto no cambia.
- **Obtenido:** como se esperaba. Operador responsable, Supervisor y Administrador: presupuesto en Para revisión interna. Operador no responsable: «Acceso denegado» tanto al abrir Documentos como al enviar por acceso directo; el presupuesto quedó idéntico, en Borrador. Como ese usuario no puede abrir Documentos, la acción nunca se le ofrece.
- **Capturas:** [Operador responsable](evidencias-s4-t16/c4-01-operador-responsable.png), [Supervisor](evidencias-s4-t16/c4-02-supervisor-boton-habilitado.png), [Administrador](evidencias-s4-t16/c4-03-administrador-boton-habilitado.png), [no responsable, Documentos denegado](evidencias-s4-t16/c4-04-operador-no-responsable-documentos-denegado.png), [no responsable, envío directo denegado](evidencias-s4-t16/c4-05-operador-no-responsable-envio-directo-denegado.png).

### S4T16-C5 — Estado no permitido y envío repetido (US-017; RF-02, RF-32)

- **Precondiciones:** presupuesto ya enviado a Para revisión interna.
- **Pasos:** recargar Documentos; forzar un nuevo envío.
- **Esperado:** no hay botón; el nuevo envío se rechaza y no produce cambios.
- **Obtenido:** como se esperaba. La pantalla no ofrece el botón y muestra «El presupuesto está en revisión interna». El reenvío forzado mostró «Solo se puede enviar a revisión interna un presupuesto en Borrador o en Solicitud de modificación del cliente.» y el registro quedó idéntico.
- **Capturas:** [sin botón](evidencias-s4-t16/c5-01-ya-en-revision-sin-boton.png), [reenvío rechazado](evidencias-s4-t16/c5-02-reenvio-rechazado.png).

### S4T16-C6 — Solicitud de modificación del cliente (US-017 «presupuesto modificado»)

- **Precondiciones:** presupuesto enviado a revisión y luego dejado en Solicitud de modificación del cliente **directamente en la base de prueba** (ver sección 5).
- **Pasos:** ver Documentos; agregar un traslado de UYU 300 y guardar; reconfirmar; cargar un PDF actualizado; enviar.
- **Esperado:** tras modificar, el envío no está disponible hasta reconfirmar y cargar un PDF actualizado. Cumplido eso, vuelve a Para revisión interna.
- **Obtenido:** como se esperaba. Tras modificar el botón queda deshabilitado, también después de reconfirmar; con el PDF actualizado se habilita y el presupuesto vuelve a Para revisión interna con el PDF vigente.
- **Capturas:** [Solicitud de modificación](evidencias-s4-t16/c6-01-solicitud-de-modificacion.png), [modificado, botón deshabilitado](evidencias-s4-t16/c6-02-modificado-boton-deshabilitado.png), [PDF actualizado](evidencias-s4-t16/c6-03-pdf-actualizado-boton-habilitado.png), [vuelve a revisión interna](evidencias-s4-t16/c6-04-vuelve-a-revision-interna.png).

## 4. Hallazgos (registrados, sin corregir)

No se encontraron defectos funcionales. Observación menor:

- **H1 (cosmética):** el indicador de etapas de Documentos sigue mostrando «Revisión interna — Pendiente» aunque el presupuesto ya esté Para revisión interna. El indicador es informativo y recibe solo la etapa actual (1 a 3); la etapa 4 nunca figura como actual o completada. No afecta el estado ni los datos. Queda para que el equipo decida si corresponde a US-017, a US-018 o a ninguna.

## 5. Límites y pruebas no cubiertas

- **Inicio de sesión real:** no se probó con Microsoft Entra ID ni MFA; la autenticación fue simulada.
- **Azure real:** el PDF se guardó en un almacenamiento en memoria, no en Azure Blob Storage. S4-T14 y S4-T15 ya cuentan con una prueba manual contra Azure real.
- **Solicitud de modificación del cliente (C6):** el registro de la respuesta del cliente (US-019) no está implementado. El estado se dejó en Solicitud de modificación del cliente con una modificación directa en la base de prueba aislada, así que no se probó la transición real que llega a ese estado.
- **Pruebas manuales de integrantes:** no se hicieron. Este registro corresponde solamente a la ejecución asistida por IA descrita arriba.
- **Pantallas:** solo escritorio (1366 × 900). No se verificó el comportamiento en celular ni en tableta (RNF-14).
- **Concurrencia y token antifalsificación:** no se probaron en el navegador; las cubren las pruebas automatizadas del PR (por ejemplo, el repositorio que vuelve a comprobar todo en la transacción y el rechazo de pedidos sin token).
- **Presupuestos en estados Aprobado, Rechazado, Vencido, Cancelado y Enviado:** no se recorrieron en el navegador; las cubren las pruebas de integración del PR.
- Una ejecución en una sola máquina y un único navegador.
