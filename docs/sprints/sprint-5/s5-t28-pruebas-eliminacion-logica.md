# S5-T28 — Pruebas de eliminación lógica

- **Proyecto:** EOP — Sistema de Gestión
- **Sprint:** 5
- **Fecha:** 28/12/2026
- **Base revisada:** main en 82b8582
- **Rama:** test/S5-T28-eliminacion-logica

## 1. Objetivo

Verificar el funcionamiento de la eliminación lógica
de facturas de venta y compra, comprobando que se
conserven los registros históricos y los archivos PDF
originales, sin afectar las demás facturas del proyecto.

## 2. Trazabilidad funcional

- US-049: Eliminar lógicamente una factura.
- US-036: Consultar facturas asociadas al proyecto.
- RF-73: Gestión de permisos.
- RF-77: Registro de facturas de venta.
- RF-78: Eliminación lógica de facturas.
- RF-82: Consulta de facturas del proyecto.
- RF-83: Consulta y descarga de PDF originales.
- RF-104: Registro de facturas de compra.
- RNF-1: Confirmación de acciones destructivas.
- RNF-4: Autorización del lado del servidor.
- RNF-5: Almacenamiento privado.
- RNF-6: Separación entre archivos y datos estructurados.

## 3. Pruebas existentes

Se revisaron y ejecutaron las pruebas existentes
relacionadas con eliminación lógica, persistencia,
listados, consulta de PDF y registro de facturas.

El resultado inicial fue de 119 pruebas correctas,
sin errores ni omisiones.

## 4. Nuevas pruebas incorporadas

### 4.1. Integración con SQL Server

Archivo:

`tests/EOP.Gestion.Tests/Integracion/RegistroFacturasSqlServerTests.cs`

Método:

`EliminacionLogica_ConservaElHistoricoYPdfYPermiteNuevaAlta`

Se incorporaron dos casos parametrizados,
correspondientes a facturas de venta y compra.

Se verificó:

- Registro correcto del comprobante original.
- Conservación de la factura ante una solicitud
  de eliminación sin confirmación.
- Eliminación lógica mediante confirmación explícita.
- Conservación de todos los campos históricos.
- Conservación del identificador interno original.
- Conservación de la referencia y contenido del PDF.
- Exclusión de la factura de las consultas activas.
- Actualización del contador correspondiente.
- Rechazo de la consulta y descarga de una factura
  eliminada mediante las rutas de facturas activas.
- Posibilidad de registrar nuevamente el comprobante.
- Generación de un nuevo identificador interno.
- Almacenamiento independiente del nuevo PDF.
- Conservación del registro histórico anterior.

Para estas pruebas se utilizó SQL Server de prueba,
con simulación de Azure Blob Storage, autenticación
y cotizaciones históricas.

### 4.2. Pruebas de navegador

Archivo:

`tests/EOP.Gestion.Tests/EndToEnd/FacturaCompraNavegadorTests.cs`

Método:

`Confirmacion_EliminaUnicamenteLaFacturaSeleccionada`

Se incorporaron dos casos parametrizados:

- Compra eliminada por un Supervisor.
- Venta eliminada por un Administrador.

Se utilizó Playwright para verificar:

- Identificación correcta de la factura seleccionada.
- Visualización del diálogo de confirmación.
- Foco inicial en el botón Cancelar.
- Cancelación sin enviar solicitudes de eliminación.
- Conservación de ambas facturas al cancelar.
- Confirmación mediante una única solicitud POST.
- Eliminación exclusiva de la factura seleccionada.
- Permanencia de la otra factura en el listado.
- Mensaje de confirmación de la operación.
- Ausencia de solicitudes de almacenamiento durante
  la eliminación.

Se utilizaron tamaños de pantalla de 375 y 1366 píxeles.

## 5. Resultados

| Ejecución | Total | Correctas | Fallidas | Omitidas |
|---|---:|---:|---:|---:|
| Pruebas iniciales | 119 | 119 | 0 | 0 |
| Nuevas pruebas de integración | 2 | 2 | 0 | 0 |
| Pruebas de navegador | 4 | 4 | 0 | 0 |
| Regresión completa | 3676 | 3674 | 0 | 2 |

Las cuatro pruebas de navegador incluyen dos
preexistentes y dos nuevas.

La regresión completa tuvo una duración de 359,3
segundos y finalizó sin errores.

Las dos pruebas omitidas no se contabilizan como
pruebas aprobadas.

## 6. Cambios realizados

Se incorporaron cuatro casos de prueba automatizados.

No se modificó código productivo, reglas de negocio,
configuraciones de persistencia ni migraciones.

## 7. Limitaciones y verificaciones pendientes

El almacenamiento se verificó mediante Azure Blob
Storage simulado. Queda pendiente la comprobación
manual con Azure real, debido al problema de acceso
al almacenamiento del entorno de desarrollo.

Las pruebas verifican la exclusión de las facturas
eliminadas de los listados y contadores activos.

El efecto de la eliminación sobre los indicadores
económicos deberá verificarse cuando se encuentre
implementada la funcionalidad correspondiente a
RF-103.

La revisión de esta tarea se centró en la eliminación
lógica de facturas de compra y venta. La eliminación
de documentos genéricos de proyectos, definida en
RF-61, no se encontró implementada en la base revisada
y no se incorporó como parte de esta tarea de QA.

## 8. Conclusión

Las pruebas automatizadas verifican correctamente
los escenarios de eliminación lógica de facturas
incluidos en el alcance revisado.

No se detectaron regresiones en la suite ejecutada.

La tarea queda preparada para revisión mediante Pull
Request, manteniendo identificadas las verificaciones
pendientes.