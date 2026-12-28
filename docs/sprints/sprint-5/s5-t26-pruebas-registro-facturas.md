# S5-T26 — Pruebas de registro de facturas

**Fecha:** 26/12/2026

**Base revisada:** feat/S5-T22-permisos-accesos-contadores en 0cb34d0 (incluye la S5-T21).

## Alcance

Verificación de las altas manuales de facturas de venta y de compra, sus campos obligatorios, sus códigos internos y la privacidad del PDF, conforme a RF-077, RF-104, RF-83, US-048 y US-068.

Quedan fuera las validaciones económicas e históricas (S5-T27), la eliminación lógica (S5-T28) y la ficha y consultas del proyecto (S5-T29).

## Resultados

| Verificación | Resultado |
|---|---|
| Alta de venta en UYU y en USD | Correcto |
| Alta de compra en UYU y en USD | Correcto |
| Los seis tipos de comprobante, en venta y en compra | Correcto |
| Campos obligatorios, todos juntos y de a uno | Correcto |
| Datos mal formados | Correcto |
| RUT de EOP sin configurar o RUT del cliente inválido | Correcto |
| Comprobante duplicado entre facturas activas | Correcto |
| Códigos FV y FC con la secuencia real de SQL Server | Correcto |
| Código y correlativo repetidos, rechazados por la base | Correcto |
| PDF original enviado al almacenamiento privado | Correcto |
| Sin sesión, Operador o usuario que no figura en EOP | Correcto |
| PDF no expuesto por su referencia ni sumado a Documentos | Correcto |
| Importe con decimales | Falló; corregido en esta tarea |

## Pruebas automatizadas

Antes de escribir pruebas se revisaron las existentes (S5-T12 a S5-T17 y S5-T25, entre otras) para no repetir casos. Se incorporaron 59 casos de integración:

- `RegistroFacturasTests.cs`: 39 casos de rechazos y accesos sin permiso, con SQLite. Los casos sin sesión usan la autenticación real de la aplicación.
- `RegistroFacturasSqlServerTests.cs`: 20 casos de altas guardadas, códigos, PDF privado e importe, por HTTP contra SQL Server.

Azure Blob Storage, datosUruguay y el inicio de sesión se simulan en estas pruebas.

## Error encontrado y corregido

El formulario de venta y el de compra leían el importe según la cultura configurada en el servidor:

| Cultura del servidor | Importe enviado | Importe guardado antes de la corrección |
|---|---|---|
| es-UY | 1500.50 | 150050 |
| en-US | 1500,50 | 150050 |

La factura quedaba guardada sin ningún aviso y no se puede editar. Ambos casos se comprobaron enviando el formulario por HTTP; en el caso de la coma, la validación del navegador probablemente lo frenaba antes.

Ahora las facturas usan la misma regla que los presupuestos: coma o punto para los decimales, hasta 10, sin separador de miles. Se cambiaron los dos ViewModel, los dos Controller y el texto de ayuda del campo en las dos vistas.

## Resultado de la ejecución general

Ejecución del 26/12/2026 con LocalDB y con `EOP_PRUEBAS_DATOSURUGUAY=1`, para incluir también las pruebas contra SQL Server, en navegador y contra la API real de datosUruguay:

- 3672 pruebas totales.
- 3672 pruebas aprobadas.
- 0 pruebas fallidas.
- 0 pruebas omitidas.

## Consideraciones pendientes

- **Punto como separador de miles:** con la regla actual, `1.500` se guarda como 1,5, igual que en presupuestos. El texto de ayuda pide no usar separador de miles. Si EOP quiere que ese formato se rechace, hay que definirlo.
- **Navegador:** no se hizo una prueba manual del formulario de importe en un navegador.
- **Almacenamiento real:** las pruebas comprueban lo que la aplicación envía a Azure y quién puede pedir el archivo, no la configuración del contenedor. La comprobación del contenedor privado corresponde a las pruebas manuales en Azure (S4-T02, S4-T14) descritas en la documentación de la S5-T30.

## Conclusión

Las altas manuales, los campos obligatorios, los códigos y la privacidad del PDF se comportan como definen los requerimientos en los casos verificados. Las pruebas encontraron un error en la lectura del importe, que se corrigió dentro de esta tarea.
