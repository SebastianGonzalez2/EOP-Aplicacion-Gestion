# S4-T32 — Pruebas de generación de Excel y carga del PDF comercial

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 4  
**Fecha de revisión:** 14/12/2026  
**Referencia:** [PR #165](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/165), rama `test/S4-T32-excel-pdf`, creada desde `main` en el commit [c194745](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/commit/c194745).

## 1. Objetivo y alcance

Verificar la generación y descarga del Excel del presupuesto (S4-T10, S4-T11, S4-T12) y la carga, sustitución, vigencia y consulta del PDF comercial (S4-T13, S4-T14, S4-T15 y la consulta de S4-T17). Se revisaron las pruebas existentes contra los criterios de aceptación y se agregaron 19 casos automatizados para los escenarios que no estaban cubiertos. No se encontraron defectos y no se modificó código de producción.

Trazabilidad: US-014 (RF-37, RF-38), US-016 (RF-44), RF-31 y RF-34 en lo que usan del PDF, RF-73. RNF-004, RNF-005, RNF-006, RNF-010 y RNF-013. Se aplican las decisiones de [consideraciones-documentacion.md](consideraciones-documentacion.md), secciones 3 (confirmación actualizada y diseño de la planilla) y 7.1 (fecha de carga del PDF).

Fuera de alcance, por depender de tareas pendientes: la desactualización del PDF al registrar una Solicitud de modificación del cliente (S4-T22) y la generación del Excel desde la pestaña Presupuesto del proyecto (US-032).

## 2. Entorno y método

- xUnit con la aplicación ASP.NET Core real (`WebApplicationFactory`), solicitudes HTTP directas y SQL Server LocalDB con migraciones aplicadas en una base aislada por prueba.
- Microsoft Entra ID y datosUruguay simulados.
- **Azure Blob Storage simulado** (`AlmacenamientoPdfDePrueba`): registra lo guardado, lo devuelve por su referencia y permite provocar fallas al guardar y al leer. Ninguna de las pruebas de esta tarea usa el Azure real; las pruebas contra Azure real son las registradas en S4-T14 y S4-T15 (sección 6).

## 3. Casos nuevos

Los identificadores son locales a este informe. Todos están en [ConfirmarDatosSqlServerTests.QaExcelPdf.cs](../../../tests/EOP.Gestion.Tests/Integracion/ConfirmarDatosSqlServerTests.QaExcelPdf.cs).

| ID | Caso | Resultado esperado |
|---|---|---|
| T32-01 | Supervisor confirma con cotización 40; se publica otra de 45; descarga el Excel por HTTP. | Botón habilitado; el archivo trae el código del presupuesto, totales USD 155 y UYU 6.200, cotización 40 y su fecha de publicación; la confirmación sigue actualizada. |
| T32-02 | Operador responsable pide el Excel directamente sin confirmar y, después, con la confirmación desactualizada. | 409 con el motivo correspondiente; el presupuesto y sus conceptos no cambian en ninguno de los dos rechazos. |
| T32-03 | Supervisor descarga el Excel, se lo inactiva con la sesión abierta y vuelve a pedirlo. | La segunda solicitud no entrega el archivo. |
| T32-04/05 | Supervisor y Administrador consultan el PDF vigente en Para revisión interna: vista previa y descarga. | Vista previa `application/pdf` sin adjunto; descarga como adjunto `Pres. 20261130 - Proyecto Confirmación.pdf`; mismos bytes cargados; `nosniff` y `no-store`; la referencia privada no aparece en la respuesta; el presupuesto no cambia. |
| T32-06 | Se sustituye el PDF y se descarga. | Se entrega el PDF nuevo, con el mismo nombre comercial. |
| T32-07 | Operador responsable pide la vista previa y la descarga directamente. | Acceso denegado en ambas; no se lee el almacenamiento. |
| T32-08/09 | Solicitud directa con el presupuesto en Borrador, o en Para revisión interna con el PDF desactualizado. | 409 con el motivo; no se lee el almacenamiento ni cambia el presupuesto. |
| T32-10 | Administrador consulta sin PDF cargado y un presupuesto inexistente. | 409 por falta de PDF vigente y 404; no se lee el almacenamiento. |
| T32-11 | El archivo ya no está en el almacenamiento. | 404 con un mensaje sin la referencia; el presupuesto no cambia. |
| T32-12 | El almacenamiento falla al leer. | 500 con un mensaje genérico, sin detalles internos; el PDF sigue asociado y vigente. |
| T32-13 a T32-17 | Carga por solicitud directa: sin archivo, vacío, extensión `.docx` con contenido PDF, PDF sin `%%EOF`, y PDF con cabecera y `%%EOF` pero estructura ilegible. | Mensaje de cada validación; nada llega al almacenamiento ni se asocia. El último caso comprueba que el validador de estructura está conectado en la aplicación real. |
| T32-18 | Carga en un presupuesto inexistente. | 404; nada llega al almacenamiento. |
| T32-19 | El servicio de almacenamiento no se puede crear (falta configuración). | Mensaje «El almacenamiento de archivos no está disponible.», sin detalles de configuración; no se asocia nada; Documentos y el Excel siguen funcionando. |

Para estos casos se amplió el almacenamiento simulado de [ConfirmarDatosSqlServerTests.ValidarPdf.cs](../../../tests/EOP.Gestion.Tests/Integracion/ConfirmarDatosSqlServerTests.ValidarPdf.cs) para que también devuelva archivos y simule fallas de lectura; las pruebas que ya lo usaban no cambian.

## 4. Cobertura preexistente reutilizada

**Excel.** `GenerarExcelPresupuestoTests` (unitarias), `PrecisionNumericaExcelTests`, `GenerarExcelPresupuestoSqlServerTests`, `ConfirmarDatosSqlServerTests.DescargaExcel` y el recorrido de navegador `GenerarExcel_MuestraElAvanceDescargaYSeRestableceAunqueFalle` ya cubrían: cuatro hojas en orden, contenido de cada hoja, consistencia de importes entre hojas y suma de filas, USD y UYU separados, precisión y redondeo (RF-29), cotización y totales confirmados, precios históricos, ciclo de confirmación (nunca confirmado, desactualizada, guardado sin cambios, nueva confirmación), nueva publicación de cotización a nivel de caso de uso, generación reiterada sin escribir en la base, concurrencia con guardados, permisos por rol y responsabilidad, nombre y tipo del archivo descargado, `no-store`, falla de la generación y el indicador de procesamiento. También los criterios visuales comprobables: celdas centradas, colores #173B50 y #176B75, texto blanco en títulos, filas alternadas, cuadrícula oculta, orientación y área de impresión, encabezados congelados, filtros, formatos con moneda explícita y fechas dd/mm/yyyy, sin fórmulas ni campos de estado de confirmación.

**PDF.** `ValidadorPdfPresupuestoTests`, `ValidadorEstructuraPdfTests`, `ServicioAlmacenamientoBlobTests`, `VigenciaPdfComercialTests`, `FechaCargaPdfComercialSqlServerTests`, `RegistrarEnvioPresupuestoTests` y `ConfirmarDatosSqlServerTests.ValidarPdf` ya cubrían: carga válida con nombre de RF-44 y fecha de carga, archivo de texto rechazado, permisos por rol, responsabilidad y estado, carga sin confirmación o con confirmación desactualizada, falla de Azure y de SQL Server sin asociación parcial, cambio de condiciones durante la subida, sustitución con conservación del PDF anterior ante fallas, desactualización al guardar cambios o reconfirmar con otros valores, vigencia ante cambios temporales, guardado sin cambios y nueva cotización, y el caso de uso de consulta del PDF. No se duplicaron esas pruebas.

## 5. Incidencias

No se detectaron defectos en el alcance revisado. Una observación para decisión del equipo, sin cambios en el código:

- **Tamaño del PDF comercial.** RF-44 y US-016 no fijan un tamaño máximo (el límite de 100 MB de RF-059 es para documentos de proyecto). La aplicación no configura un límite propio, así que rige el de la solicitud de ASP.NET Core (unos 28,6 MB por defecto). No se agregó una validación de tamaño para no inventar una regla; si EOP necesita propuestas más grandes, hay que definir el límite en los requerimientos.

## 6. Pruebas contra Azure real y comprobaciones pendientes

Contra el Azure Blob Storage real ya se registraron la carga ([S4-T14](s4-t14-prueba-manual-almacenamiento-privado.md)) y la sustitución con su vigencia ([S4-T15](s4-t15-prueba-manual-sustitucion-vigencia.md)). En esta tarea **no** se usó Azure real: requiere la credencial del integrante y habilitar temporalmente la IP del equipo en el firewall de la cuenta. Quedan pendientes, con intervención humana:

1. **Consulta y descarga del PDF desde Azure real** (Registrar envío → Consultar PDF / Descargar PDF): nunca se ejecutó contra el almacenamiento real; comprobar que el archivo descargado coincide con el cargado.
2. **Falla real de Azure** (sin red o sin permiso) al cargar y al consultar: solo está cubierta con almacenamiento simulado.
3. **Recorrido en navegador con inicio de sesión real de Entra ID**: generar y abrir el Excel en Microsoft Excel para revisar su presentación, y cargar, sustituir, previsualizar y descargar el PDF.
4. **Validación del formato de la planilla con EOP** (RF-37): sigue pendiente; esta tarea no la acredita.

## 7. Resultados

Compilación de la solución en Release sin errores. Ejecución local con SQL Server LocalDB:

| Ejecución local | Total | Aprobadas | Fallidas | Omitidas |
|---|---:|---:|---:|---:|
| Pruebas de Excel y PDF de `ConfirmarDatosSqlServerTests` (19 nuevas y 14 existentes) | 33 | 33 | 0 | 0 |
| Suite completa (Release) | 2801 | 2799 | 0 | 2 |

Las dos omisiones corresponden a las pruebas contra la API real de datosUruguay, que requieren habilitarse expresamente.

El resultado de la integración continua figura en los [checks del PR #165](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/165/checks); antes de integrar, el del último commit debe estar aprobado.

## 8. Conclusión

Los criterios de aceptación de US-014 y US-016 que corresponden a funcionalidades implementadas tienen cobertura automatizada, con almacenamiento simulado para Azure. Quedan pendientes las comprobaciones manuales de la sección 6 y los escenarios que dependen de S4-T22 y US-032. Para el cierre del Sprint 4, incorporar la referencia a este informe en la evidencia y matriz de trazabilidad centrales de `docs/testing/`.
