# S3-T29 [QA] — Pruebas de cálculos económicos

**Sprint:** 3 — Elaboración económica de presupuestos

**Requerimientos:** US-012 · RF-27, RF-28, RF-29, RF-30 · RNF-10, RNF-12, RNF-13, RNF-18

**Fecha:** 02/12/2026

## 1. Resultado

No se encontraron defectos en los cálculos económicos comprobados durante las pruebas manuales y automatizadas.

No fue necesario modificar código de producción ni agregar pruebas automatizadas, debido a la cobertura existente.

## 2. Criterios de aceptación verificados

| Criterio | Resultado | Evidencia |
|---|---|---|
| Subtotal de materiales | Correcto | Manual y automatizada |
| Subtotal de conceptos manuales | Correcto | Manual y automatizada |
| Agrupación de subtotales por moneda y tipo | Correcto | Manual y automatizada |
| Margen sobre un único tipo | Correcto | Manual y automatizada |
| Margen sobre varios tipos | Correcto | Manual y automatizada |
| Exclusión de tipos no seleccionados | Correcto | Manual y automatizada |
| Recálculo al agregar conceptos a la base | Correcto | Manual y automatizada |
| Restricción de margen único | Correcto | Manual y automatizada |
| Conversión entre USD y UYU | Correcto | Manual y automatizada |
| Redondeo de totales finales | Correcto | Manual y automatizada |
| Conservación de precisión intermedia | Correcto | Manual y automatizada |
| Última cotización válida anterior | Correcto | Automatizada |
| Cotización inválida o no disponible | Correcto | Automatizada |
| Guardado de borrador sin cotización | Correcto | Automatizada |
| Impedir confirmación sin cotización válida | Correcto | Automatizada |

## 3. Verificación manual

Las pruebas se realizaron desde la aplicación con un usuario Administrador y presupuestos de prueba.

Cotización utilizada: 40,914 UYU/USD, publicada el 01/12/2026.

| Escenario | Total UYU | Total USD |
|---|---:|---:|
| Material: 10 metros a USD 100 | 40.914,00 | 1.000,00 |
| Incorporación de mano de obra por UYU 1.000 | 41.914,00 | 1.024,44 |
| Margen del 20 % sobre Material | 50.096,80 | 1.224,44 |
| Margen del 20 % sobre Material y Mano de obra | 50.296,80 | 1.229,33 |
| Incorporación de mano de obra adicional por UYU 2.000 | 52.696,80 | 1.287,99 |
| Incorporación de alquiler por UYU 3.000, fuera de la base | 55.696,80 | 1.361,31 |
| Incorporación de alquiler por UYU 10,125 | 55.706,93 | 1.361,56 |

Todos los resultados obtenidos coincidieron con los valores esperados.

Se comprobó que el último concepto conservó su importe original de UYU 10,125 y que el subtotal agrupado de alquileres permaneció en UYU 3.010,125.

El margen se mantuvo en UYU 8.782,80 al incorporar conceptos que no pertenecían a su base.

## 4. Pruebas automatizadas existentes

Se revisaron y ejecutaron las siguientes clases de pruebas:

- CalcularTotalesPresupuestoTests
- CalculadorTotalesTests
- ResumenPresupuestoSqlServerTests
- ConfirmarDatosSqlServerTests
- CalculadorMargenTests
- CalculadorSubtotalesTests
- CalcularMargenPresupuestoTests
- S3T07MargenTests
- ConceptosPresupuestoSqlServerTests
- BuscadorCotizacionesDatosUruguayTests
- ServicioCotizacionesDatosUruguayTests

Estas pruebas cubren cálculos económicos, validaciones del margen, persistencia, selección de cotizaciones y tolerancia a fallos del proveedor externo.

## 5. Compilación y resultados

| Ejecución | Total | Correctas | Fallidas | Omitidas |
|---|---:|---:|---:|---:|
| Primer bloque específico | 65 | 65 | 0 | 0 |
| Segundo bloque específico | 153 | 153 | 0 | 0 |
| Suite completa | 2053 | 2051 | 0 | 2 |

La compilación final se realizó correctamente.

Las dos pruebas omitidas no se consideran aprobadas.

## 6. Defectos y observaciones

No se detectaron defectos en los cálculos económicos comprobados.

Durante las pruebas manuales se observó que la interfaz no presenta una acción para modificar el porcentaje o los tipos seleccionados de un margen existente.

Se deberá revisar esta observación con el equipo y determinar si corresponde a otra tarea del proyecto, considerando RF-30.

## 7. Limitaciones

- No se verificó manualmente la modificación de un margen existente.
- Los fallos del proveedor de cotizaciones se verificaron mediante pruebas automatizadas con respuestas simuladas.
- No se verificaron manualmente todos los roles ni todos los tamaños de pantalla.
- Las pruebas omitidas de la suite completa quedan fuera de los resultados aprobados.

## 8. Conclusión

Los escenarios económicos comprobados funcionan de acuerdo con las reglas de negocio correspondientes.

La tarea no requirió cambios en el código de producción. Se documentan los resultados obtenidos y se deja registrada la observación pendiente sobre la edición del margen.