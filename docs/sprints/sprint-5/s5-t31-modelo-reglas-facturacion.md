# S5-T31 — Documentación del modelo y reglas de facturación

**Proyecto:** EOP — Sistema de Gestión

**Sprint:** 5

**Fecha:** 24/12/2026

**Base revisada:** `main` en `c3052da`

**Actualización del 26/12/2026:** La PR #205, correspondiente al
guardado seguro de facturas de venta (S5-T13), fue integrada en main.
Las referencias a su integración pendiente corresponden al estado
del repositorio al momento de la revisión del 24/12/2026.

## 1. Objetivo

Documentar el modelo de datos y las reglas de negocio correspondientes
al registro, validación, almacenamiento, consulta y eliminación lógica
de las facturas de venta y compra.

Se busca mantener la trazabilidad entre los requerimientos aprobados
y las decisiones adoptadas durante la implementación del Sprint 5.

El documento distingue las funcionalidades implementadas en la base
revisada de aquellas pendientes de integración o desarrollo.

## 2. Alcance funcional

El módulo de facturación contempla dos categorías independientes:

- Facturas de venta emitidas por EOP a sus clientes.
- Facturas de compra emitidas por proveedores a EOP.

Ambas categorías se administran desde la ficha del proyecto al que
pertenecen.

El registro se realiza de forma manual y requiere adjuntar el PDF
original del comprobante.

No se incluyen las siguientes funcionalidades:

- OCR o extracción automática de datos.
- Generación de comprobantes fiscales.
- Registro de pagos, cobros, saldos o adelantos.
- Edición de facturas previamente registradas.
- Reasignación de facturas entre proyectos.
- Restauración de facturas eliminadas.
- Alta de proveedores desde formularios de facturación.

## 3. Modelo de datos

El modelo se encuentra organizado mediante dos entidades independientes:

- `FacturaVenta`.
- `FacturaCompra`.

Ambas entidades se encuentran en:

`src/EOP.Gestion.Core/Entidades/Facturacion/`

### 3.1. Propiedades comunes

| Propiedad | Tipo | Descripción |
|---|---|---|
| Id | int | Identificador interno de la entidad. |
| Codigo | string | Código interno visible generado por el sistema. |
| NumeroCorrelativo | int | Número utilizado para generar el código. |
| ProyectoId | int | Proyecto al que pertenece la factura. |
| TipoComprobante | enum | Tipo de comprobante fiscal. |
| FechaEmision | DateOnly | Fecha de emisión del comprobante. |
| Serie | string | Serie normalizada del comprobante. |
| NumeroReal | string | Número real normalizado del comprobante. |
| Importe | decimal | Importe original positivo. |
| Moneda | enum | Moneda original del comprobante. |
| RutEmisor | string | RUT histórico del emisor. |
| CotizacionAplicada | decimal? | Valor histórico de la cotización utilizada. |
| FechaCotizacionAplicada | DateOnly? | Fecha efectiva de publicación de la cotización. |
| ReferenciaPdf | string | Referencia interna al archivo privado. |
| NombrePdf | string | Nombre del PDF original. |
| Eliminada | bool | Indicador de eliminación lógica. |

### 3.2. Factura de venta

Además de las propiedades comunes, conserva:

| Propiedad | Descripción |
|---|---|
| ClienteId | Identificador del cliente asociado a la factura. |
| RutReceptor | RUT histórico del cliente receptor. |

El emisor de la factura es EOP.

El receptor corresponde al cliente asociado al proyecto desde
el que se inicia el registro.

Los RUT del emisor y receptor se conservan como datos propios
de la factura.

### 3.3. Factura de compra

Además de las propiedades comunes, conserva:

| Propiedad | Descripción |
|---|---|
| ProveedorId | Identificador del proveedor emisor. |

El emisor corresponde al proveedor seleccionado durante el registro.

El receptor es EOP y su RUT se obtiene de la configuración del
sistema para validar la operación.

En el modelo de compras se conserva como dato histórico propio
el RUT emisor del proveedor, conforme a RF-104.

El RUT receptor de EOP no se almacena como una propiedad
independiente de `FacturaCompra`.

### 3.4. Relaciones entre entidades

| Entidad principal | Entidad relacionada | Cardinalidad |
|---|---|---|
| Proyecto | FacturaVenta | Uno a muchos |
| Proyecto | FacturaCompra | Uno a muchos |
| Cliente | FacturaVenta | Uno a muchos |
| Proveedor | FacturaCompra | Uno a muchos |

Cada factura pertenece obligatoriamente a un único proyecto.

Las facturas de venta mantienen su relación con el cliente original.

Las facturas de compra mantienen su relación con el proveedor original.

Las claves foráneas utilizan `DeleteBehavior.Restrict`, evitando
la eliminación en cascada de registros relacionados.

Una factura puede registrarse en un proyecto que no tenga un
presupuesto asociado, siempre que cumpla las restantes condiciones.

## 4. Tipos de comprobante

Los comprobantes admitidos se encuentran definidos en el enum
`TipoComprobante`.

| Tipo de comprobante | Código DGI | Efecto económico |
|---|---|---|
| e-Factura | 111 | Suma |
| e-Ticket | 101 | Suma |
| Nota de crédito de e-Factura | 112 | Resta |
| Nota de crédito de e-Ticket | 102 | Resta |
| Nota de débito de e-Factura | 113 | Suma |
| Nota de débito de e-Ticket | 103 | Suma |

Los seis tipos son fijos y compartidos por las facturas
de venta y compra.

No se permite crear, modificar ni eliminar tipos de comprobante
desde la aplicación.

El usuario selecciona el tipo manualmente y puede corregirlo
antes de confirmar el registro.

El tipo no se obtiene automáticamente del contenido del PDF.

## 5. Identificadores internos

El sistema utiliza dos secuencias independientes:

- `SecuenciaFacturasVenta`.
- `SecuenciaFacturasCompra`.

Los códigos se generan mediante:

- `GeneradorCodigoFacturaVenta`.
- `GeneradorCodigoFacturaCompra`.

### 5.1. Formato de facturas de venta

- FV-0001
- FV-0002
- FV-9999
- FV-10000

### 5.2. Formato de facturas de compra

- FC-0001
- FC-0002
- FC-9999
- FC-10000

Los correlativos son globales dentro de cada categoría.

No se reinician por año, proyecto, cliente o proveedor.

Las secuencias de venta y compra son independientes entre sí.

El número se obtiene mediante una secuencia de SQL Server,
evitando que dos operaciones concurrentes reciban el mismo
correlativo.

Los códigos y números correlativos tienen índices únicos
independientes del estado de eliminación de la factura.

Si una operación obtiene un correlativo y luego falla, puede
existir un salto en la numeración.

El código interno no sustituye al número real del comprobante.

## 6. Validaciones generales

Las validaciones se realizan del lado del servidor y no dependen
exclusivamente de las restricciones de los formularios.

Las reglas comunes se concentran en `ValidadorDatosFacturaVenta`,
reutilizado para las facturas de compra.

| Campo | Validación |
|---|---|
| TipoComprobante | Obligatorio y perteneciente al enum definido. |
| FechaEmision | Obligatoria. |
| Serie | Obligatoria luego de normalizar y hasta 200 caracteres. |
| NumeroReal | Obligatorio luego de normalizar y hasta 200 caracteres. |
| Importe | Obligatorio y estrictamente mayor que cero. |
| Moneda | Obligatoria y limitada a UYU o USD. |
| PDF original | Obligatorio, legible y válido. |

### 6.1. Precisión de importes

El importe se almacena con precisión `decimal(28,10)`.

La capacidad corresponde a:

- Hasta 18 dígitos enteros.
- Hasta 10 posiciones decimales.

El importe máximo admitido es:

`999999999999999999.9999999999`

Los valores que requieran redondear el importe original para su
almacenamiento se rechazan.

Las notas de crédito también deben conservar importes positivos.

El signo negativo correspondiente a una nota de crédito se aplica
únicamente al calcular su contribución económica.

### 6.2. Monedas admitidas

El enum `Moneda` define los siguientes valores:

| Moneda | Valor almacenado |
|---|---|
| UYU — Pesos uruguayos | 1 |
| USD — Dólares estadounidenses | 2 |

No se admiten monedas adicionales ni valores fuera del enum.

Se conserva siempre la moneda original del comprobante.

## 7. Validaciones específicas de venta

El caso de uso `ValidarFacturaVenta` controla las reglas comunes
y específicas del registro de ventas.

El proyecto debe existir.

El cliente se obtiene automáticamente a partir del proyecto.

El RUT emisor corresponde a EOP y se obtiene mediante
`DatosFiscalesEop`.

El RUT receptor corresponde al cliente del proyecto.

Los datos automáticos no se toman como válidos por el simple hecho
de que el navegador los envíe.

El servidor recupera nuevamente la información necesaria para
evitar modificaciones arbitrarias durante el envío del formulario.

Si alguno de los RUT requeridos no es válido, la operación se rechaza.

En la base revisada están disponibles el formulario y las validaciones.

El guardado definitivo de la factura de venta corresponde a
S5-T13 y se encuentra pendiente de integración.

## 8. Validaciones específicas de compra

El caso de uso `ValidarFacturaCompra` reutiliza las reglas
comunes de facturación.

Adicionalmente verifica:

- Selección obligatoria de un proveedor.
- Existencia del proveedor seleccionado.
- Validez del RUT emisor del proveedor.
- Validez del RUT receptor configurado de EOP.

El proveedor debe existir previamente en el catálogo.

No se permite registrar proveedores desde el formulario
de facturas de compra.

El RUT emisor se obtiene desde el proveedor almacenado en
la base de datos, sin confiar en valores enviados por el navegador.

El proyecto se obtiene del contexto de registro y no puede
seleccionarse libremente desde el formulario.

El guardado de facturas de compra se encuentra implementado mediante
el caso de uso `GuardarFacturaCompra`.

## 9. Validación y conservación del RUT

La validación se realiza mediante el servicio de dominio
`ValidadorRut`.

Se aplica la regla común establecida en RNF-21 y DT-04:

- Eliminación de puntos, guiones y espacios.
- Longitud de exactamente 12 dígitos.
- Prefijo comprendido entre 01 y 22.
- Número de serie distinto de 000000.
- Sufijo 001.
- Dígito verificador correcto.

La validación estructural no certifica que el contribuyente exista
o se encuentre activo ante la DGI.

Los RUT históricos se conservan en formato normalizado.

Las modificaciones posteriores de clientes o proveedores
no deben alterar el RUT histórico de una factura registrada.

No deben incluirse RUT reales en ejemplos de pruebas ni
documentación que no los requiera.

## 10. Normalización de serie y número real

La normalización se realiza mediante:

`NormalizadorIdentificacionComprobante`

Este servicio:

- Elimina espacios y otros caracteres de espacio en blanco.
- Elimina puntos.
- Elimina guiones.
- Convierte las letras a mayúsculas.
- Conserva los ceros iniciales.

Ejemplos:

| Valor ingresado | Valor normalizado |
|---|---|
| a | A |
| A-01 | A01 |
| 12.345 | 12345 |
| 12-345 | 12345 |
| 12 345 | 12345 |
| 000123 | 000123 |

La normalización se realiza antes de validar la longitud,
buscar duplicados y persistir la identificación fiscal.

Una identificación formada exclusivamente por separadores
se considera vacía y se rechaza.

Los ceros iniciales se conservan porque la serie y el número
real identifican un comprobante y no representan importes numéricos.

## 11. Control de duplicados

Las facturas de venta y compra utilizan la misma estructura
de clave fiscal:

`RUT emisor + TipoComprobante + Serie + NumeroReal`

La comparación se realiza utilizando los valores normalizados.

### 11.1. Duplicados de venta

El RUT emisor corresponde a EOP.

La búsqueda se realiza sobre todas las facturas de venta
activas, independientemente del cliente o proyecto.

### 11.2. Duplicados de compra

El RUT emisor corresponde al proveedor que emitió el comprobante.

La búsqueda utiliza el RUT histórico guardado en cada factura y
se realiza sobre todas las facturas de compra activas.

El identificador del proveedor no forma parte de la clave fiscal.

### 11.3. Independencia de las categorías

Las comprobaciones de duplicidad se realizan de forma independiente
para ventas y compras.

No se comparan comprobantes de venta con comprobantes de compra.

No forman parte de la clave de duplicidad:

- ProyectoId.
- ClienteId.
- ProveedorId.
- Fecha de emisión.
- Importe.
- Moneda.
- Código interno FV o FC.

### 11.4. Protección en base de datos

Se utilizan los siguientes índices únicos:

- `IX_FacturasVenta_ComprobanteActivo`.
- `IX_FacturasCompra_ComprobanteActivo`.

Ambos índices se encuentran filtrados mediante:

`[Eliminada] = 0`

La validación previa permite informar al usuario que el comprobante
ya existe.

El índice único constituye la protección definitiva ante operaciones
concurrentes que superen simultáneamente la comprobación previa.

El repositorio de compras controla específicamente la excepción
correspondiente a su índice de duplicidad.

El tratamiento de esa situación durante el guardado de ventas
se encuentra incluido en S5-T13, pendiente de integración.

### 11.5. Comprobantes eliminados

Una factura eliminada lógicamente no bloquea el registro de
un nuevo comprobante con la misma clave fiscal.

La nueva factura debe cumplir nuevamente todas las validaciones,
adjuntar un PDF y recibir un código interno diferente.

La operación no restaura el registro anterior.

## 12. Validación y almacenamiento del PDF

El PDF original es obligatorio en ambas categorías.

La aplicación comprueba:

- Presencia del archivo.
- Extensión PDF.
- Archivo no vacío.
- Contenido legible.
- Cabecera `%PDF-`.
- Marcador de finalización `%%EOF`.
- Estructura válida y posibilidad de abrir el documento.
- Existencia de al menos una página.
- Nombre de archivo de hasta 250 caracteres.

Las validaciones de formato y estructura comprueban que se trata
de un PDF admisible, pero no verifican automáticamente su autenticidad
fiscal ni la coincidencia de su contenido con los datos ingresados.

No se utiliza OCR ni extracción asistida.

El archivo se almacena de forma privada en Azure Blob Storage.

La base de datos conserva su referencia y nombre, sin almacenar
el contenido binario completo.

La incorporación de una factura no genera automáticamente un
documento genérico dentro de la sección Documentos del proyecto.

La configuración y seguridad del almacenamiento se desarrollan
en la documentación correspondiente a S5-T30.

## 13. Cotizaciones históricas

La cotización de referencia corresponde a pesos uruguayos
por dólar estadounidense.

La información se obtiene de datosUruguay API, que utiliza
los datos publicados por el Banco Central del Uruguay.

La cotización aplicable corresponde a la fecha de emisión
de la factura.

Cuando no existe publicación para esa fecha se utiliza
la última publicación válida anterior.

No se admiten:

- Cotizaciones posteriores a la fecha de emisión.
- Cotizaciones iguales a cero o negativas.
- Valores estimados o promedios.
- Sustituciones arbitrarias ante fallas del servicio externo.
- Valores cuya precisión no pueda conservarse correctamente.

Una falla temporal de datosUruguay no se considera ausencia
de publicación.

### 13.1. Cotización de facturas de venta

Según RF-103, los ingresos facturados se consolidan en UYU.

Por lo tanto:

| Moneda original | Cotización requerida |
|---|---|
| UYU | No requiere conversión para Ingresos facturados. |
| USD | Requiere cotización histórica para convertir a UYU. |

Esta regla corresponde al guardado desarrollado en S5-T13,
pendiente de integración en la base revisada.

### 13.2. Cotización de facturas de compra

Las facturas de compra participan tanto en el costo según
facturas de compra como en el costo real total.

El costo real total debe poder expresarse en UYU y USD.

Por este motivo, el guardado de compras obtiene una cotización
histórica tanto para facturas en UYU como para facturas en USD.

El caso de uso verifica también que la fecha de emisión no sea
posterior al día actual de Uruguay antes de obtener la cotización.

### 13.3. Persistencia de cotizaciones

Se conservan directamente en cada factura:

- `CotizacionAplicada`.
- `FechaCotizacionAplicada`.

La fecha guardada corresponde a la publicación efectivamente
utilizada, que puede ser anterior a la fecha de emisión.

La cotización se almacena con precisión `decimal(28,10)`.

No existe una tabla independiente de cotizaciones históricas
aplicadas a las facturas.

La caché temporal del servicio de cotizaciones, definida en DT-12,
no sustituye la conservación permanente del valor aplicado.

Una factura registrada no debe modificar su cotización como
consecuencia de nuevas publicaciones del dólar.

Cuando se requiere una cotización y no es posible obtener
un valor válido, se rechaza el guardado.

## 14. Reglas de cálculo económico

Las siguientes reglas corresponden a RF-103.

### 14.1. Conversión de monedas

Para una factura expresada en USD:

`Importe equivalente UYU = Importe USD × Cotización`

Para una factura expresada en UYU que requiera conversión:

`Importe equivalente USD = Importe UYU / Cotización`

Se utiliza la cotización histórica de cada comprobante.

No se convierte un total consolidado mediante una única
cotización actual.

### 14.2. Ingresos facturados

Los ingresos facturados se obtienen de las facturas de venta
activas del proyecto.

- Las e-Facturas y e-Tickets suman.
- Las notas de débito suman.
- Las notas de crédito restan.

Las facturas de compra no participan en este indicador.

### 14.3. Costo según facturas de compra

Se obtiene de las facturas de compra activas del proyecto.

Se utilizan las mismas reglas de signo según el tipo de comprobante.

Las facturas de venta no participan en este indicador.

### 14.4. Costo real total

El costo real total se define como:

`Costo según facturas de compra + Costos adicionales del proyecto`

Debe calcularse automáticamente.

No se modifica de forma manual el indicador consolidado.

### 14.5. Ejemplo de cálculo

Se consideran los siguientes comprobantes ficticios expresados en UYU:

| Tipo | Importe original | Contribución |
|---|---:|---:|
| e-Factura | 15.000 | +15.000 |
| Nota de débito | 2.000 | +2.000 |
| Nota de crédito | 3.000 | -3.000 |

Resultado económico: 14.000 UYU.

Los tres importes originales permanecen positivos.

El signo se aplica una sola vez durante el cálculo.

### 14.6. Precisión y redondeo

Los indicadores económicos deben mostrarse con dos decimales.

Se conserva la precisión intermedia y se aplica el redondeo
matemático habitual al resultado final.

El redondeo de presentación no modifica los importes originales
ni las cotizaciones históricas almacenadas.

Estas reglas definen el comportamiento funcional aprobado.
La implementación completa del Resumen económico no se encuentra
disponible en la base revisada.

## 15. Guardado seguro y consistencia

El registro definitivo debe asegurar la existencia del PDF original
y su asociación con la factura correspondiente.

El flujo general comprende:

1. Verificar los permisos del usuario.
2. Recuperar los datos automáticos desde el servidor.
3. Validar los campos ingresados.
4. Validar el PDF original.
5. Comprobar duplicados.
6. Obtener la cotización histórica cuando corresponda.
7. Guardar el PDF en almacenamiento privado.
8. Obtener el correlativo interno.
9. Persistir la factura y su referencia al PDF.
10. Informar el resultado de la operación.

El flujo se encuentra implementado para compras.

Su implementación para ventas corresponde a S5-T13.

No se debe informar un registro exitoso si la factura no quedó
correctamente confirmada.

Cuando se confirma que una factura no quedó registrada luego
de subir su PDF, se contempla la eliminación compensatoria
del archivo no asociado.

Si existe incertidumbre respecto del resultado de la persistencia,
el PDF se conserva para evitar eliminar un archivo posiblemente
asociado a una factura registrada.

La situación se registra para permitir su diagnóstico.

Este mecanismo no constituye una transacción atómica distribuida
entre SQL Server y Azure Blob Storage.

## 16. Eliminación lógica

La eliminación lógica se encuentra implementada mediante:

`EliminarFactura`

El comportamiento se rige por RF-78 y US-049.

Las facturas se crean inicialmente con `Eliminada = false`.

Cuando una eliminación es confirmada correctamente,
se actualiza la propiedad a `true`.

No se eliminan físicamente:

- El registro de la factura.
- El PDF original.
- El proyecto relacionado.
- El cliente o proveedor relacionado.
- Los importes y monedas originales.
- Los RUT históricos.
- La cotización aplicada.
- El código interno.

La operación se realiza mediante `RepositorioEliminacionFacturas`,
actualizando exclusivamente la propiedad `Eliminada`.

La actualización verifica que la factura pertenece al proyecto
solicitado y continúa activa.

Esto evita eliminar comprobantes de otros proyectos y permite
controlar eliminaciones concurrentes.

Las facturas eliminadas dejan de aparecer en los listados activos
y no bloquean nuevas altas de la misma clave fiscal.

Conforme a RF-103, tampoco deberán contribuir a los indicadores
económicos correspondientes.

No se contempla una acción de restauración.

## 17. Consulta de facturas

Las facturas se consultan desde las secciones independientes
de venta y compra de la ficha del proyecto.

La consulta se implementa mediante `ConsultarFacturasProyecto`.

Las consultas recuperan exclusivamente facturas:

- Pertenecientes al proyecto solicitado.
- Correspondientes a la categoría consultada.
- No eliminadas lógicamente.

Los resultados presentan:

- Código interno.
- Tipo de comprobante.
- Serie.
- Número real.
- Fecha de emisión.
- Nombre del cliente o proveedor.
- Importe original.
- Moneda original.

Se ordenan por fecha de emisión descendente y posteriormente
por número correlativo descendente.

El nombre mostrado del cliente o proveedor se obtiene de su
registro relacionado.

Los nombres de las contrapartes no se conservan como copias
históricas independientes dentro de las entidades de facturación.

La consulta no modifica los registros.

La consulta y descarga segura de los PDF originales, prevista
en RF-83, permanece pendiente en la base revisada.

## 18. Permisos por rol

La autorización se rige por RF-73.

| Operación | Administrador | Supervisor | Operador |
|---|---|---|---|
| Consultar facturas | Sí | Sí | Sí |
| Registrar factura de venta | Sí | Sí | No |
| Registrar factura de compra | Sí | Sí | No |
| Consultar y descargar PDF original | Sí | Sí | Sí |
| Eliminar lógicamente facturas | Sí | Sí | No |
| Editar facturas registradas | No | No | No |
| Reasignar facturas | No | No | No |
| Restaurar facturas eliminadas | No | No | No |

La matriz refleja las autorizaciones funcionales aprobadas.

Las operaciones de registro y eliminación deben verificarse
del lado del servidor.

La eliminación exige confirmación explícita.

El acceso a los PDF también deberá verificar la autorización
y correspondencia con el proyecto al implementar RF-83.

No se permiten excepciones individuales a los roles definidos.

## 19. Restricciones de integridad en base de datos

Las configuraciones de las entidades se encuentran en:

`src/EOP.Gestion.Infrastructure/Persistencia/Configuraciones/`

Archivos:

- `FacturaVentaConfiguracion.cs`.
- `FacturaCompraConfiguracion.cs`.

Se utilizan restricciones e índices para garantizar:

- Tipos de comprobante admitidos.
- Monedas válidas.
- Importes positivos.
- Correlativos positivos.
- Códigos, series y números reales no vacíos.
- Formato de 12 dígitos de los RUT almacenados.
- Referencia y nombre del PDF obligatorios.
- Coherencia entre cotización y fecha de publicación.
- Cotización positiva cuando se almacena.
- Fecha de cotización no posterior a la fecha de emisión.
- Unicidad de códigos y correlativos.
- Unicidad de la clave fiscal entre facturas activas.
- Existencia de las relaciones obligatorias.

La validación completa del RUT se realiza adicionalmente
en el servicio de dominio.

Las restricciones relativas a la cotización permiten que
una factura en UYU no conserve cotización.

Sin embargo, el caso de uso de registro de compras exige
obtenerla también en UYU debido a los requerimientos económicos
de RF-103.

Las validaciones de aplicación y las restricciones de
persistencia se complementan entre sí.

## 20. Componentes principales

| Componente | Responsabilidad |
|---|---|
| FacturaVenta | Representación de una factura de venta. |
| FacturaCompra | Representación de una factura de compra. |
| TipoComprobante | Conjunto fijo de comprobantes admitidos. |
| ValidadorDatosFacturaVenta | Validaciones comunes de los comprobantes. |
| ValidarFacturaVenta | Validaciones específicas de ventas. |
| ValidarFacturaCompra | Validaciones específicas de compras. |
| NormalizadorIdentificacionComprobante | Normalización de serie y número. |
| GeneradorCodigoFacturaVenta | Generación de códigos FV. |
| GeneradorCodigoFacturaCompra | Generación de códigos FC. |
| GuardarFacturaCompra | Coordinación del registro seguro de compras. |
| GuardarFacturaVenta | Coordinación del registro seguro de ventas. Pendiente de integración. |
| EliminarFactura | Autorización y coordinación de la eliminación lógica. |
| ConsultarFacturasProyecto | Consulta de comprobantes activos por proyecto. |
| RepositorioFacturasVenta | Persistencia, secuencia y consulta de duplicados de venta. |
| RepositorioFacturasCompra | Persistencia, secuencia y consulta de duplicados de compra. |
| RepositorioEliminacionFacturas | Actualización de la eliminación lógica. |
| IServicioAlmacenamiento | Contrato de almacenamiento privado. |
| IServicioCotizaciones | Contrato de consulta de cotizaciones. |

## 21. Estado de implementación

| Funcionalidad | Estado en la base revisada |
|---|---|
| Modelo de facturas de venta | Implementado |
| Modelo de facturas de compra | Implementado |
| Tipos de comprobante | Implementado |
| Secuencias y códigos internos | Implementado |
| Formulario de ventas | Implementado |
| Validaciones de ventas | Implementado |
| Guardado seguro de ventas | Pendiente de integración de S5-T13 |
| Formulario de compras | Implementado |
| Validaciones de compras | Implementado |
| Guardado seguro de compras | Implementado |
| Índices de duplicidad | Implementado |
| Eliminación lógica | Implementado |
| Listados separados de ventas y compras | Implementado |
| Entrega segura de PDF originales de facturas | Pendiente |
| Integración completa de contadores y accesos | Pendiente |
| Resumen económico completo | Pendiente |

La existencia de una regla documentada no implica que su
implementación se encuentre terminada.

El registro de ventas desarrollado en S5-T13 se encuentra en
revisión mediante la PR #205.

También permanece pendiente su comprobación manual contra
Azure Blob Storage real y la configuración fiscal correspondiente.

## 22. Verificaciones

Los documentos de revisión S5-T23 y S5-T24 registran las
comprobaciones anteriores sobre el modelo, integridad,
duplicidad, almacenamiento y autorización.

Durante el desarrollo de S5-T12 se registraron:

- 3.419 pruebas totales.
- 3.417 pruebas aprobadas.
- 0 pruebas fallidas.
- 2 pruebas omitidas.
- Sin cambios de modelo pendientes de migración.

Durante el desarrollo de S5-T13 se registraron:

- 3.576 pruebas totales.
- 3.574 pruebas aprobadas.
- 0 pruebas fallidas.
- 2 pruebas omitidas.
- Sin cambios de modelo pendientes de migración.

Estos resultados corresponden a las versiones evaluadas
en sus respectivas tareas.

No constituyen una nueva ejecución de pruebas de S5-T31.

Las verificaciones automatizadas de almacenamiento utilizaron
Azure Blob Storage simulado.

La comprobación manual contra Azure real y las pruebas de QA
específicas deberán completarse en las tareas correspondientes.

Esta tarea no modifica el código ni incorpora migraciones.

## 23. Trazabilidad de requerimientos

| Referencia | Aspecto documentado |
|---|---|
| RF-23 | Selección de proveedores existentes. |
| RF-73 | Roles y autorización. |
| RF-77 | Registro de facturas de venta. |
| RF-78 | Eliminación lógica de facturas. |
| RF-82 | Consulta de facturas del proyecto. |
| RF-83 | Consulta y descarga de PDF originales. |
| RF-103 | Indicadores económicos y conversiones históricas. |
| RF-104 | Registro de facturas de compra. |
| US-036 | Consulta de facturas de proyectos. |
| US-048 | Registro manual de facturas de venta. |
| US-049 | Eliminación lógica de facturas. |
| US-068 | Registro manual de facturas de compra. |
| RNF-1 | Confirmación de operaciones destructivas. |
| RNF-4 | Autorización del lado del servidor. |
| RNF-5 y RNF-6 | Archivos privados fuera de la base relacional. |
| RNF-10 y RNF-18 | Validación de datos. |
| RNF-11 y RNF-12 | Protección de secretos y registro seguro de errores. |
| RNF-13 | Tolerancia a fallos externos. |
| RNF-21 | Validación del RUT uruguayo. |
| DT-04 | Reglas de validación del RUT. |
| DT-12 | Consulta y caché de cotizaciones. |

## 24. Referencias

- [AGENTS.md](../../../AGENTS.md)
- [Requerimientos funcionales](../../requerimientos/requerimientos-funcionales.md)
- [Requerimientos no funcionales](../../requerimientos/requerimientos-no-funcionales.md)
- [Historias de usuario](../../historias-de-usuario/user-stories.md)
- [Decisiones técnicas](../../arquitectura/decisiones-tecnicas.md)
- [S5-T23 — Revisión del modelo documental y facturación](s5-t23-revision-modelo-documental-facturacion.md)
- [S5-T24 — Revisión de integridad y seguridad](s5-t24-revision-integridad-seguridad.md)
- [PR #205 — Guardado seguro de facturas de venta](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/205)

## 25. Conclusión

Se documentaron el modelo de facturación, las relaciones entre
entidades, las validaciones, las claves de duplicidad, los datos
históricos, las cotizaciones y la eliminación lógica.

La documentación conserva la separación entre facturas de venta
y compra y registra las reglas económicas aprobadas para
su incorporación a los indicadores del proyecto.

Se identificaron las funcionalidades pendientes de integración,
implementación y verificación, sin modificar el alcance aprobado.

No se realizaron cambios en el código de producción, las migraciones
ni la infraestructura del sistema.