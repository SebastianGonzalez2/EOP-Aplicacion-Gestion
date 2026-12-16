# Cómo se genera el Excel del presupuesto

**Tarea:** S4-T35 — documentar la generación de Excel.
**Para quién es:** cualquiera que recién empieza a programar y quiere entender cómo funciona el botón «Generar Excel».
**Qué cubre:** US-014, RF-37 y RF-38. También usa RF-29 (cuentas con precisión), RF-31 (confirmar datos) y RF-73 (quién puede consultar).
**Estado del documento:** describe el código que hay hoy en `main` (revisado el 15/12/2026). Lo que todavía falta se avisa en la sección 11.

> Este documento explica **cómo funciona** el Excel. Las decisiones de diseño de la planilla (colores, orden de las hojas) están en [`consideraciones-documentacion.md`](../sprints/sprint-4/consideraciones-documentacion.md) y las pruebas en [`s4-t32-pruebas-excel-pdf.md`](../sprints/sprint-4/s4-t32-pruebas-excel-pdf.md). No las repito acá.

---

## 1. La idea en pocas palabras

Cada vez que alguien presiona **Generar Excel**, la aplicación busca los datos del presupuesto, arma un archivo `.xlsx` nuevo en la memoria del servidor y se lo manda al navegador para que lo descargue.

**No guardamos ese archivo en ningún lado.** Ni en la base de datos, ni en Azure, ni en el disco. Si mañana alguien lo pide otra vez, se vuelve a armar desde cero.

---

## 2. Qué es ClosedXML y para qué lo usamos

**ClosedXML** es una *librería*. Una librería es código que escribió otra persona y que nosotros podemos usar para no empezar de cero. Esta en particular sabe crear y escribir archivos de Excel (`.xlsx`) desde C#.

Con ClosedXML le decimos cosas como:

- «Creá un libro nuevo.»
- «Agregá una hoja que se llame Resumen.»
- «En la celda B7 escribí este número y mostralo con formato de pesos.»
- «Pintá esta fila de azul.»

Y ella arma el archivo por dentro.

**Cosas que conviene saber:**

- **No hace falta tener Excel instalado** en el servidor. ClosedXML escribe el archivo por su cuenta.
- Usamos la versión `0.105.1` (está en `EOP.Gestion.Infrastructure.csproj`).
- **Vive solo en `Infrastructure`**, en la carpeta `Excel/`. Es la regla de `AGENTS.md`: cada herramienta externa se encapsula en su propia capa. `Core` (donde están las reglas del negocio) no sabe que ClosedXML existe. Solo conoce una interfaz, `IGeneradorExcelPresupuesto`, que dice «dame el contenido y te devuelvo los bytes de un Excel».
- **La planilla no tiene fórmulas de Excel.** Cada importe se escribe como un número ya calculado por el sistema. Esto es a propósito: así las cuentas se hacen en un solo lugar (el código del sistema) y el Excel nunca puede dar un total distinto al de la aplicación.

---

## 3. Qué pasa desde el botón hasta la descarga

Pensalo como una cadena de personas que se van pasando el pedido. Cada una hace una sola cosa.

```
Navegador (botón)  →  Controller  →  Caso de uso  →  Consulta a la base
                                          ↓
                                   Armador del contenido  →  Generador (ClosedXML)
                                          ↓
                      Navegador  ←  Controller  ←  los bytes del .xlsx
```

Paso por paso:

1. **El usuario aprieta «Generar Excel»** en la pantalla *Documentos* del presupuesto. El botón tiene `id="boton-generar-excel"` y guarda en `data-url` la dirección a la que hay que pedir el archivo.

2. **`descargar-excel.js` hace el pedido.** Usa `fetch` (una forma de pedirle cosas al servidor sin cambiar de página). Mientras espera, el botón muestra un circulito girando con el texto «Generando Excel…» y queda bloqueado, para que nadie lo apriete dos veces (RNF-19 / RNF-20). Esa parte la hacen las funciones `mostrarProcesando` y `quitarProcesando` de `site.js`. Si todo sale bien, arma un enlace invisible con el archivo, le hace clic solo y el navegador lo descarga. Si el servidor responde con un error, el texto aparece en un cartel rojo en la misma pantalla. En los dos casos el botón vuelve a quedar disponible.

3. **El Controller recibe el pedido.** Es la acción `DescargarExcel` de `ConceptosPresupuestoController`. Es un `GET` porque solo consulta: no cambia nada del presupuesto. Tiene `[Authorize(Roles = "Operador,Supervisor,Administrador")]` (hay que haber iniciado sesión) y `NoStore`, que le pide al navegador que no se guarde una copia. Primero busca al usuario y, si no existe o está inactivo, responde «prohibido». Después llama al caso de uso.

4. **El caso de uso `GenerarExcelPresupuesto.EjecutarAsync` hace todas las comprobaciones.** Van en este orden y se frena en la primera que falla:
   1. Lee los datos del presupuesto (paso 5). Si no existe → «El presupuesto no existe.»
   2. ¿El usuario puede consultarlo? Se usa `PermisosConceptosPresupuesto.PuedeConsultarResumen`: un **Operador** solo si es el Responsable de ese presupuesto; un **Supervisor** o **Administrador**, siempre. Si no → «No tenés permiso para consultar este presupuesto.»
   3. ¿Tiene datos económicos confirmados? Si no → «Primero debés confirmar los datos económicos del presupuesto para poder generar el Excel.»
   4. ¿La confirmación está actualizada? Si no → «Se realizaron modificaciones en el presupuesto después de la última confirmación. Confirmá nuevamente los datos económicos para poder generar el Excel.»
   5. Prepara el contenido (paso 6).
   6. Genera el archivo (paso 7) y le pone nombre.

   Estas comprobaciones están **en el servidor**, no en la pantalla (RNF-4). Si alguien escribe la dirección a mano en el navegador, igual le aplican.

5. **`ConsultaDatosExcelPresupuesto.ObtenerAsync` lee la base.** Lee el presupuesto, el nombre del cliente, el tipo de proyecto, el responsable, todos los conceptos y los seis tipos de concepto. Lo hace **todo dentro de una misma transacción** y bloquea la fila del presupuesto mientras lee (`UPDLOCK`). ¿Para qué? Para que el Excel salga de un solo momento. Sin eso, podría pasar que alguien guarde un concepto nuevo justo entre dos lecturas y el archivo mezcle conceptos nuevos con totales viejos. El bloqueo dura solo lo que tardan las consultas. Esta clase no modifica nada.

6. **`ArmadorContenidoExcelPresupuesto.Armar` prepara todos los números.** Toma lo que se leyó de la base y calcula lo que hace falta (margen, subtotales por tipo, resumen por proveedor). Devuelve un objeto `ContenidoExcelPresupuesto` con todo listo. Si algo no se puede calcular o no entra en Excel sin alterarse, devuelve un mensaje de error en vez de un archivo (sección 6.4).

7. **`GeneradorExcelPresupuesto.Generar` arma el archivo.** Recibe el `ContenidoExcelPresupuesto` y lo acomoda en cuatro hojas con ClosedXML. **No hace cuentas**: solo escribe lo que le dieron. Guarda el libro en un `MemoryStream` (memoria) y devuelve los bytes (`byte[]`).

8. **El Controller devuelve el archivo.** Con `File(...)`, tipo de contenido `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet` y el nombre que armó el caso de uso.

**Si algo falla**, el Controller responde así (y el JavaScript muestra el texto):

| Situación | Respuesta |
|---|---|
| Se generó bien | 200 con el archivo |
| El presupuesto no existe | 404 |
| Sin permiso, o usuario inactivo | 403 (prohibido) |
| Sin confirmar, confirmación desactualizada o datos que no se pueden exportar | 409 con el motivo en texto |
| Error inesperado | 500 con «No se pudo generar el Excel por un error inesperado. Intentá nuevamente.» y se registra el tipo de error y un id de solicitud, nunca los datos del presupuesto (RNF-12) |

**El nombre del archivo** lo arma `GenerarExcelPresupuesto.ArmarNombreArchivo`: `Presupuesto ` + el código del presupuesto + `.xlsx`. Como el código incluye el nombre del proyecto, cualquier carácter que Windows no deja usar en un nombre de archivo (`\ / : * ? " < > |`) se cambia por un guion bajo. Ejemplo: `Presupuesto PRES-20261214-PRUEBA AZURE-0001.xlsx`.

---

## 4. De dónde sale la información de la planilla

Todo sale de **SQL Server**, de lo que está **guardado** del presupuesto. Nada sale de la pantalla ni del navegador.

| Dato | De dónde viene |
|---|---|
| Código, proyecto, estado, plazo de vigencia, fechas | Tabla `Presupuestos` |
| Cliente, tipo de proyecto, responsable | Se buscan con `ConsultarPresupuestoDetalle` (la misma consulta que usa la ficha del presupuesto) |
| Conceptos (materiales, mano de obra, margen, etc.) | Tabla de conceptos del presupuesto, con `ConsultarConceptosPresupuesto.ObtenerFilasAsync` (la misma que usa la tabla de la pantalla) |
| Los seis tipos de concepto | `ConsultarConceptosPresupuesto.ObtenerTiposAsync` |
| Totales USD y UYU, cotización y fecha de la cotización | Los que se guardaron en el presupuesto **al confirmar** |
| Nombre del proveedor de cada material | Se busca con la referencia material-proveedor que se eligió al armar el presupuesto |

**Dos aclaraciones importantes:**

- **Los cambios sin guardar no entran.** Mientras alguien edita, sus cambios viven en un borrador temporal. Ese borrador **nunca** va al Excel: solo se usa lo que ya está guardado en la base.
- **Las fechas** se guardan en la base en UTC (hora universal). En la planilla se muestran en hora de Uruguay, convertidas con `ZonaHorariaUruguay`, como pide `AGENTS.md`.

---

## 5. Las cuatro hojas

Siempre son cuatro, siempre en este orden, y la que se abre al entrar es **Resumen**. Los nombres están en constantes de `GeneradorExcelPresupuesto` (`HojaResumen`, `HojaDetalle`, `HojaMateriales`, `HojaMargen`). Cada hoja arranca con un título y una línea «Informe interno · código del presupuesto».

### Hoja 1 — Resumen

Es la «portada»: para ver de un vistazo de qué presupuesto se trata y cuánto da. Sirve para leer lo más importante sin tener que mirar el detalle.

- **Identificación:** código, proyecto, cliente, tipo de proyecto, responsable, estado, fecha de creación, plazo de vigencia comercial, fecha de confirmación económica y fecha en que se generó el Excel.
- **Resultados económicos:** importe total en USD, importe total en UYU, costo antes del margen, porcentaje de margen e importe del margen. Si el presupuesto no tiene margen, dice «Sin margen» en lugar de poner un cero.
- **Composición por tipo de concepto:** para cada tipo, el subtotal en dólares, el subtotal en pesos y su equivalente en pesos. Al lado, la participación de cada tipo en el total, con barras dentro de las celdas.
- **Cotización aplicada** y dos avisos: que los totales en USD y UYU son el mismo presupuesto en dos monedas y no se suman, y que es un informe interno, no una propuesta comercial.

### Hoja 2 — Detalle económico

Es la tabla completa, **una fila por concepto**, en el mismo orden que en la pantalla. Sirve para revisar uno por uno qué se está cobrando.

- Columnas: N.º, Tipo, Concepto detectado, Concepto, Proveedor, Cantidad, Unidad, Precio unitario / importe, Margen %, Subtotal USD y Subtotal UYU.
- Cada fila completa solo lo que corresponde a su tipo. Un material tiene cantidad, unidad y proveedor; la mano de obra tiene solo un importe; el margen tiene solo el porcentaje. El resto queda vacío.
- Cada subtotal va **solo en la columna de su moneda original**. Si el concepto está en dólares, queda en «Subtotal USD» y no se convierte.
- La fila de títulos queda fija arriba y tiene filtros.
- Abajo: los subtotales en moneda original, la cotización y el importe total del presupuesto en USD y en UYU.

### Hoja 3 — Materiales y proveedores

Es el detalle **solo de los materiales**, para saber qué hay que comprar y a quién.

- Tabla con material, proveedor, cantidad, unidad, **precio unitario histórico** y subtotales. «Histórico» quiere decir el precio que se copió al presupuesto, no el de hoy del catálogo (sección 6.2).
- Totales de materiales, uno por moneda.
- **Resumen por proveedor:** para cada proveedor, cuántos materiales distintos le compramos y cuánto suma en USD y en UYU. Si un mismo material aparece en dos filas del mismo proveedor, cuenta como uno solo. Si falta el proveedor, la fila va a «Sin proveedor asignado» en lugar de inventar uno.

### Hoja 4 — Margen y cotización

Es la hoja para **explicar los números**: de dónde sale el margen y con qué cotización se convirtió.

- **Base de cálculo del margen:** para cada tipo de concepto, si está incluido en la base del margen (Sí / No), sus subtotales y cuánto aporta a la base en pesos. El margen no aparece en esta tabla porque nunca forma parte de su propia base.
- Base seleccionada, porcentaje aplicado e importe del margen (o «Sin margen»).
- **Cotización y totales confirmados:** la fuente (`BCU — datos de datosUruguay.com`), la cotización aplicada, la fecha en que se publicó, la fecha de confirmación, los subtotales originales y los dos totales.

---

## 6. De dónde salen los precios, los importes y las cotizaciones

### 6.1 Los importes

El **subtotal** de cada concepto sale de los datos guardados:

- **Materiales:** cantidad × precio unitario.
- **Mano de obra, alquiler, traslado y costos indirectos:** el importe que se escribió a mano ya es el subtotal.
- **Margen:** un porcentaje aplicado sobre una base (la suma, en pesos, de los tipos que se eligieron). **El margen siempre se expresa en pesos.**

Para sumar tipos que están en monedas distintas, el *equivalente en pesos* de un tipo es: `subtotal en UYU + (subtotal en USD × cotización)`.

Las cuentas las hacen los mismos servicios que usan la pantalla de elaboración, el resumen y la confirmación (`AgrupadorSubtotalesPorTipo`, `CalculadorMargen`, `CalculadorTotales`). **El Excel no tiene un motor de cálculo propio.** Se hacen sin redondear en el medio (con la clase `ImporteExacto`), como pide RF-29, y recién al final se pasan al formato de Excel.

### 6.2 Los precios

Cuando alguien agrega un material al presupuesto, el sistema **copia** cuatro datos del catálogo al concepto: nombre, unidad, precio unitario y moneda (`ConceptoPresupuesto.CopiarReferencia`). A partir de ahí, esos datos son del presupuesto.

Si mañana el catálogo cambia el precio de ese material, **el presupuesto viejo no se entera**. Por eso el Excel muestra «precio unitario histórico»: es el que se copió, no el actual. El Excel nunca consulta los precios actuales del catálogo (DT-11).

### 6.3 La cotización

Es cuántos pesos uruguayos vale un dólar. La consigue `IServicioCotizaciones` desde la API de **datosUruguay** (que publica los datos del BCU). La cotización se usa en dos momentos distintos:

- **Mientras se elabora el presupuesto**, el sistema usa la cotización del día (`ObtenerCotizacionVigenteAsync`) para mostrar totales.
- **Al confirmar los datos** (botón «Confirmar datos y continuar»), el sistema **guarda** en el presupuesto: total USD, total UYU, la cotización usada y la fecha en que el BCU la publicó. Desde ese momento, esos valores no cambian solos aunque la cotización del mercado suba o baje.

**El Excel no consulta ninguna cotización.** Usa siempre la que quedó guardada al confirmar (`CotizacionConfirmada`). Los dos totales que aparecen en la planilla son los **confirmados**, tal cual, sin recalcular. Lo demás (subtotales por tipo, margen) se calcula con esa misma cotización guardada, y como la confirmación está actualizada da lo mismo que los totales.

### 6.4 Cuando un número no entra en Excel

Excel solo guarda bien **15 cifras significativas**. Si un número tuviera más, Excel lo cortaría y la planilla mostraría un valor distinto al real. Para que eso nunca pase, el armador revisa todo (`RevisarPrecision`, con la clase `PrecisionNumericaExcel`):

- Los datos que se escribieron o se conservaron (cantidades, precios, porcentajes, cotización, totales confirmados) tienen que entrar **enteros**. Si no, no se genera el Excel y se explica por qué (`MensajePrecisionExcel`).
- Los importes calculados tienen que entrar al menos **hasta los centésimos**. Si además tienen más cifras de las que guarda Excel, se genera igual y la hoja *Detalle económico* lo aclara en una nota.

Son casos raros, de números enormes o con muchísimos decimales. Lo importante es que **nunca** se muestra un valor alterado sin avisar.

---

## 7. Por qué hay que tener los datos confirmados y actualizados

Un presupuesto pasa por tres momentos:

1. **Elaboración.** Se agregan y cambian conceptos. Los totales que se ven en pantalla usan la cotización del día y pueden cambiar.
2. **Confirmación.** El usuario aprieta «Confirmar datos y continuar». El sistema guarda los totales y la cotización, y desde ahí son «los valores del presupuesto». Son los que tiene que reflejar la propuesta comercial en PDF.
3. **Cambios posteriores.** Si después de confirmar alguien guarda cambios en los conceptos, el presupuesto queda con `ConfirmacionDesactualizada = true`. Los valores confirmados se conservan, pero ya no corresponden a los conceptos que hay guardados.

**El Excel solo se genera en el momento 2**, con la confirmación al día. Las razones:

- **Sin confirmación no hay números definitivos.** No habría totales ni cotización confirmados que mostrar.
- **Con la confirmación vieja, el archivo mentiría.** Tendría conceptos nuevos mezclados con totales de antes. Es mejor no entregar nada y pedirle al usuario que confirme de nuevo.
- Así se asegura que el Excel y el PDF de la propuesta hablan de los mismos números.

Esto lo decide el caso de uso en el servidor, y la pantalla lo refleja deshabilitando el botón (`PuedeGenerarExcel`). Cuando el botón está deshabilitado se muestra el mensaje con el motivo.

---

## 8. Por qué el Excel se genera cada vez y no se guarda

- **Siempre está al día.** Un archivo guardado se pone viejo en cuanto el presupuesto cambia. Armado en el momento, refleja lo que hay ahora.
- **Es barato volver a armarlo.** Son unas pocas hojas y salen en un instante.
- **No hay versiones que cuidar.** Guardarlo nos obligaría a decidir cuándo borrar los viejos, quién puede verlos y cuál es el «bueno». Todo eso desaparece.
- **No ocupa lugar.** No toca Blob Storage ni la base. Es una decisión de los requerimientos (RF-37 / RF-38), no solo técnica.
- **Es solo lectura.** Generarlo no cambia el presupuesto, no consulta cotizaciones nuevas y se puede repetir las veces que haga falta.

Las respuestas llevan `NoStore` para que el navegador tampoco se quede con una copia.

---

## 9. Qué clases y métodos participan

Ordenadas en el orden en que se usan.

| Clase / archivo | Capa | Método principal | Qué hace |
|---|---|---|---|
| `Documentos.cshtml` y `descargar-excel.js` | WebApp | `generarExcel()` | El botón. Pide el archivo con `fetch`, muestra el avance, descarga o muestra el error. |
| `ConceptosPresupuestoController` | WebApp | `DescargarExcel(id)` | Recibe el pedido, revisa el usuario, llama al caso de uso y traduce el resultado a una respuesta HTTP. |
| `GenerarExcelPresupuesto` | Core / CasosDeUso | `EjecutarAsync`, `ArmarNombreArchivo` | Coordina todo: permisos, confirmación, armado y nombre del archivo. No sabe nada de ClosedXML. |
| `IConsultaDatosExcelPresupuesto` → `ConsultaDatosExcelPresupuesto` | Core (interfaz) / Infrastructure | `ObtenerAsync` | Lee de SQL Server todo lo necesario en una transacción coherente. Solo lectura. |
| `PermisosConceptosPresupuesto` | Core / ServiciosDominio | `PuedeConsultarResumen` | Decide si el usuario puede consultar ese presupuesto según su rol y si es Responsable. |
| `ArmadorContenidoExcelPresupuesto` | Core / ServiciosDominio | `Armar` | Calcula margen, subtotales por tipo, resumen por proveedor y revisa que todo entre en Excel. |
| `PrecisionNumericaExcel` | Core / ServiciosDominio | `EntraExacto`, `EntraHastaElCentesimo` | Dice si un número se puede guardar en Excel sin alterarse. |
| `ContenidoExcelPresupuesto` (y `FilaExcelConcepto`, `SubtotalTipoExcel`, `ResumenProveedorExcel`) | Core / DTOs | — | Las «bandejas» con los datos ya calculados que viajan al generador. |
| `IGeneradorExcelPresupuesto` → `GeneradorExcelPresupuesto` | Core (interfaz) / Infrastructure | `Generar` | Crea el libro con ClosedXML, arma las cuatro hojas y devuelve los bytes. |
| `EstilosExcelPresupuesto` | Infrastructure | `EscribirTituloDeHoja`, `EscribirImporte`, etc. | Colores, formatos de moneda y piezas visuales que comparten las cuatro hojas. |
| `ResultadoAccionGenerarExcel` y `ResultadoGenerarExcel` | Core / DTOs | `Exito`, `Error` | Lo que devuelve el caso de uso: o el archivo y su nombre, o un estado de error con su mensaje. |
| `InyeccionDeDependencias` | Infrastructure | `AgregarInfraestructura` | Registra la consulta (una por pedido) y el generador (uno solo para toda la app, porque no guarda nada entre pedidos). |

Los métodos de `GeneradorExcelPresupuesto` que arman cada hoja son `ArmarHojaResumen`, `ArmarHojaDetalle`, `ArmarHojaMateriales` y `ArmarHojaMargen`.

---

## 10. Cómo ver todo esto funcionando

1. Entrá a un presupuesto, confirmá sus datos y llegá a *Documentos*.
2. Presioná **Generar Excel**. Se descarga `Presupuesto <código>.xlsx`.
3. Para ver el bloqueo: guardá un cambio en un concepto sin volver a confirmar. El botón se deshabilita y aparece el mensaje.

Las pruebas automáticas están en `GenerarExcelPresupuestoTests`, `PrecisionNumericaExcelTests`, `GenerarExcelPresupuestoSqlServerTests` y `ConfirmarDatosSqlServerTests.DescargaExcel` (y `.QaExcelPdf`). Qué cubren está detallado en [S4-T32](../sprints/sprint-4/s4-t32-pruebas-excel-pdf.md).

---

## 11. Qué está hecho y qué falta

**Implementado y comprobado:**

- Generación y descarga desde *Documentos* del presupuesto, con las cuatro hojas.
- Permisos por rol y responsabilidad, y bloqueo sin confirmación o con confirmación desactualizada, todo en el servidor.
- Pruebas automáticas (S4-T32, con SQL Server LocalDB).
- Descarga correcta en el entorno publicado en Azure App Service, el 14/12/2026 (ver [S4-T02](../sprints/sprint-4/s4-t02-entorno-pruebas-azure.md), sección 5).

**Pendiente o sin comprobar:**

- **Desde la pestaña Presupuesto de un proyecto (US-032 / RF-57):** todavía no existe. Hoy el único lugar para generar el Excel es *Documentos*. Cuando se implemente deberá reutilizar `GenerarExcelPresupuesto` con las mismas reglas.
- **Abrir el archivo en Microsoft Excel y revisar su presentación a mano:** pendiente según S4-T32. Las pruebas automáticas comprueban contenido y formato, pero no reemplazan mirarlo.
- **Validar el formato de la planilla con EOP (RF-37):** sigue pendiente.
- **Permisos por rol en el entorno publicado:** no se probaron ahí (solo hay un usuario Administrador); están cubiertos por pruebas automáticas.
