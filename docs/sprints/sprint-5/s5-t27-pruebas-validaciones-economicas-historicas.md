# S5-T27 — Pruebas de validaciones económicas e históricas

**Proyecto:** EOP — Sistema de Gestión

**Sprint:** 5

**Fecha:** 26/12/2026

**Base revisada:** `main` en `5b02a6e`

**Rama:** `test/S5-T27-validaciones-economicas-historicas`

## 1. Objetivo

Verificar las reglas económicas e históricas aplicables al registro
de facturas de venta y compra, incluyendo:

- Duplicados entre comprobantes activos.
- Validación de importes y monedas.
- Notas de crédito y débito.
- Conservación de importes originales.
- Conservación de cotizaciones históricas.
- Rechazo de cotizaciones inválidas.
- Comportamiento ante fallas del servicio de cotizaciones.

## 2. Requerimientos relacionados

- RF-77: registro de facturas de venta.
- RF-78: eliminación lógica de facturas.
- RF-103: indicadores económicos y cotizaciones históricas.
- RF-104: registro de facturas de compra.
- US-048: registro manual de facturas de venta.
- US-049: eliminación lógica de facturas.
- US-068: registro manual de facturas de compra.
- RNF-10: validaciones del lado del servidor.
- RNF-13: tolerancia a fallos de servicios externos.
- RNF-18: validación de datos.
- DT-12: consulta y caché de cotizaciones.

## 3. Revisión de pruebas existentes

Antes de incorporar nuevas pruebas se ejecutaron las pruebas
de facturación y del servicio de cotizaciones.

Comando:

`dotnet test EOP.Gestion.slnx --filter "FullyQualifiedName~Factura|FullyQualifiedName~ServicioCotizacionesDatosUruguayTests"`

Resultados iniciales:

- Total: 275.
- Aprobadas: 275.
- Fallidas: 0.
- Omitidas: 0.

Las pruebas existentes comprueban, entre otros aspectos,
los importes positivos, las monedas admitidas, los tipos de
comprobante, los duplicados activos y las cotizaciones históricas.

## 4. Pruebas incorporadas

Se agregaron 22 casos de prueba distribuidos entre pruebas
unitarias y de integración con SQL Server.

| Grupo de pruebas | Cantidad | Resultado |
|---|---:|---|
| Notas de crédito y débito en UYU y USD | 8 | Aprobadas |
| Restricciones de cotizaciones inválidas | 10 | Aprobadas |
| Duplicados entre proyectos | 1 | Aprobada |
| Disponibilidad de cotización según moneda | 3 | Aprobadas |
| Total | 22 | Aprobadas |

### 4.1. Notas de crédito y débito

Se verificó la persistencia de los cuatro tipos de notas de
crédito y débito para las monedas UYU y USD.

Las comprobaciones incluyen:

- Conservación del tipo de comprobante.
- Conservación del importe original positivo.
- Precisión de diez decimales.
- Conservación de la moneda original.
- Conservación de la fecha de emisión.
- Conservación de la cotización histórica y su fecha efectiva.
- Independencia de las claves fiscales de venta y compra.
- Generación de códigos independientes por categoría.

Se utilizaron cotizaciones e importes de prueba controlados.

### 4.2. Cotizaciones inválidas

Se comprobó que las restricciones de SQL Server rechazan
las siguientes situaciones:

- Cotización igual a cero.
- Cotización negativa.
- Cotización posterior a la fecha de emisión.
- Cotización sin fecha de publicación.
- Fecha de publicación sin valor de cotización.

Las situaciones se verificaron en ambas monedas y categorías.

Se confirmó que las operaciones rechazadas no generan
facturas persistidas.

### 4.3. Duplicados activos

Se comprobó que cambiar el proyecto, importe, moneda,
fecha o formato de identificación del comprobante no permite
registrar nuevamente una factura con la misma clave fiscal activa.

Se verificó que las facturas originales permanecen sin modificaciones.

### 4.4. Disponibilidad de cotización según moneda

Se comprobó que una factura de venta en UYU puede registrarse
sin consultar una cotización histórica, incluso cuando el servicio
externo de cotizaciones se encuentra indisponible.

Para las facturas de compra en UYU se verificó el rechazo
del registro ante:

- Ausencia de una cotización histórica utilizable.
- Falla del servicio externo de cotizaciones.

Esta diferencia responde a las conversiones requeridas por
los indicadores económicos definidos en RF-103.

## 5. Archivos modificados

- `tests/EOP.Gestion.Tests/Integracion/FacturasCompraSqlServerTests.cs`
- `tests/EOP.Gestion.Tests/Unitarias/GuardarFacturaVentaTests.cs`
- `tests/EOP.Gestion.Tests/Unitarias/GuardarFacturaCompraTests.cs`

No se modificó código de producción ni se incorporaron
migraciones.

## 6. Resultado de la suite completa

Comando ejecutado:

`dotnet test EOP.Gestion.slnx`

| Indicador | Resultado |
|---|---:|
| Pruebas totales | 3616 |
| Pruebas aprobadas | 3614 |
| Pruebas fallidas | 0 |
| Pruebas omitidas | 2 |
| Duración de las pruebas | 382,5 segundos |

La compilación finalizó correctamente.

Las 22 pruebas nuevas se ejecutaron satisfactoriamente.

Las dos pruebas omitidas no se consideran aprobadas.

## 7. Alcance y verificaciones pendientes

La implementación completa del Resumen económico no está
disponible en la versión revisada.

Por este motivo, se comprobó la conservación de los importes
positivos y tipos de comprobante de las notas de crédito y débito,
pero queda pendiente verificar su contribución efectiva a los
indicadores económicos.

En particular, deberá comprobarse que las notas de crédito
resten y las notas de débito sumen exactamente una vez,
conforme a RF-103.

Las pruebas incorporadas utilizan SQL Server de pruebas y
servicios externos simulados cuando corresponde.

No constituyen una nueva verificación manual contra Azure
Blob Storage real.

## 8. Conclusión

Las validaciones económicas e históricas verificadas obtuvieron
resultados satisfactorios.

Se ampliaron las pruebas existentes mediante 22 casos adicionales,
sin detectar errores durante su ejecución ni regresiones en
la suite completa.

Se deja constancia de las verificaciones pendientes relacionadas
con el Resumen económico, para completarlas cuando se encuentre
disponible su implementación.