# S4-T31 — Pruebas y correcciones de la gestión inicial de proyectos

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 4  
**Fecha de revisión:** 10/12/2026  
**Referencia:** [PR #152](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/152), código revisado hasta el commit [63c33a1](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/commit/63c33a1).

## 1. Objetivo y alcance

Verificar la gestión inicial de proyectos ya implementada: creación manual, códigos internos únicos, incorporación automática del responsable como participante, listado, búsqueda, filtros, ficha y cambios de estado. Se revisaron las pruebas existentes, se agregaron 14 casos automatizados y se corrigieron dos problemas de la interfaz.

Trazabilidad: US-025 (RF-046/047), US-026 (RF-048/049 y la incorporación inicial del responsable), US-028 (RF-054/055 en el alcance de la ficha existente), US-030 (RF-051), RF-056 en lo relativo a la incorporación automática y RF-073 para los permisos aplicables. RNF-004, RNF-010, RNF-014 y RNF-018. No se incorporan nuevos requerimientos ni funcionalidades.

## 2. Entorno y método

- xUnit y Playwright, utilizando un navegador Chromium compatible y la aplicación ASP.NET Core real ejecutada localmente por HTTPS.
- SQL Server de pruebas con una base aislada y migraciones aplicadas. Los recorridos comprueban la interfaz y, cuando corresponde, los datos persistidos. Se verifica también que no se produzcan errores de JavaScript durante los recorridos.
- Microsoft Entra ID y datosUruguay simulados en los recorridos de navegador; no se prueba el entorno de producción ni la autenticación externa real.
- Pruebas de integración del formulario mediante solicitudes al servidor y pruebas de restricciones relacionales sobre SQL Server real.

## 3. Casos nuevos

Los identificadores de esta tabla son locales al informe (T31-01 a T31-14); no sustituyen la numeración de la matriz de testing del sprint.

| ID | Caso y datos de entrada | Resultado esperado y comprobación en el código |
|---|---|---|
| T31-01 | Supervisor crea «Auditoría planta», cliente activo «Cliente Navegador S.A.», tipo Obra, responsable Ana Responsable. Inicio 11/01/2027; primero fin 10/01/2027, luego 11/01/2027. Busca «S.A.» incluyendo un cliente inactivo en la base. | Listado inicialmente vacío; buscador ofrece solo el cliente activo; fin anterior rechazado sin persistir y conservando el nombre; fin igual aceptado. Código automático PRO-AAAAMMDD-AUDITORÍA PLANTA-0001 con fecha local de Uruguay, estado Pendiente de inicio, responsable como único participante. |
| T31-01 (continuación) | Filtra por «planta», cliente, estado inicial, tipo y responsable; cambia filtro a Cancelado y limpia filtros. Abre ficha. Selecciona Cancelado y cancela el diálogo; luego selecciona En ejecución y confirma. | Una coincidencia con filtros correctos, ninguna con Cancelado; ficha accesible. Cancelar conserva el estado en la base; confirmar guarda En ejecución y lo muestra en pantalla. |
| T31-02 | Operador responsable, pantalla 375 × 812 px, proyecto con 200 letras M sin espacios. | No aparece la acción Nuevo proyecto; listado, ficha y aviso de cambio a En pausa no desbordan horizontalmente; estado En pausa visible. |
| T31-03 | Mismo recorrido de T31-02, pantalla 768 × 1024 px. | Mismo resultado esperado. |
| T31-04 | Administrador, pantalla 375 × 812 px, alta con 200 letras M sin espacios, cliente activo, responsable activo, tipo Obra, inicio 11/01/2027 y fin 11/02/2027. | Formulario y ficha recién creada sin desplazamiento horizontal; aviso de creación correcta visible. |
| T31-05 | Mismo recorrido de T31-04, pantalla 768 × 1024 px. | Mismo resultado esperado. |
| T31-06 | FechaInicio = 2027-02-29 enviada directamente al servidor. | Error de validación en el campo; no aumenta la cantidad de proyectos. |
| T31-07 | FechaInicio = «no es una fecha». | Mismo resultado esperado. |
| T31-08 | FechaEstimadaFinalizacion = 2027-13-01. | Mismo resultado esperado para el campo de finalización. |
| T31-09 | FechaEstimadaFinalizacion = 2027-04-31. | Mismo resultado esperado. |
| T31-10 | Intentar eliminar físicamente en SQL Server el cliente asociado a un proyecto con responsable y otro participante (Bruno Díaz). | SQL Server rechaza el borrado por clave foránea; queda un proyecto y dos asociaciones de participantes. |
| T31-11 | Intentar eliminar físicamente el tipo de proyecto asociado. | SQL Server rechaza el borrado; se conservan proyecto y participantes. |
| T31-12 | Intentar eliminar físicamente al usuario responsable. | SQL Server rechaza el borrado por una restricción referencial; se conservan proyecto y participantes. |
| T31-13 | Intentar eliminar físicamente al usuario participante adicional. | SQL Server rechaza el borrado por la FK de participantes; se conservan proyecto y participantes. |
| T31-14 | Supervisor, pantalla 1366 × 1600 px. El servidor rechaza una fecha de fin anterior a la de inicio; se corrige el campo y, sin salir de él, se hace un solo clic en Crear proyecto. | El formulario se envía con ese único clic, se abre la ficha y queda un proyecto guardado. |

Los seis casos de navegador incluyen el recorrido completo (un caso), la corrección de un dato rechazado (un caso) y dos recorridos parametrizados para dos resoluciones cada uno (cuatro casos). Las cuatro fechas y los cuatro borrados se prueban mediante casos parametrizados independientes.

## 4. Cobertura preexistente reutilizada

Se revisaron pruebas existentes de alta válida, campos obligatorios, nombre demasiado largo, identificadores inexistentes, clientes y responsables inactivos, permisos de alta por rol, consulta de ficha y proyecto inexistente; códigos y correlativos únicos, secuencia global independiente de presupuestos, altas simultáneas, agotamiento de la secuencia en 9999, conservación del código, límites de nombre, estados válidos, filtros combinados, participantes duplicados y guardado sin persistencia parcial cuando falla un participante. No se duplicaron esas pruebas.

## 5. Incidencias y correcciones

### 5.1. Mensaje largo en pantallas chicas

**Incidencia (RNF-014):** el aviso de éxito al crear un proyecto incluye su código completo. Con un nombre de 200 caracteres sin espacios, el texto podía ensanchar la página en celular o tablet.

**Corrección:** en `src/EOP.Gestion.WebApp/wwwroot/css/site.css`, el estilo compartido `.mensaje-cuerpo` conserva `flex: 1` e incorpora `min-width: 0` y `overflow-wrap: anywhere`. Así el cuerpo del mensaje puede reducirse y dividir un texto largo en varios renglones, en lugar de desplazar horizontalmente la página. Los casos T31-04 y T31-05 cubren la regresión. Al tratarse de un estilo compartido, la suite completa ayuda a detectar efectos en otros flujos.

### 5.2. Clic perdido al corregir un campo del alta

**Incidencia (US-026):** si el servidor rechazaba un dato, el usuario lo corregía y hacía clic en Crear proyecto sin salir antes del campo, el formulario podía no enviarse. Se detectó porque T31-01 falló en la integración continua con una `TimeoutException`.

**Causa:** al apretar el botón, el campo perdía el foco, la validación del navegador borraba su mensaje de error y el botón subía 46 px antes de que se soltara el mouse. El clic caía fuera del botón. En las ejecuciones locales no se veía porque, con la página desplazada hasta abajo, el acortamiento se compensaba y el botón quedaba bajo el cursor; con la disposición de la integración continua (Linux) no.

**Corrección:** en `src/EOP.Gestion.WebApp/wwwroot/js/crear-proyecto.js`, el botón Crear proyecto ya no le saca el foco al campo al apretarlo, por lo que nada se mueve durante el clic. La validación se sigue haciendo al enviar el formulario. T31-14 usa una ventana alta para reproducir el problema en cualquier sistema operativo: falla sin la corrección y pasa con ella.

No se modificaron reglas de negocio, entidades, repositorios ni migraciones.

## 6. Archivos de código y pruebas

- [GestionProyectosNavegadorTests.cs](../../../tests/EOP.Gestion.Tests/EndToEnd/GestionProyectosNavegadorTests.cs): seis casos de navegador.
- [crear-proyecto.js](../../../src/EOP.Gestion.WebApp/wwwroot/js/crear-proyecto.js): corrección del clic perdido.
- [FormularioCrearProyectoTests.cs](../../../tests/EOP.Gestion.Tests/Integracion/FormularioCrearProyectoTests.cs): cuatro casos de fechas inexistentes.
- [ProyectosSqlServerTests.cs](../../../tests/EOP.Gestion.Tests/Integracion/ProyectosSqlServerTests.cs): cuatro casos de integridad referencial.
- [site.css](../../../src/EOP.Gestion.WebApp/wwwroot/css/site.css): corrección visual.

## 7. Resultados y evidencia

Compilación Release sin errores y dos ejecuciones locales consecutivas de la suite completa con SQL Server y navegador sobre el commit 63c33a1:

| Ejecución local (por corrida) | Total | Aprobadas | Fallidas | Omitidas |
|---|---:|---:|---:|---:|
| Suite completa | 2566 | 2564 | 0 | 2 |

Las dos omisiones corresponden a las pruebas contra la API real de datosUruguay.

La [ejecución de integración continua sobre el commit 5f75140](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/48618157776) falló en T31-01 por la incidencia 5.2. El resultado posterior a la corrección figura en los [checks del PR #152](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/152/checks); antes de integrar, el del último commit debe estar aprobado.

## 8. Límites y conclusión

La gestión manual de participantes (US-031: agregar y quitar) todavía no estaba implementada en el código revisado, según el alcance registrado en el PR; se verificó la incorporación automática del responsable y la protección de las relaciones existentes, no el flujo manual completo. Sus criterios restantes deberán verificarse cuando se implemente esa funcionalidad. Tampoco se acredita la creación derivada de presupuestos, la modificación general de proyectos ni otras secciones futuras de la ficha.

Los cambios son pertinentes para S4-T31 y las pruebas nuevas complementan la cobertura existente. La aceptación definitiva queda sujeta a la CI del último commit y a la revisión del equipo. Para el cierre del Sprint 4, incorporar la referencia a este informe en la evidencia y matriz de trazabilidad central de `docs/testing/`, sin duplicar innecesariamente la documentación.
