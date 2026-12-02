# S3-T30 [QA] — Probar el resumen y la confirmación de datos

- **Sprint:** 3 — Elaboración económica de presupuestos
- **Requerimientos:** US-013 · RF-20, RF-29, RF-30, RF-31, RF-44 y RF-73; RNF-4, RNF-10, RNF-14, RNF-19 y RNF-20
- **Base probada:** commit `23fccf9` de la rama (integra `main` en `5491b4d`, que incluye S3-T22)
- **Rama:** `feat/S3-T30-qa-resumen-confirmacion` · [PR #121](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/121)
- **Fecha:** 02/12/2026

## 1. Resultado

No se encontraron defectos funcionales en los escenarios comprobados. **No se modificó código de producción:**
la tarea agrega pruebas automatizadas y este registro.

| Tipo de comprobación | Origen del resultado | Resultado |
|---|---|---|
| Pruebas automatizadas | Ejecutadas con `dotnet test` y en la integración continua (sección 3) | 2069 pruebas: 2067 correctas, 0 fallidas, 2 omitidas |
| Pruebas manuales | Realizadas e informadas por Sebastián Gonzalez, integrante del equipo (sección 5) | 8 aprobadas |

Quedan una corrección visual en la pantalla de Elaboración, que se trata por separado (sección 6), y los puntos
pendientes de las secciones 7 y 8.

## 2. Criterios de aceptación de US-013

«Existente» = prueba de S3-T21, S3-T22 o S3-T23. «Nueva» = agregada en S3-T30. «Manual» = prueba informada de la
sección 5.

| # | Escenario | Estado | Evidencia automatizada | Evidencia manual informada |
|---|---|---|---|---|
| 1 | Consultar resumen | Cumple | Existentes: `Resumen_MuestraConceptosSubtotalesMargenTotalesYCotizacion`, `Resumen_ConservaLosValoresHistoricosAunqueCambieElCatalogo`, `Resumen_NoModificaElPresupuestoNiElCatalogo`. Nueva: `ElResumenSeActualizaAlModificarYVuelveALoGuardadoAlDescartar` | M1, M3, M4, M6, M7 |
| 2 | Volver a editar sin cambiar el estado | Cumple | Existente: `Resumen_VolverAEditar_ConservaCambiosPendientesYEstado` (S3-T22, con cambios pendientes). Nueva: `VolverAEditarSinCambiosPendientes_MuestraLoGuardadoSinCambiarEstadoNiDatos` | No informada |
| 3 | Confirmar sin cambiar el catálogo | Cumple | Existente: `SinCambiosPendientes_GuardaLosValoresHistoricosYPasaADocumentos`. Nuevas: `VolverAConfirmarConUnaCotizacionNueva_ReemplazaLosValoresConfirmados`, `ConLosDatosConfirmados_ElResumenOfreceVerDocumentosYMuestraLosValoresConfirmados` | M2, M5 (la falta de cambios en el catálogo no se informó como comprobación manual) |
| 4 | Presupuesto sin datos válidos: se informa y no hay cambios parciales | Cumple | Existentes: `SinConceptos_NoConfirma`, `ConUnConceptoIncompleto_NoConfirma`, `SiFallaElUltimoPaso_NoQuedaNadaAMediasYSePuedeReintentar`. Nueva: `ConCambiosPendientesYUnConceptoIncompleto_NoGuardaNadaYConservaElBorrador` | No informada |
| 5 | PDF comercial desactualizado | **No verificable todavía** (depende de US-016) | Existente: `GuardarCambiosDespuesDeConfirmar_LaMarcaDesactualizadaHastaVolverAConfirmar`, que cubre solo la marca de confirmación desactualizada, no el PDF | No corresponde |
| 6 | Conservar totales y cotización al confirmar | Cumple | Existente: `UnaCotizacionPosterior_NoCambiaLosValoresConfirmados`. Nuevas: `CotizacionConDecimales_SeConfirmaSinRedondearYLosTotalesQuedanEnDosDecimales`, `VolverAConfirmarConUnaCotizacionNueva_ReemplazaLosValoresConfirmados`, `ConConceptosEnUnaSolaMoneda_ConfirmaAmbosTotalesConvertidos` | M6, M7, M8 |
| 7 | Confirmar sin cotización válida | Cumple | Existente: `SinCotizacionValida_NoConfirmaPeroElBorradorSePuedeGuardar`. Nueva: `ConConceptosSoloEnPesos_SinCotizacionValida_NoConfirma` | No informada |

### Permisos y requerimientos no funcionales

| Requisito | Verificación |
|---|---|
| RF-73 / RNF-4 | Automatizada. Existentes: `SinPermisoOEnEstadoNoEditable_RechazaElEnvioDirecto`, `SiElUsuarioFueInactivadoConElResumenAbierto_NoConfirma`. Nueva: `OperadorResponsableEnEstadoNoEditable_ConsultaElResumenPeroNoConfirma` (Rechazado y Vencido) |
| RNF-10 | Automatizada. El servidor calcula los importes aunque el formulario envíe otros, y rechaza pedidos sin token antifalsificación (`SinTokenAntifalsificacion_SeRechaza`) |
| RNF-14 | Manual informada: M1 a M4 |
| RNF-20 | Manual informada: M5 |
| RNF-19 | Automatizada: `Resumen_MuestraConceptosSubtotalesMargenTotalesYCotizacion` comprueba las etapas del resumen. No se informó una comprobación manual específica |

## 3. Resultados automatizados

Las pruebas con base de datos usan SQL Server LocalDB con bases descartables propias, y datosUruguay simulado.

| Ejecución sobre `23fccf9` | Compilación | Total | Correctas | Fallidas | Omitidas |
|---|---|---:|---:|---:|---:|
| Local, Release (`--no-incremental`), 02/12/2026 | 0 errores, 12 advertencias | 2069 | 2067 | 0 | 2 |
| [Integración continua del PR #121](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/46916787765), 02/12/2026 | Correcta | 2069 | 2067 | 0 | 2 |

Resultados por clase en la ejecución local (informe TRX, que no se versiona):

| Clase | Casos | Correctos |
|---|---:|---:|
| `ConfirmarDatosSqlServerTests` (incluye los 10 casos de integración de S3-T30) | 37 | 37 |
| `ConfirmarDatosPresupuestoTests` (incluye los 3 casos unitarios de S3-T30) | 37 | 37 |
| `ResumenPresupuestoSqlServerTests` | 20 | 20 |
| `CalcularTotalesPresupuestoTests` | 9 | 9 |

Las 12 advertencias de compilación (10 `CS8629` y 2 `xUnit2031`) están en archivos que S3-T30 no modifica.

**Omitidas:** `ObtieneLaCotizacionVigenteDelBcu` y `ObtieneLaCotizacionHistoricaDeUnFinDeSemanaConocido`, de
`DatosUruguayRealTests`. Consultan el servicio externo real y se habilitan aparte. **No se consideran aprobadas**,
tampoco por la comprobación manual M6, que es una observación distinta.

El total coincide con lo esperado: 2053 (S3-T23) + 3 (S3-T22) + 13 (S3-T30).

## 4. Pruebas nuevas de S3-T30

9 métodos, 13 casos, todos correctos.

Integración, en `ConfirmarDatosSqlServerTests.QaResumenConfirmacion.cs`:

| Prueba | Casos | Qué comprueba |
|---|---:|---|
| `CotizacionConDecimales_SeConfirmaSinRedondearYLosTotalesQuedanEnDosDecimales` | 1 | La cotización de tres decimales se guarda sin redondear y los totales quedan a dos |
| `VolverAConfirmarConUnaCotizacionNueva_ReemplazaLosValoresConfirmados` | 1 | Una nueva confirmación reemplaza los valores anteriores sin tocar el catálogo |
| `ConCambiosPendientesYUnConceptoIncompleto_NoGuardaNadaYConservaElBorrador` | 1 | No hay guardado parcial |
| `VolverAEditarSinCambiosPendientes_MuestraLoGuardadoSinCambiarEstadoNiDatos` | 3 | Los tres estados editables |
| `ElResumenSeActualizaAlModificarYVuelveALoGuardadoAlDescartar` | 1 | El resumen sigue a la edición y al descarte |
| `ConLosDatosConfirmados_ElResumenOfreceVerDocumentosYMuestraLosValoresConfirmados` | 1 | Continuidad hacia Documentos |
| `OperadorResponsableEnEstadoNoEditable_ConsultaElResumenPeroNoConfirma` | 2 | Consulta permitida y confirmación rechazada |

Unitarias, en `ConfirmarDatosPresupuestoTests.cs`:

| Prueba | Casos | Qué comprueba |
|---|---:|---|
| `ConConceptosEnUnaSolaMoneda_ConfirmaAmbosTotalesConvertidos` | 2 | Se confirman los dos totales aunque haya una sola moneda |
| `ConConceptosSoloEnPesos_SinCotizacionValida_NoConfirma` | 1 | Sin cotización válida no se confirma |

## 5. Pruebas manuales informadas por el equipo

Sebastián Gonzalez realizó estas comprobaciones personalmente e informó sus resultados el 02/12/2026. **No son
pruebas automatizadas** y el asistente que redactó este registro no las presenció ni las repitió.

| # | Prueba | Resultado esperado | Resultado informado |
|---|---|---|---|
| M1 | Ver el resumen en un celular | Se puede consultar; la tabla se desplaza horizontalmente | **Aprobada** |
| M2 | Ver Documentos en un celular | Muestra los valores confirmados, la información de cotización y consolidación y las opciones de navegación | **Aprobada** |
| M3 | Visualización en tablet | La pantalla se adapta | **Aprobada** |
| M4 | Visualización en computadora | La pantalla se adapta | **Aprobada** |
| M5 | Presionar «Confirmar datos y continuar» | Aparece el indicador de carga | **Aprobada** |
| M6 | Obtener una cotización real | Se muestra la cotización con su fecha de publicación | **Aprobada** |
| M7 | Cálculos y conversiones | Los totales en pesos y dólares corresponden a los subtotales y la cotización | **Aprobada** |
| M8 | Confirmar, volver al listado, actualizar y consultar de nuevo el presupuesto | Los valores confirmados permanecen iguales | **Aprobada** |

### Datos utilizados

| Dato | Valor |
|---|---|
| Presupuesto | `PRES-20261125-INSTALACION ELECTRICA-0001` |
| Proyecto | Instalacion Electrica |
| Subtotal en pesos | UYU 225 |
| Subtotal en dólares | USD 162,50 |
| Cotización mostrada | 40,914 UYU/USD |
| Fecha de publicación de la cotización | 01/12/2026 |
| Margen | Sin margen registrado |
| Total obtenido en pesos | UYU 6.873,53 |
| Total obtenido en dólares | USD 168,00 |
| Después de volver a consultar | Los valores confirmados permanecieron iguales |

Comprobación aritmética hecha al redactar el registro, a partir de los datos informados: 225 + 162,50 × 40,914 =
6873,525, que redondea a UYU 6.873,53; y 162,50 + 225 / 40,914 = 167,999…, que redondea a USD 168,00. Coincide con
lo obtenido.

### Alcance de la evidencia manual

- No se adjuntaron capturas.
- No se informaron los modelos de los dispositivos, tamaños de pantalla, navegadores, entorno de ejecución ni rol
  del usuario, ni si se probó en dispositivos físicos o simulados en todos los casos.
- M3 y M4 se informaron como visualización general, sin detallar cada pantalla.
- No se informaron comprobaciones manuales de los rechazos (permisos, estados no editables, datos incompletos o
  falta de cotización); esos escenarios se respaldan solo con pruebas automatizadas.

## 6. Observación visual: columna de acciones en Elaboración

Detectada durante las pruebas manuales. Es una **corrección visual independiente**: no pertenece a la pantalla de
resumen ni de confirmación, no cambia el resultado de las pruebas anteriores y **no se corrige en esta rama**.

- **Pantalla:** etapa 1, Elaboración del presupuesto, tabla de conceptos.
- **Obtenido:** en celulares y tablets, al desplazar la tabla horizontalmente, la columna de acciones («Cambiar
  material») queda fija y ocupa una parte excesiva del espacio disponible.
- **Solución deseada:** en celulares y tablets la columna se desplaza junto con las demás; en computadora se mantiene
  el comportamiento actual; todas las acciones siguen disponibles; sin cambios en la lógica ni en las reglas del
  presupuesto.
- **Estado:** pendiente. El registro para su corrección está en el
  [punto 7 de las consideraciones del sprint](consideraciones-documentacion.md).
- **Antecedente relacionado:** la observación 4 de [S3-T27](s3-t27-qa-guardado-edicion.md) señaló que a 1366×900 la
  columna fija tapa parte de «Precio / Valor» y «Subtotal». Es un caso de escritorio, que esta corrección no cambia.

## 7. Dependencias y discrepancias pendientes

- **RF-44 / US-016:** todavía no existe el PDF comercial. El escenario «PDF comercial desactualizado» de US-013 no se
  puede probar de punta a punta hasta US-016.
- **Criterio de vigencia del PDF:** RF-44 habla de datos «modificados» y RF-31 de datos «modificados y confirmados».
  US-016 deberá precisarlo.
- **Dependencia circular:** US-013 y US-016 se declaran dependencia una de la otra.
- **Guardado sin cotización:** sigue pendiente la diferencia entre RF-29 y `AGENTS.md`
  ([decisiones del Sprint 3](decisiones-tecnicas-y-dependencias.md), 4.4). El comportamiento actual sigue RF-29.
- **Precisiones de S3-T23:** las decisiones del [punto 6 de las consideraciones](consideraciones-documentacion.md)
  siguen pendientes de incorporarse a los requerimientos y al anteproyecto según corresponda.

## 8. Limitaciones y verificaciones pendientes

- Las 2 pruebas automatizadas contra el servicio real de datosUruguay no se ejecutaron.
- No se informó una prueba con inicio de sesión real de Microsoft Entra ID; las automatizadas usan una identidad
  simulada.
- La planilla Excel (US-014) y la carga del PDF comercial (US-016) no están implementadas en Documentos.
