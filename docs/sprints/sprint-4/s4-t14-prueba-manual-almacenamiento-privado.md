# S4-T14 — Prueba manual del almacenamiento privado del PDF comercial

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 4  
**Fecha de la prueba:** 11/12/2026  
**Referencia:** [PR #156](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/156), implementación en el commit [fa46395](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/commit/fa463958303cc500b8b7a3a0e108c5eb9e542a14). Código comprobado en el commit 07fe9d7 (rama `feat/S4-T26-reutilizar-creacion-proyectos`, que ya incluye S4-T14).

Este registro conserva la prueba manual de S4-T14 para incorporarla después a la evidencia y a la matriz de trazabilidad centrales del Sprint 4 (`docs/testing/`). No reemplaza esos documentos.

## 1. Objetivo y alcance

Comprobar contra el Azure Blob Storage real que la carga de la propuesta comercial en PDF (US-016, RF-44) la guarda como archivo privado y asocia su referencia al presupuesto. Hasta esta prueba, S4-T14 solo se había ejercitado con un Azure simulado, porque el equipo no había podido llegar al almacenamiento real desde un equipo de desarrollo.

Trazabilidad: US-016 (escenarios «cargar PDF» y «nomenclatura del PDF final»), RF-44, RNF-5 (documentos privados) y RNF-6 (archivos fuera de la base relacional). RNF-11 en lo relativo a no usar claves ni cadenas de conexión.

## 2. Entorno

- Aplicación ASP.NET Core ejecutada localmente en entorno Development, con base **LocalDB `EopGestionDev`** (no la base de Azure SQL).
- Almacenamiento **real**: cuenta `eopstorage245`, contenedor privado `documentos-eop`, carpeta `propuestas-comerciales/`. Autenticación con la cuenta institucional mediante Microsoft Entra ID (sin claves compartidas). No se determinó si la credencial utilizada fue la sesión de Visual Studio o la de Azure CLI.
- Para que Azure aceptara las solicitudes de ese equipo hubo que agregar temporalmente su IP pública al firewall de la cuenta (ver sección 5). La IP se quitó al terminar; no se registra su valor.
- La verificación posterior en Azure y en SQL se hizo con Azure CLI (solo lectura, con el login del integrante) y `sqlcmd`.

## 3. Comprobaciones previas

| Comprobación | Resultado |
|---|---|
| Pruebas automatizadas de almacenamiento y PDF: `ServicioAlmacenamientoBlobTests`, `ConfiguracionAlmacenamientoTests`, `ValidadorEstructuraPdfTests` y `ConfirmarDatosSqlServerTests` (incluye los casos de PDF), con SQL Server LocalDB real | 123 casos: 123 aprobados, 0 fallidos, 0 omitidos. El almacenamiento va contra un Azure **simulado**, así que no prueban la conexión real. |
| Migración `20261210124101_AgregarPdfComercialPresupuesto` en `EopGestionDev` | Aplicada: la tabla `Presupuestos` tiene `ReferenciaPdfComercial` y `NombrePdfComercial` (`nvarchar(500)`, opcionales); el historial tiene 15 migraciones. Unos minutos antes todavía figuraba pendiente; no la aplicó Claude y no se registró quién lo hizo. |
| Acceso a Azure desde el equipo, antes del cambio de firewall | Una solicitud anónima respondió **403 `AuthorizationFailure`**. La cuenta tiene acceso de red «Deny» y permitía una sola IP, distinta de la del equipo. Es la causa más probable de que la tarea no se hubiera podido probar antes; no se confirmó con quien la implementó. |
| Rol del integrante sobre el contenedor | «Storage Blob Data Contributor» asignado sobre `documentos-eop`. |
| Acceso a Azure después de agregar la IP | La solicitud anónima respondió `PublicAccessNotPermitted` (ruta de prueba, no el PDF subido) y el listado del contenedor con el login del integrante funcionó. |

## 4. Caso ejecutado

| ID | Caso y datos de entrada | Resultado esperado | Resultado observado |
|---|---|---|---|
| T14-M01 | Presupuesto de Id 1 («Instalacion Electrica»), con datos económicos confirmados. Desde Documentos, un integrante del equipo carga un PDF real de 1.406.890 bytes con la aplicación en ejecución local. | El PDF se guarda como archivo privado en Azure con el nombre interno `propuestas-comerciales/<identificador>.pdf`. La base guarda solo la referencia y el nombre comercial «Pres. AAAAMMDD - Nombre del Proyecto.pdf» (RF-44). La pantalla muestra la propuesta almacenada. | **Pantalla:** «Propuesta comercial almacenada» con el nombre «Pres. 20261125 - Instalacion Electrica.pdf» ([captura](evidencias-s4-t14/documentos-propuesta-comercial-almacenada.png)). **Azure:** un blob nuevo `propuestas-comerciales/61a1a285faca453db05b2b68b0899a0b.pdf`, tipo `application/pdf`, 1.406.890 bytes, creado el 11/12/2026 a las 19:59 UTC. **SQL Server (`Presupuestos`, Id 1):** `NombrePdfComercial` = «Pres. 20261125 - Instalacion Electrica.pdf» y `ReferenciaPdfComercial` = `propuestas-comerciales/61a1a285faca453db05b2b68b0899a0b.pdf`. La referencia de SQL coincide con el blob de Azure. |

Resultado: **correcto** para el alcance descrito. Estado sugerido para la evidencia central: *Aprobado — prueba manual informada*.

## 5. Cambio temporal de red (para que se pueda repetir)

Se ejecutó `az storage account network-rule add` con la IP pública del equipo sobre `eopstorage245` (grupo `eop-dev`) y, al terminar la prueba, `network-rule remove` con la misma IP. Se comprobó que el firewall volvió a su estado inicial: acción por defecto «Deny» y una sola IP permitida. Sin una IP permitida, la aplicación recibe `AuthorizationFailure` y muestra «No se pudo guardar el PDF». Si se repite la prueba hay que repetir este paso, porque una IP doméstica puede cambiar. No se modificaron roles ni otra configuración de la cuenta.

## 6. Límites de lo comprobado

- **No se verificó** que el contenido del blob coincida byte a byte con el PDF original; se comprobaron su existencia, tipo y tamaño.
- **No se verificó de forma independiente** que `AAAAMMDD` del nombre coincida con la fecha de creación del presupuesto; el nombre mostrado tiene el formato de RF-44.
- El aviso de éxito posterior a la carga no quedó capturado; la captura muestra el estado final de la pantalla.
- No se probó contra Azure real una falla del almacenamiento (sin red o sin permiso). Ese camino solo está cubierto por las pruebas automatizadas con Azure simulado.
- No se probaron la sustitución del PDF (prevista en S4-T15), la descarga (todavía no existe), los permisos por rol ni la vigencia del PDF desactualizado.
- No se probó el entorno de producción: identidad administrada del App Service, vía de red permitida y autenticación entre tenants siguen pendientes, según [azure-blob-storage.md](../../infraestructura/azure-blob-storage.md), sección 8.
- La prueba se hizo desde un solo equipo de desarrollo.
- El blob y su asociación con el presupuesto de Id 1 de la base local quedaron como datos de prueba; no se borraron.

## 7. Archivos relacionados

- [evidencias-s4-t14/documentos-propuesta-comercial-almacenada.png](evidencias-s4-t14/documentos-propuesta-comercial-almacenada.png): captura de la pantalla Documentos después de la carga.
- [GuardarPdfComercialPresupuesto.cs](../../../src/EOP.Gestion.Core/CasosDeUso/Presupuestos/GuardarPdfComercialPresupuesto.cs): caso de uso.
- [ServicioAlmacenamientoBlob.cs](../../../src/EOP.Gestion.Infrastructure/Almacenamiento/ServicioAlmacenamientoBlob.cs): servicio contra Azure.
- [azure-blob-storage.md](../../infraestructura/azure-blob-storage.md): configuración de la cuenta y de la integración.

Para el cierre del Sprint 4, incorporar la referencia a este registro en la evidencia y matriz de trazabilidad centrales de `docs/testing/`, sin duplicar la documentación.
