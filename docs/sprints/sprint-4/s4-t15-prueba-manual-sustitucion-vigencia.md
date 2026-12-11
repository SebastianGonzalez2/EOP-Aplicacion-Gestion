# S4-T15 — Prueba manual de sustitución y vigencia del PDF comercial

**Sprint:** 4 · **Fecha:** 11/12/2026 · **Referencia:** [PR #158](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/158)

Trazabilidad: US-016 (escenarios «reemplazar», «guardar modificaciones del presupuesto», «confirmar nuevamente con PDF desactualizado» y «cargar PDF actualizado»), RF-44, RNF-5 y RNF-6.

## Entorno

- Aplicación completa (controladores, casos de uso, repositorios) ejecutada desde las pruebas de integración, con SQL Server LocalDB real y **Azure Blob Storage real** (`eopstorage245`, contenedor `documentos-eop`, carpeta `propuestas-comerciales/`), con la credencial de Azure CLI del integrante.
- El inicio de sesión de Microsoft Entra se simuló (la prueba no puede ingresar contraseña ni MFA). El navegador con login real no se ejercitó.
- Se agregó temporalmente la IP del equipo al firewall de la cuenta y se quitó al terminar; el firewall volvió a «Deny» con la única IP original.

## Resultado

| Paso | Resultado observado |
|---|---|
| Confirmar datos y cargar un PDF | Guardado en Azure y asociado. Nombre `Pres. 20261130 - Proyecto Confirmación.pdf`. Vigente. |
| Cargar otro PDF (sustitución) | Referencia nueva, mismo nombre sin sufijos de versión. El blob nuevo existe en Azure. Vigente. |
| Guardar un cambio en los conceptos | El PDF se conserva (misma referencia) y queda **desactualizado**, aunque no se reconfirmó. |
| Confirmar nuevamente los datos | La confirmación queda al día y el PDF **sigue desactualizado**. |
| Cargar un PDF actualizado | Referencia nueva y el PDF vuelve a estar **vigente**. |

Resultado: **correcto** para el alcance descrito.

## Límites

- No se probó la pantalla con el login real de Entra ni en un navegador.
- No se probó contra Azure real una falla del almacenamiento; ese camino está cubierto con Azure simulado.
- Los blobs anteriores no se borran (no hay operación de borrado): quedaron tres archivos de prueba en `propuestas-comerciales/` y datos de prueba en una base `EOP_Pruebas_*` que la prueba elimina.
- La prueba se hizo desde un solo equipo.
