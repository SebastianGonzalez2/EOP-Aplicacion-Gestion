# S3-T31 — Documentación de reglas económicas implementadas

**Sprint:** 3 — Elaboración económica de presupuestos  
**Fecha:** 02/12/2026  
**Requerimientos asociados:** RF-27, RF-28, RF-29, RF-30 y RF-31.  
**Historias de usuario:** US-012 y US-013.

## 1. Objetivo

Documentar las reglas económicas implementadas durante el Sprint 3 del Sistema de Gestión EOP, incluyendo las fórmulas de cálculo, conversiones monetarias, subtotales, margen, totales y tratamiento de importes.

El objetivo es facilitar la comprensión, el mantenimiento y la verificación de la lógica económica del sistema.

## 2. Monedas admitidas

El sistema trabaja con dos monedas:

- UYU: pesos uruguayos.
- USD: dólares estadounidenses.

Cada concepto conserva su importe y moneda original.

Los importes expresados en monedas diferentes no se suman directamente. Para obtener los totales generales se utiliza una cotización válida.

## 3. Cálculo de subtotales

### 3.1. Materiales

El subtotal de un material se obtiene multiplicando la cantidad por el precio unitario seleccionado.

**Fórmula:**

Subtotal = Cantidad × Precio unitario

Ejemplo:

- Cantidad: 10 metros.
- Precio unitario: USD 100.
- Subtotal: USD 1.000.

El subtotal conserva la moneda del precio unitario.

### 3.2. Conceptos manuales

Los conceptos de importe directo, como mano de obra, alquiler, traslado y costos indirectos, utilizan el importe ingresado por el usuario.

**Fórmula:**

Subtotal = Importe ingresado

Ejemplo:

- Concepto: Mano de obra.
- Importe ingresado: UYU 2.000.
- Subtotal: UYU 2.000.

### 3.3. Agrupación de subtotales

Los subtotales se agrupan por tipo de concepto y moneda.

Esto permite conocer los importes correspondientes a cada categoría sin mezclar directamente pesos uruguayos con dólares estadounidenses.

La agrupación se realiza mediante la clase `AgrupadorSubtotalesPorTipo`.

## 4. Conservación histórica de precios

Cuando se selecciona un material del catálogo, el presupuesto conserva los datos históricos correspondientes:

- Nombre del material.
- Unidad de medida.
- Precio unitario.
- Moneda.

Las modificaciones posteriores realizadas en el catálogo no alteran automáticamente los precios históricos de los presupuestos existentes.

Esta regla responde a la decisión técnica DT-11.

## 5. Cálculo del margen

El sistema admite como máximo un concepto de tipo Margen por presupuesto.

Para calcularlo, el usuario debe indicar:

- Porcentaje de margen.
- Uno o más tipos de conceptos que integran su base de cálculo.

El margen no puede formar parte de su propia base y su resultado siempre se expresa en UYU.

### 5.1. Fórmulas

Base UYU = Subtotales UYU seleccionados + (Subtotales USD seleccionados × Cotización)

Margen UYU = Base UYU × Porcentaje / 100

### 5.2. Ejemplo

Se utiliza una cotización ficticia de 40 UYU/USD para explicar el procedimiento.

| Concepto | Importe |
|---|---:|
| Materiales | USD 300 |
| Mano de obra | UYU 2.000 |
| Porcentaje de margen | 10 % |

Si se seleccionan Materiales y Mano de obra como base:

Conversión de materiales:

300 × 40 = UYU 12.000

Base del margen:

12.000 + 2.000 = UYU 14.000

Cálculo del margen:

14.000 × 10 / 100 = UYU 1.400

El margen resultante es UYU 1.400.

Los conceptos cuyos tipos no fueron seleccionados no participan en este cálculo.

### 5.3. Implementación

La lógica se encuentra principalmente en:

- `CalculadorMargen`.
- `CalcularMargenPresupuesto`.
- `AgrupadorSubtotalesPorTipo`.

El caso de uso obtiene los subtotales actuales, identifica los tipos seleccionados y calcula el importe correspondiente al margen.

Si la base contiene únicamente importes en UYU, el margen puede calcularse sin consultar una cotización.

Si existen importes en USD dentro de la base y no se dispone de una cotización válida, el margen queda sin calcular y se informa el problema.

## 6. Cotización utilizada

La cotización corresponde al dólar publicado por el Banco Central del Uruguay (BCU), obtenido mediante datosUruguay API.

Fuente: https://datosuruguay.com/dolar

La cotización se expresa en UYU/USD y debe ser estrictamente mayor que cero.

Cuando no existe una publicación para la fecha actual, se utiliza la última cotización válida anterior.

No se utilizan cotizaciones futuras, estimadas ni promedios.

El cálculo de totales comparte la cotización obtenida con el cálculo del margen, evitando utilizar valores diferentes durante una misma operación.

La interfaz informa el valor y la fecha de publicación de la cotización utilizada.

## 7. Conversión de monedas

### 7.1. Conversión de USD a UYU

Importe UYU = Importe USD × Cotización

Ejemplo:

USD 100 × 40 = UYU 4.000

### 7.2. Conversión de UYU a USD

Importe USD = Importe UYU / Cotización

Ejemplo:

UYU 4.000 / 40 = USD 100

Los ejemplos utilizan una cotización ficticia de 40 UYU/USD.

Las conversiones no modifican los importes originales de los conceptos.

## 8. Cálculo de totales generales

El presupuesto presenta sus totales generales en ambas monedas.

**Fórmulas:**

Total UYU = Subtotal UYU + (Subtotal USD × Cotización)

Total USD = Subtotal USD + (Subtotal UYU / Cotización)

El subtotal en UYU incluye el margen cuando corresponde.

### 8.1. Ejemplo

| Concepto | Importe |
|---|---:|
| Materiales | USD 300 |
| Mano de obra | UYU 2.000 |
| Margen | UYU 1.400 |
| Cotización ficticia | 40 UYU/USD |

Subtotal UYU:

2.000 + 1.400 = UYU 3.400

Total UYU:

3.400 + (300 × 40) = UYU 15.400

Total USD:

300 + (3.400 / 40) = USD 385

Ambos totales representan el mismo presupuesto expresado en monedas diferentes. No deben sumarse entre sí.

### 8.2. Implementación

Las clases principales responsables de esta operación son:

- `CalculadorTotales`.
- `CalcularTotalesPresupuesto`.
- `CalcularMargenPresupuesto`.

El margen se calcula antes de obtener los totales generales, ya que forma parte del subtotal en pesos uruguayos.

## 9. Precisión y redondeo

Los cálculos económicos utilizan el tipo `decimal` de C#.

Se conserva la precisión de las cantidades, precios unitarios, importes, porcentajes y cotizaciones durante los cálculos intermedios.

Los totales finales se redondean a dos decimales mediante redondeo matemático.

Ejemplos:

| Importe antes del redondeo | Resultado |
|---:|---:|
| 125,344 | 125,34 |
| 125,345 | 125,35 |
| 10,125 | 10,13 |

El redondeo de los resultados finales no modifica los importes originales registrados en los conceptos.

Durante las pruebas de S3-T29 se verificó que un concepto de UYU 10,125 conservó su importe original y que el redondeo se aplicó al total final.

En C# se utiliza Math.Round con dos decimales y
MidpointRounding.AwayFromZero para redondear
los totales finales.

## 10. Recálculo de importes

Los resultados económicos se calculan utilizando los valores actuales de los conceptos del presupuesto.

Cuando cambia la información que integra la base del margen, su resultado debe actualizarse.

Los conceptos que no pertenecen a la base seleccionada no modifican el margen, aunque sí pueden modificar los totales generales.

La cobertura completa de edición y eliminación de conceptos se encuentra asociada a la tarea adicional S3-T37.

## 11. Tratamiento de errores de cotización

Cuando no se dispone de una cotización válida:

- Se informa al usuario sobre el problema.
- No se presentan los totales convertidos como definitivos.
- Se conservan los importes originales.
- Se permite continuar elaborando el presupuesto.
- Se permite guardar el borrador conforme a RF-29.
- Se impide confirmar los datos económicos.

Cuando la base del margen contiene únicamente importes en UYU, su cálculo puede realizarse incluso sin cotización.

Los conceptos incompletos que no poseen subtotal
o moneda no aportan importes al cálculo general.

Si existe un margen que no pudo calcularse,
los totales generales quedan sin calcular.

Los conceptos incompletos impiden confirmar
los datos económicos del presupuesto.

### 11.1. Discrepancia documental

Existe una diferencia entre la regla transversal de monedas de `AGENTS.md` y RF-29 respecto al guardado sin cotización.

La implementación de presupuestos distingue entre guardar un borrador y confirmar los datos económicos, permitiendo el primero e impidiendo la segunda operación cuando no existe una cotización válida.

Esta diferencia se encuentra registrada en la documentación del Sprint 3 y queda pendiente de aclaración por parte del equipo.

## 12. Confirmación de datos económicos

Al confirmar los datos económicos del presupuesto se conservan:

- Total confirmado en UYU.
- Total confirmado en USD.
- Cotización aplicada.
- Fecha de publicación de la cotización.
- Fecha de confirmación.

Las variaciones posteriores de la cotización no modifican automáticamente los valores confirmados.

Si se guardan cambios económicos después de confirmar, se conservan los valores previamente confirmados y se indica que la confirmación se encuentra desactualizada.

Una nueva confirmación actualiza los valores correspondientes.

Si la cotización cambia entre la consulta del resumen y la confirmación, se presentan los valores actualizados para que el usuario pueda revisarlos antes de confirmar.

La confirmación económica no modifica el estado del presupuesto ni los precios del catálogo.

## 13. Pruebas relacionadas

Las reglas económicas cuentan con cobertura mediante pruebas unitarias, de integración y verificaciones manuales.

Entre las clases de pruebas relacionadas se encuentran:

- `CalculadorSubtotalesTests`.
- `CalculadorMargenTests`.
- `CalcularMargenPresupuestoTests`.
- `CalculadorTotalesTests`.
- `CalcularTotalesPresupuestoTests`.
- `S3T07MargenTests`.
- `ConceptosPresupuestoSqlServerTests`.
- `ResumenPresupuestoSqlServerTests`.
- `ConfirmarDatosSqlServerTests`.
- `BuscadorCotizacionesDatosUruguayTests`.
- `ServicioCotizacionesDatosUruguayTests`.

Los resultados y las limitaciones de las pruebas se encuentran documentados en las tareas S3-T29 y S3-T30.

## 14. Referencias

- [Instrucciones del repositorio](../../../AGENTS.md).
- [Requerimientos funcionales](../../requerimientos/requerimientos-funcionales.md).
- [Historias de usuario](../../historias-de-usuario/user-stories.md).
- [Decisiones técnicas](../../arquitectura/decisiones-tecnicas.md).
- [Revisión de reglas de cálculo y cotización](../../arquitectura/revision-reglas-calculo-cotizacion.md).
- [Consideraciones de documentación del Sprint 3](consideraciones-documentacion.md).
- [S3-T29 — Pruebas de cálculos económicos](s3-t29-qa-calculos-economicos.md).
- [S3-T30 — Pruebas de resumen y confirmación](s3-t30-qa-resumen-confirmacion.md).

## 15. Conclusión

Se documentan las reglas económicas implementadas durante el Sprint 3, incluyendo las fórmulas de cálculo, la conservación de importes originales, la conversión de monedas, el cálculo del margen, los totales y el tratamiento de cotizaciones.

La documentación permite comprender el funcionamiento económico del sistema y facilita su mantenimiento y verificación.

Esta tarea no introduce nuevas funcionalidades ni modifica las reglas de negocio existentes. Los puntos pendientes identificados se mantienen registrados para su seguimiento.