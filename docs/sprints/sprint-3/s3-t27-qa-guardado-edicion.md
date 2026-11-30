# S3-T27 [QA] — Probar guardado y edición

- **Sprint:** 3
- **Requerimientos:** US-003, RF-005, RF-073; RNF-001, RNF-004, RNF-010, RNF-012, RNF-014, RNF-019 y RNF-020
- **Base probada:** `main` en `89c5a11` (incluye S3-T14, S3-T15 y S3-T16)
- **Rama:** `feat/S3-T27-qa-guardado-edicion`
- **Fecha:** 30/11/2026

## 1. Resultado

**La tarea todavía no está completa:** queda pendiente la validación en un celular real (prueba M2, sección 7),
que depende de contar con una versión desplegada en Azure. De los 19 criterios de aceptación de US-003:

| Estado | Cantidad | Criterios |
|---|---|---|
| Cumple | 18 | 1 a 18 |
| No cumple | 0 | — |
| Verificado en parte | 1 | 19 (advertencia nativa del navegador): verificado en escritorio, falta en celular |

La primera ronda de pruebas encontró dos defectos que hacían fallar los criterios 13 y 16. Se informaron, se
autorizó corregirlos y quedaron corregidos en esta misma rama (sección 4). No se cambió ninguna regla de negocio.

El 30/11/2026 el equipo informó que las pruebas manuales M1 y M3 dieron el resultado esperado.

## 2. Compilación y pruebas ejecutadas

Pruebas automatizadas en Windows 11, con SQL Server LocalDB (bases descartables creadas y eliminadas por cada
prueba) y Microsoft Edge manejado con Playwright. No se usaron datos reales ni la base `EopGestionDev`.

- **Compilación** (`dotnet build EOP.Gestion.slnx --configuration Release`): 0 errores y 12 advertencias que no
  provienen de los cambios de S3-T27.
- **Suite general** (Release, con las dos correcciones):

| Grupo | Total | Aprobadas | Fallidas | No ejecutadas |
|---|---|---|---|---|
| Pruebas anteriores | 1891 | 1889 | 0 | 2 |
| Unitarias nuevas | 3 | 3 | 0 | 0 |
| Integración nuevas | 15 | 15 | 0 | 0 |
| En navegador nuevas (extremo a extremo) | 26 | 26 | 0 | 0 |
| **Total** | **1935** | **1933** | **0** | **2** |

Las 79 pruebas de `GuardarBorradorSqlServerTests` y `GestionCambiosPendientes*`, entre las que están las que usan
las pestañas simuladas que se modificaron (sección 5), se repitieron tres veces más, siempre aprobadas.

**No ejecutadas:** las dos pruebas de `DatosUruguayRealTests`, que consultan el servicio externo real y se
habilitan aparte. No son parte de esta tarea y **no se consideran aprobadas**.

Una prueba unitaria anterior, `GuardarTodo_ConErrorInesperado_PropagaLaExcepcionYConservaLosCambios`, se reemplazó
porque describía el comportamiento defectuoso (S3-T27-02). En su lugar quedan las tres unitarias nuevas, que
siguen comprobando que los cambios se conservan.

### Compatibilidad con la integración continua

Verificada con la
[ejecución del PR 115](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/46481180991)
del 30/11/2026 sobre el commit `372d0b2`, en `ubuntu-24.04` (Linux):

| Total | Aprobadas | Fallidas | No ejecutadas | Pruebas en navegador |
|---|---|---|---|---|
| 1935 | 1933 | 0 | 2 (`DatosUruguayRealTests`) | 26 aprobadas, ninguna omitida |

- No hizo falta modificar `ci.yml` ni agregar secretos. El paquete de Playwright trae su controlador, las pruebas
  usan un navegador ya instalado en la máquina (buscan Edge, Chrome y Chromium, en ese orden) sin descargar
  ninguno, y generan su propio certificado HTTPS. El registro no indica qué navegador se usó en Linux.
- La ejecución de las pruebas completas tardó unos 4 minutos y medio.
- **Riesgo:** si la máquina dejara de tener un navegador compatible, las pruebas en navegador quedarían omitidas y
  el workflow actual terminaría igualmente en verde. El control de omisiones propuesto en el
  [PR 105](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/105) (S3-T01) haría fallar ese caso,
  porque solo permite omitir `DatosUruguayRealTests`. Ese PR no está integrado y no se ejecutó junto con estas
  pruebas.

## 3. Cobertura de los criterios de aceptación de US-003

«Previa» indica una prueba que ya existía; «nueva», una de S3-T27. Los números entre corchetes son capturas de la
carpeta [evidencias-s3-t27](evidencias-s3-t27/).

| # | Criterio | Estado | Evidencia |
|---|---|---|---|
| 1 | Operador no Responsable sin acceso de edición | Cumple | Previas: `UsuarioNoResponsable_RespetaLosPermisosDelRol`, `OperadorNoResponsable_NoVeIndicadorNiDescarteYNoPuedeGuardar`. Nuevas: `CambioDePermisosConElPresupuestoAbierto_NoPermiteGuardar`, `SinPermisoDeEdicion_ElPresupuestoSoloSePuedeConsultar` [08] |
| 2 | Operador Responsable guarda sin alterar el catálogo | Cumple | Previa: `GuardarBorrador_PersisteTodoYSeRecuperaAlVolverPosteriormente` (compara el catálogo antes y después). Nueva: `GuardarBorrador_ConservaElEstadoYLosValoresHistoricosAunqueCambieElCatalogo` |
| 3 | Guardar y mantener el estado actual | Cumple | Previa: `GuardarBorrador_NoCreaOtroPresupuestoNiAlteraCodigoResponsableNiEstado` (los tres estados editables). Nuevas: `EditarUnBorradorGuardado_ElCambioDeProveedorRecienSePersisteAlGuardar`, `EstadoNoEditable_RechazaAgregarYGuardarYQuedaSoloEnConsulta` (cinco estados) [01, 02] |
| 4 | Salir y volver: datos, precios y monedas históricos | Cumple | Previa: `GuardarBorradorNuevamente_TrasCambiosEnElCatalogo_ConservaValoresHistoricosDeFilasNoModificadas`. Nueva: `GuardarBorrador_ConservaElEstado...` (cambia nombre, precio y moneda del catálogo) |
| 5 | Navegar a otra sección sin decidir ni guardar | Cumple | Previa: `NavegarPorOtrosModulosYRegistrarUnMaterial_ConservaLosCambiosSinGuardarlosEnLaBase`. Nueva: `NavegarPorOtrasSecciones_NoPideDecidirYAlVolverRecuperaLosCambios` |
| 6 | Recuperar los cambios al volver | Cumple | Las mismas dos pruebas |
| 7 | Varios presupuestos en elaboración | Cumple | Previas: `VariosPresupuestos_ConservanCadaUnoSuAvanceSinMezclarse`, `DosPestanasEditandoDistintosPresupuestosDeLaMismaSesionEnParalelo_ConservanAmbosBorradores`. Nueva: `CadaPresupuestoYCadaUsuario_ConservanSuPropioAvance` |
| 8 | Aislamiento entre usuarios | Cumple | Previa: `OtroUsuario_NoVeNiRecuperaLosCambiosTemporalesAjenosNiSiquieraEnElMismoNavegador`. Nueva: `CadaPresupuestoYCadaUsuario_...` |
| 9 | Indicador de cambios sin guardar | Cumple | Previa: `Indicador_DesapareceTrasGuardarYSeMantieneSiElGuardadoFalla`. Nuevas: `GuardarBorrador_ConservaElEstado...` (texto exacto), `Descartar_...` [01] |
| 10 | Falla del guardado | Cumple | Previas: `AnteErrorInesperadoAlGuardar_InformaYConservaCambiosPendientesParaReintentar`, `ErrorEnPersistenciaDeUnConcepto_RevierteTodaLaTransaccionSinCambiosParciales`. Nueva: `FalloAlGuardar_InformaConservaLosCambiosYPermiteReintentar` [04] |
| 11 | Descartar cambios | Cumple | Previa: `Descartar_EliminaSoloLosCambiosDeEsePresupuestoYConservaLoGuardado`. Nueva: `Descartar_CancelarConservaLosCambiosYConfirmarEliminaSoloLosDeEsePresupuesto` [03] |
| 12 | Cancelar el descarte | Cumple | Nueva: `Descartar_CancelarConserva...` (botón Cancelar, cruz y tecla Escape) |
| 13 | Cambios temporales no disponibles | Cumple (corregido) | Al guardar o seguir editando: previas `PerdidaDelBorradorAlGuardarOAlContinuarEditando_RechazaRecuperaUltimoGuardadoEInforma` y nueva `SesionTemporalPerdida_AlGuardarInformaYMuestraElUltimoGuardado` [06]. Al volver o recargar: nuevas `SesionTemporalPerdida_AlVolverAlPresupuestoInforma` [07] y `PerdidaDeSesion_*` (una sola vez, sin avisos falsos, solo al mismo usuario) |
| 14 | Conflicto entre pestañas | Cumple | Previas: `PantallaDesactualizadaDespuesDeGuardarEnOtraPestana_EsRechazadaConMensajeDeOtraPestana`, `PestanaAntiguaConVersion1_...`, `Descartar_DesdeUnaPestanaDesactualizada_NoBorraLosCambiosQueEsaPestanaNoVio`. Nueva: `PestanaDesactualizada_NoPuedeGuardarDescartarNiModificar` [05] |
| 15 | Advertencia al cerrar sesión | Cumple | Previa: `CerrarSesion_SinDecisionYConPendientes_NoCierraYMuestraLaPantallaDeDecision`. Nuevas: `CerrarSesion_ListaLosPresupuestosYContinuarEditandoNoCambiaNada`, `CerrarSesion_SinElScriptDeAdvertencia_ElServidorPideLaDecision` [11, 10-celular] |
| 16 | Cerrar sesión guardando | Cumple (corregido) | Nuevas: `CerrarSesion_SiUnGuardadoFalla_SigueIniciadaEInformaCadaPresupuesto`, `CerrarSesion_TrasUnErrorAlGuardar_PermiteReintentarYCerrar`, `CerrarSesion_ConErrorDeBaseEnUno_InformaCadaPresupuestoYGuardaElOtro` (falla el primero o el segundo) y `GuardarTodo_ConErrorInesperadoEnUno_InformaCadaPresupuestoYGuardaLosDemas` [12]. Con Entra ID real: manual M3 |
| 17 | Cerrar sesión descartando | Cumple | Previa: `CerrarSesion_Descartando_NoModificaLoGuardadoYNoDejaCambiosParaElProximoIngreso`. Nueva: `CerrarSesion_Descartando_ExigeConfirmarYConservaLoGuardado`. Con Entra ID real: manual M3 |
| 18 | Continuar editando | Cumple | Nuevas: `CerrarSesion_ListaLosPresupuestos...` (botón, cruz y enlace al presupuesto), `CerrarSesion_SinElScriptDeAdvertencia_...` |
| 19 | Cerrar o recargar el navegador | En parte | Nuevas en Edge: `CerrarRecargarOSalirConCambios_PideLaAdvertenciaNativaSinGuardarNiDescartar` (recarga, enlace externo y cierre de pestaña) y `SinCambiosPendientes_RecargarNoPideAdvertencia`. Cierre completo en escritorio: manual M1. **Pendiente: celular real (M2)** |

### Requerimientos no funcionales

| RNF | Verificación |
|---|---|
| RNF-001 | Descarte individual y al cerrar sesión: piden confirmación, nombran lo afectado y permiten cancelar |
| RNF-004 | Estados no editables, pérdida de responsabilidad, cambio de rol y usuario inactivo se rechazan en el servidor con la pantalla ya abierta |
| RNF-010 | Pantallas desactualizadas y pedidos sin token antifalsificación se rechazan en el servidor |
| RNF-012 | Los errores inesperados al guardar en el cierre de sesión se registran con su tipo y el id de solicitud, sin datos personales (revisado en el código; no hay una prueba que lea el registro) |
| RNF-014 | Edición, guardado y advertencia de cierre a 375×812 y 768×1024, sin desplazamiento horizontal de la página [09, 10] (tamaño de ventana en Edge de escritorio, no dispositivos reales) |
| RNF-019 | La pantalla marca «Elaboración» como etapa actual en celular y tableta |
| RNF-020 | Guardar, descartar y guardar al cerrar sesión muestran el indicador, bloquean el botón y envían un solo pedido |

## 4. Defectos encontrados y corregidos

### S3-T27-01 — No se informaba la pérdida de los cambios temporales al volver o recargar

- **Criterio afectado:** 13.
- **Pasos:** agregar un concepto sin guardar; perder la sesión temporal (expiración, reinicio o publicación);
  volver al presupuesto desde el listado o recargar la pantalla.
- **Esperado:** informar que no se pudieron recuperar los cambios y mostrar el último guardado.
- **Obtenido antes de corregir:** se mostraba el último guardado sin ningún aviso.
- **Causa:** `ConceptosPresupuestoController.Index` solo comprobaba la pérdida si recibía
  `esperabaCambiosPendientes=true`. Ni el enlace del listado ni la recarga lo envían, y al perderse la sesión el
  servidor no conservaba ningún rastro de que había cambios.
- **Corrección:** al guardar un cambio temporal, el almacén deja además una marca fuera de la sesión: una cookie
  `.EOP.Pendiente.{usuario}.{presupuesto}` con valor `1`, `HttpOnly`, `Secure` y `SameSite=Lax`, sin datos del
  presupuesto. Se quita al guardar, al descartar o después de avisar. `Index` la consulta además del parámetro.
- **Decisión registrada:** [DT-13](../../arquitectura/decisiones-tecnicas.md).
- **Estado:** corregido [07].

### S3-T27-02 — Un error inesperado al «Guardar y cerrar sesión» no informaba cada presupuesto

- **Criterio afectado:** 16 (y decisión 1 de §2.8 del
  [registro de cambios](consideraciones-documentacion-sprint-3.md)).
- **Pasos:** dejar cambios en dos presupuestos; provocar un error de base de datos al guardar uno; elegir
  «Guardar y cerrar sesión».
- **Esperado:** sesión abierta e informe del resultado de cada presupuesto.
- **Obtenido antes de corregir:** la sesión seguía abierta y no se perdían datos, pero solo aparecía un error
  general y los presupuestos posteriores no se intentaban guardar.
- **Causa:** `GuardarTodoAsync` no controlaba las excepciones de cada presupuesto, así que la primera cortaba el
  recorrido y se descartaban los resultados ya obtenidos.
- **Corrección:**
  1. Cada guardado se controla por separado: se agrega su resultado fallido y se sigue con los demás. La
     cancelación de la solicitud se sigue propagando.
  2. El controlador registra el tipo de cada error (RNF-012).
  3. El repositorio limpia el seguimiento de EF Core antes de guardar, para que las filas que fallaron no se
     arrastren al presupuesto siguiente. Sin esta línea, falla la prueba en la que el primero es el que da error.
- **Decisión registrada:** [DT-14](../../arquitectura/decisiones-tecnicas.md).
- **Estado:** corregido [12].

## 5. Archivos nuevos o modificados

Código de producción (en `src`):

| Archivo | Cambio | Defecto |
|---|---|---|
| `Core/Interfaces/Presupuestos/IAlmacenBorradorPresupuesto.cs` | Consultar y quitar la marca | 01 |
| `WebApp/Servicios/AlmacenBorradorPresupuestoEnSesion.cs` | Poner, consultar y quitar la cookie | 01 |
| `WebApp/Controllers/Presupuestos/ConceptosPresupuestoController.cs` | `Index` consulta la marca | 01 |
| `Core/ServiciosDominio/Presupuestos/ControladorEstadoBorrador.cs` | Quita la marca al avisar | 01 |
| `Core/CasosDeUso/Presupuestos/GuardarBorradorPresupuesto.cs` | Quita la marca al avisar | 01 |
| `Core/CasosDeUso/Presupuestos/ResolverCambiosPendientesAlCerrarSesion.cs` | Resultado por presupuesto ante errores | 02 |
| `Core/DTOs/Presupuestos/CambiosPendientesDto.cs` | Lleva los tipos de error a la capa web | 02 |
| `WebApp/Controllers/CuentaController.cs` | Registra los errores | 02 |
| `Infrastructure/.../Presupuestos/RepositorioConceptosPresupuesto.cs` | Limpia el seguimiento de EF Core | 02 |

Pruebas (en `tests/EOP.Gestion.Tests`):

| Archivo | Cambio |
|---|---|
| `Integracion/RestriccionesDeEdicionBorradorSqlServerTests.cs` | Nuevo. 8 casos: estados no editables y cambios de permisos con la pantalla abierta |
| `Integracion/GestionCambiosPendientesSqlServerTests.cs` | 7 casos nuevos para las dos correcciones |
| `Unitarias/GestionCambiosPendientesTests.cs` | Reemplaza un caso por tres (errores y cancelación) |
| `EndToEnd/AplicacionEnNavegador.cs` | Nuevo. Levanta la aplicación real por HTTPS en un puerto local y la maneja con Playwright |
| `EndToEnd/GuardadoYEdicionNavegadorTests.cs` | Nuevo. 13 casos: guardado, edición, navegación, aislamiento, descarte, fallos, pestañas, permisos y pantallas chicas |
| `EndToEnd/GuardadoYEdicionNavegadorTests.Salida.cs` | Nuevo. 13 casos: cierre de sesión, advertencia nativa, datos sin agregar y RNF-020 |
| `Compartido/AlmacenBorradorEnMemoria.cs` | Implementa la marca |
| `Compartido/FabricaConEntraSimulado.cs` | Las pestañas clonadas ahora comparten las cookies, como en un navegador real; cada una conserva sus propios mensajes de resultado |
| `Compartido/ProveedorEntraSimulado.cs` | Permite indicar la dirección de la aplicación (por defecto, la de antes) |
| `EOP.Gestion.Tests.csproj` | Referencia a `Microsoft.Playwright` 1.65.1 (paquete de unos 239 MB) |

Documentación (en `docs`): este informe y sus capturas, DT-13 y DT-14 en
[decisiones técnicas](../../arquitectura/decisiones-tecnicas.md), y la actualización de §2.7 del
[registro de cambios](consideraciones-documentacion-sprint-3.md).

El cambio en las pestañas clonadas fue necesario porque antes cada una recibía una **copia** de las cookies: no se
enteraba de que la otra había quitado la marca y dos pruebas anteriores recibían un mensaje que un navegador real no
mostraría. Las comprobaciones de esas pruebas no se modificaron.

En las pruebas de navegador se sustituyen Microsoft Entra ID, datosUruguay y la base (SQL Server de prueba), y el
navegador no puede salir de la aplicación local. Usan el Edge o Chrome instalado, sin descargar navegadores; si no
hay SQL Server o navegador figuran como omitidas.

Para ejecutar solo las pruebas en navegador:

```powershell
dotnet test EOP.Gestion.slnx --configuration Release --filter "FullyQualifiedName~EndToEnd"
```

Para generar además las capturas, definir antes la carpeta de destino:

```powershell
$env:EOP_EVIDENCIAS_DIR = "$PWD\TestResults\evidencias-s3-t27"
```

## 6. Observaciones y limitaciones

Para decidir en el equipo:

1. La marca de cambios pendientes dura **7 días** y sobrevive al cierre del navegador. Es una decisión técnica
   tomada en esta corrección, registrada en [DT-13](../../arquitectura/decisiones-tecnicas.md).
2. El [registro del cambio aprobado](consideraciones-documentacion-sprint-3.md) (§2.7) se actualizó: la advertencia
   de pérdida ahora también aparece al volver y al recargar, como pide el criterio de US-003.
3. El botón del aviso de datos sin agregar dice «Salir sin agregarlos»; la decisión 3 de §2.8 dice «Seguir sin
   agregarlos». El bloque `#modalDatosNoEnviados` de `cambios-pendientes.js` no se usa en ninguna vista: el
   comportamiento lo da el paso de confirmación del diálogo «Agregar concepto».
4. A 1366×900, con filas de materiales, la columna fija de acciones tapa parte de «Precio / Valor» y «Subtotal»
   hasta desplazar la tabla [02].
5. Con JavaScript totalmente desactivado no se llega al botón de cerrar sesión (menú desplegable). El control del
   servidor se probó bloqueando solo `cambios-pendientes.js`.

Limitaciones del aviso de pérdida:

- Solo aparece en el mismo navegador donde se hicieron los cambios, dentro de los 7 días y si no se borraron las
  cookies.
- Si además el usuario ya no puede editar ese presupuesto, entra en modo consulta sin el aviso.
- Una pestaña abierta antes de hacer cualquier cambio y usada después de perder la sesión puede empezar un borrador
  nuevo sin avisar. Este caso ya existía.

Limitaciones de las pruebas:

- Las partes de RF-005 sobre relevamiento y observaciones todavía no están implementadas y no se verificaron.
- Las pruebas en navegador usan un motor Chromium (Edge en Windows). Firefox y WebKit no se probaron; se podrían
  automatizar descargando sus motores.
- La pérdida de la sesión temporal se simuló eliminando su cookie, y los errores de guardado con una restricción
  temporal en la base de prueba.

## 7. Pruebas manuales (no automatizadas)

Se usan datos de prueba. En todos los casos hay que comprobar al volver que no se guardó ni descartó nada
automáticamente.

| # | Prueba | Resultado esperado | Por qué es manual | Resultado |
|---|---|---|---|---|
| M1 | Con cambios sin guardar, cerrar la ventana completa y salir del navegador (Edge y Chrome de escritorio) | El navegador pide confirmar la salida | Playwright cierra el navegador sin mostrar la advertencia | **Aprobada** (informada el 30/11/2026) |
| M2 | En un celular real (Android y, si hay, iPhone): recargar y cerrar la pestaña con cambios sin guardar | Anotar si aparece la advertencia; su aparición depende del navegador | Requiere dispositivos físicos | **Pendiente de validación:** necesita una versión desplegada en Azure |
| M3 | Con Microsoft Entra ID real y cambios en dos presupuestos: cerrar sesión eligiendo «Guardar» y repetir eligiendo «Descartar» | La sesión se cierra en EOP y en Microsoft; al ingresar se ve lo guardado | Requiere cuentas reales y MFA | **Aprobada** (informada el 30/11/2026) |

M1 y M3 las realizó el equipo, que informó que ambas funcionan según lo esperado. No se adjuntaron capturas.
