@'
# S5-T25 — Pruebas de carga y consulta documental

**Fecha:** 24/12/2026

**Base revisada:** main en c3052da.

## Alcance

Verificación de la carga y consulta de documentos del proyecto, conforme a RF-59, RF-60, US-033 y US-034.

## Resultados

| Verificación | Resultado |
|---|---|
| Carga de los 17 formatos admitidos | Correcto |
| Rechazo de formatos no admitidos | Correcto |
| Límite de 100 MB | Correcto |
| Selección obligatoria de tipo documental | Correcto |
| Búsqueda por nombre | Correcto |
| Filtros por tipo y fecha de subida | Correcto |
| Combinación de búsqueda y filtros | Correcto |
| Vista previa de PDF, JPG, JPEG y PNG | Correcto |
| Restricción de vista previa para otros formatos | Correcto |
| Descarga del contenido original | Correcto |
| Asociación exclusiva al proyecto | Correcto |
| Control de permisos del servidor | Correcto |
| Protección de referencias privadas | Correcto |

## Pruebas automatizadas

Se incorporaron 18 pruebas de integración en CargaDocumentosTests.cs:

- 17 casos de carga, consulta y descarga de los formatos admitidos.
- 1 caso de búsqueda y filtros combinados sobre documentos cargados.
- Comprobación de la conservación del contenido original.
- Validación de las restricciones de vista previa.

Resultado de la ejecución general:

- 3559 pruebas totales.
- 3557 pruebas aprobadas.
- 0 pruebas fallidas.
- 2 pruebas omitidas.
- Compilación correcta.

## Consideraciones pendientes

Las pruebas de almacenamiento se realizaron mediante Azure Blob Storage simulado. Se verificó el transporte de los archivos, no la estructura interna de todos los formatos.

Queda pendiente la comprobación manual con Azure Blob Storage real y la validación con EOP de la lista definitiva de tipos documentales.

## Conclusión

Las verificaciones automatizadas de carga y consulta documental fueron satisfactorias. No fue necesario modificar el código de producción.
'@ | Set-Content -Encoding utf8 docs/sprints/sprint-5/s5-t25-pruebas-carga-consulta-documental.md