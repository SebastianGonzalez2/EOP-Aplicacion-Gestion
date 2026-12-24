# S5-T30 — Documentación de almacenamiento y seguridad

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 5  
**Fecha:** 24/12/2026  
**Base revisada:** `main` en `c3052da`

## 1. Objetivo

Documentar la configuración del almacenamiento privado de archivos,
los formatos admitidos, las validaciones y los mecanismos de seguridad
aplicados al acceso de documentos y PDF dentro del sistema.

Se consideran los siguientes módulos:

- Propuestas comerciales de presupuestos.
- Documentos asociados a proyectos.
- Facturas de venta.
- Facturas de compra.

Se distingue entre las funcionalidades implementadas en la versión
revisada y aquellas que todavía se encuentran pendientes de integración
o verificación.

## 2. Arquitectura de almacenamiento

El sistema utiliza Azure Blob Storage como servicio de almacenamiento
privado de archivos.

La información estructurada se conserva en SQL Server durante el
desarrollo y en Azure SQL Database en el entorno publicado.

Los archivos completos no se almacenan dentro de la base de datos
relacional. En ella se conservan los datos necesarios para identificar
cada registro y su referencia al archivo correspondiente.

Esta separación permite:

- Evitar el almacenamiento de archivos binarios en la base de datos.
- Mantener la relación entre los archivos y sus entidades.
- Centralizar la integración con el almacenamiento externo.
- Controlar el acceso a los archivos desde la aplicación.
- Evitar la exposición pública de los documentos.

La integración se encuentra encapsulada mediante el contrato
`IServicioAlmacenamiento`, definido en Core, y su implementación
`ServicioAlmacenamientoBlob`, ubicada en Infrastructure.

Los casos de uso utilizan este contrato sin depender directamente
del SDK de Azure.

## 3. Configuración de Azure Blob Storage

La configuración registrada para el entorno de desarrollo es:

| Propiedad | Configuración |
|---|---|
| Cuenta de almacenamiento | `eopstorage245` |
| Contenedor de desarrollo | `documentos-eop` |
| Contenedor del entorno de pruebas publicado | `documentos-eop-pruebas` |
| Tipo de cuenta | StorageV2 |
| Región de almacenamiento | Brazil South |
| Redundancia | ZRS |
| Nivel de acceso | Hot |
| Acceso anónimo | Deshabilitado |
| Acceso mediante claves compartidas | Deshabilitado |
| Transferencia segura | Obligatoria |
| TLS mínimo | 1.2 |
| Cifrado en reposo | Claves administradas por Microsoft |
| Acceso de red | Restringido a redes e IP autorizadas |

Estos valores corresponden a la configuración documentada en los
sprints anteriores. No se realizó una nueva inspección del portal
de Azure durante esta tarea.

### 3.1. Configuración de la aplicación

La sección `AlmacenamientoBlob` contiene las siguientes propiedades:

| Propiedad | Finalidad |
|---|---|
| `NombreCuenta` | Identifica la cuenta de almacenamiento. |
| `NombreContenedor` | Identifica el contenedor privado. |
| `UsarIdentidadAdministrada` | Determina el mecanismo de autenticación. |
| `ClientIdIdentidadAdministrada` | Identifica una identidad administrada asignada por el usuario, cuando corresponde. |
| `TenantId` | Permite especificar el tenant institucional en desarrollo. |

En desarrollo se utiliza `DefaultAzureCredential`, que permite
autenticarse mediante las credenciales de Visual Studio o Azure CLI,
entre otras compatibles.

En Azure App Service se utiliza `ManagedIdentityCredential`,
evitando almacenar claves de acceso al almacenamiento.

La identidad que accede al almacenamiento requiere el rol
`Storage Blob Data Contributor` sobre el contenedor correspondiente.

Los secretos de las integraciones no deben incluirse en archivos
versionados. Cuando corresponda, se utilizan User Secrets en desarrollo
y la configuración segura del entorno publicado.

### 3.2. Separación de identidades

La autenticación de los usuarios de EOP y la autenticación de la
aplicación ante Azure Blob Storage son independientes.

Los usuarios inician sesión mediante Microsoft Entra ID y obtienen
los permisos correspondientes a su rol dentro de EOP.

La aplicación utiliza una identidad técnica para acceder al contenedor.

Tener acceso al sistema EOP no implica disponer de acceso directo
al almacenamiento de Azure.

## 4. Organización de los archivos

Los archivos se organizan mediante prefijos dentro del contenedor:

| Prefijo | Contenido | Estado en la base revisada |
|---|---|---|
| `propuestas-comerciales/` | PDF comerciales de presupuestos | Implementado |
| `documentos-proyecto/` | Documentos asociados a proyectos | Implementado |
| `facturas-compra/` | PDF originales de facturas de compra | Implementado |
| `facturas-venta/` | PDF originales de facturas de venta | Pendiente de integración de S5-T13 |

Cada archivo recibe una referencia interna generada por el sistema,
formada por el prefijo, un identificador GUID y la extensión correspondiente.

No se utiliza directamente el nombre original como identificador
del blob.

El nombre necesario para identificar y descargar el archivo se conserva
en la base de datos.

Las operaciones de carga utilizan una condición que impide sobrescribir
un blob existente con la misma referencia.

Las descargas se realizan mediante streaming, evitando cargar
innecesariamente el archivo completo en memoria.

## 5. Formatos admitidos para documentos de proyecto

De acuerdo con RF-59, se admiten los siguientes formatos:

| Categoría | Extensiones |
|---|---|
| Documentos PDF | PDF |
| Procesadores de texto | DOC, DOCX |
| Planillas electrónicas | XLS, XLSX |
| Presentaciones | PPT, PPTX |
| Archivos de datos y texto | CSV, TXT |
| Imágenes | JPG, JPEG, PNG, HEIC, TIF, TIFF |
| Planos y diseños técnicos | DWG, DXF |

Se admiten 17 extensiones en total.

### 5.1. Validaciones de carga

El sistema verifica del lado del servidor:

- Existencia del proyecto.
- Autorización del usuario.
- Selección de un tipo documental existente.
- Presencia del archivo.
- Extensión incluida entre las admitidas.
- Archivo no vacío.
- Tamaño máximo de 100 MB por archivo.
- Nombre de archivo de hasta 255 caracteres.

El límite implementado equivale a 104.857.600 bytes.

El tipo de contenido MIME se determina en el servidor a partir
de la extensión admitida, sin confiar en el valor informado por
el navegador.

Las extensiones se comparan sin distinguir mayúsculas y minúsculas.

La validación de documentos genéricos se basa en la extensión
y las condiciones mencionadas. No constituye una inspección
completa del contenido ni un análisis antivirus.

### 5.2. Tipos documentales

Los tipos actualmente disponibles son:

- Plano.
- Contrato.
- Informe.
- Fotografía.
- Otro.

Estos tipos constituyen un catálogo fijo y no pueden ser administrados
libremente por los usuarios desde la aplicación.

La lista es provisoria y permanece pendiente de validación definitiva
con EOP, conforme a RF-59.

## 6. Consulta, previsualización y descarga

Los documentos pueden consultarse desde la ficha del proyecto
al que pertenecen.

La información presentada incluye:

- Nombre del archivo.
- Tipo documental.
- Fecha de subida.
- Usuario que realizó la carga.
- Tamaño del archivo.

Se permite combinar la búsqueda por nombre con los filtros por
tipo documental y fecha de subida.

La fecha de subida se conserva en UTC y las consultas por día
consideran la zona horaria de Uruguay.

### 6.1. Formatos con vista previa

| Formato | Vista previa | Descarga |
|---|---|---|
| PDF | Sí | Sí |
| JPG/JPEG | Sí | Sí |
| PNG | Sí | Sí |
| Demás formatos admitidos | No | Sí |

La restricción de formatos para vista previa también se verifica
del lado del servidor.

Los usuarios no reciben una URL pública ni la referencia interna
del blob para acceder al archivo.

La aplicación recupera el archivo desde Azure después de comprobar
los permisos y su pertenencia al proyecto solicitado.

Las acciones de consulta y descarga de documentos utilizan:

- Respuestas que solicitan al navegador no almacenar el archivo en caché.
- Encabezado `X-Content-Type-Options: nosniff`.
- Disposición `inline` para la previsualización.
- Descarga con el nombre del archivo correspondiente.

Solicitar un documento mediante un identificador perteneciente a otro
proyecto no permite acceder al archivo.

## 7. Almacenamiento de propuestas comerciales

Las propuestas comerciales se cargan exclusivamente en formato PDF.

Se verifica la extensión, la presencia de la cabecera `%PDF-`,
el marcador de finalización `%%EOF` y la estructura del documento
mediante el validador de PDF.

La carga se encuentra condicionada a:

- Permisos del usuario sobre el presupuesto.
- Estado que permita su edición.
- Datos económicos confirmados y actualizados.
- Existencia de un PDF válido.

El Operador puede cargar la propuesta comercial cuando es responsable
del presupuesto. Supervisor y Administrador pueden realizar la
operación sobre los presupuestos que cumplen las condiciones funcionales.

La consulta del PDF implementada para el flujo de envío comercial
está restringida a Supervisor y Administrador, con un presupuesto
en revisión interna y una propuesta comercial vigente.

La sustitución de una propuesta genera una referencia nueva y actualiza
la asociación del presupuesto, sin sobrescribir el archivo anterior.

No se implementa un historial funcional de versiones de propuestas.

La consulta documental del presupuesto asociado directamente desde
la ficha del proyecto, prevista en RF-57, todavía no se encuentra
completamente implementada en la base revisada.

## 8. Almacenamiento de PDF de facturas

Las facturas de venta y compra deben conservar obligatoriamente
su PDF original en almacenamiento privado.

El PDF se mantiene asociado a la factura correspondiente y no se
incorpora automáticamente a los documentos genéricos del proyecto.

Los datos del comprobante se ingresan manualmente.

No se utiliza OCR ni extracción automática de información.

Las validaciones implementadas para los PDF de facturas comprueban:

- Presencia del archivo.
- Archivo no vacío y legible.
- Extensión PDF.
- Cabecera y marcador de finalización válidos.
- Estructura interna del PDF.
- Nombre del archivo de hasta 250 caracteres.

El límite de 100 MB definido en RF-59 corresponde a los documentos
genéricos de proyecto y no debe interpretarse automáticamente como
un límite funcional aprobado para todos los formularios de PDF.

En la base revisada se encuentra implementado el guardado seguro
de facturas de compra.

El formulario y las validaciones de facturas de venta están implementados.
Su guardado definitivo corresponde a S5-T13, cuya integración está pendiente.

La consulta y descarga de los PDF originales de las facturas,
previstas en RF-83, permanecen pendientes de implementación en
la versión revisada.

## 9. Control de acceso por rol

El sistema utiliza los tres roles fijos definidos en RF-73:

- Administrador.
- Supervisor.
- Operador.

### 9.1. Matriz de permisos documentales

| Operación | Administrador | Supervisor | Operador |
|---|---|---|---|
| Consultar documentos de proyecto | Sí | Sí | Sí |
| Previsualizar y descargar documentos | Sí | Sí | Sí |
| Cargar documentos | Sí | Sí | Solo si es responsable o participante |
| Eliminar documentos de proyecto | Sí | Sí | No |
| Cargar propuesta comercial | Sí | Sí | Solo si es responsable |
| Consultar PDF para el envío comercial | Sí | Sí | No |
| Registrar facturas | Sí | Sí | No |
| Consultar facturas y sus PDF originales | Sí | Sí | Sí |
| Eliminar facturas | Sí | Sí | No |

La matriz representa los permisos funcionales aprobados y está sujeta
a las condiciones de cada operación.

La consulta documental general de proyectos se encuentra habilitada
para los tres roles, sin exigir que el Operador sea participante
para consultar o descargar.

Las restricciones de responsabilidad o participación se aplican
a la carga de documentos por parte del Operador.

La eliminación lógica de documentos genéricos y la entrega de PDF
originales de facturas son funcionalidades pendientes en la base
revisada, aunque sus permisos ya están definidos en los requerimientos.

### 9.2. Controles del servidor

La aplicación comprueba los permisos independientemente de las
opciones visibles en la interfaz.

Los mecanismos utilizados incluyen:

- Autenticación mediante Microsoft Entra ID.
- Verificación del usuario habilitado.
- Autorización por rol.
- Validación de responsabilidad o participación.
- Comprobación de pertenencia de los registros al proyecto.
- Protección antifalsificación en las operaciones POST correspondientes.

Ocultar un botón no se considera una medida suficiente de seguridad.

No se permiten excepciones individuales a la matriz de permisos.

## 10. Eliminación lógica y conservación de archivos

Conforme a RF-61 y RF-78, la eliminación de documentos de proyecto
y facturas debe realizarse de forma lógica.

El registro y su archivo original deben conservarse de forma privada,
aunque dejen de aparecer en las consultas activas.

La eliminación lógica de facturas se encuentra implementada mediante
el caso de uso `EliminarFactura`.

La operación requiere autorización y confirmación explícita.
No invoca al servicio de almacenamiento para borrar el PDF original.

En cambio, la eliminación lógica de documentos genéricos de proyecto
todavía no se encuentra implementada en la base revisada.

El método `EliminarNoRegistradoAsync` del servicio de almacenamiento
tiene una finalidad diferente: compensar una carga que no llegó
a registrarse correctamente en la base de datos.

No debe utilizarse para eliminar archivos correspondientes a
registros dados de baja lógicamente.

## 11. Consistencia y manejo de errores

Las operaciones que requieren guardar un archivo y asociarlo a
un registro realizan primero la carga a Blob Storage y después
la persistencia de los datos estructurados.

Este orden evita registrar deliberadamente una operación definitiva
sin disponer de su archivo.

En la carga de documentos y propuestas comerciales, si el archivo
se guarda pero no puede confirmarse su asociación en la base,
se informa el error y se registra la referencia para su revisión.

En el guardado de facturas de compra se contempla la eliminación
compensatoria del PDF cuando se confirma que la factura no quedó
registrada.

Si no se puede determinar el resultado de la persistencia,
el PDF se conserva para evitar eliminar un archivo que podría
estar asociado a una factura registrada.

Azure Blob Storage y SQL Server son sistemas independientes.
Por lo tanto, estos mecanismos no constituyen una transacción
atómica distribuida entre ambos servicios.

Ante problemas de configuración, permisos o disponibilidad
del almacenamiento, la aplicación informa el error mediante
mensajes comprensibles.

Las funcionalidades que no dependen de Azure Blob Storage
pueden continuar operando.

Los registros técnicos permiten diagnosticar los errores sin
exponer contraseñas, tokens, contenido de documentos ni otros
datos sensibles.

## 12. Protección y recuperación de archivos

La configuración de infraestructura documentada contempla:

- Blob Soft Delete con retención de 14 días.
- Container Soft Delete con retención de 14 días.
- Versionado de blobs.
- Política de ciclo de vida para eliminar versiones anteriores
  creadas hace más de 14 días.

La política de ciclo de vida no está destinada a eliminar
los blobs actuales.

Estos mecanismos proporcionan protección frente a determinadas
eliminaciones y modificaciones accidentales.

No constituyen una copia de seguridad independiente de la cuenta
de almacenamiento ni un historial funcional de documentos.

Conforme a RNF-7 y RNF-8, deberá comprobarse la configuración
vigente y realizarse una prueba controlada de recuperación
antes de la puesta en producción.

## 13. Verificaciones y evidencias

La documentación existente registra las siguientes comprobaciones:

| Referencia | Verificación |
|---|---|
| S2-T03 | Guardado y recuperación de un archivo contra Azure Blob Storage real. |
| S4-T14 | Carga de una propuesta comercial en almacenamiento privado real. |
| S4-T02 | Identidad administrada, carga, consulta, descarga y rechazo de acceso anónimo en el entorno publicado. |
| S5-T24 | Revisión de integridad, seguridad y permisos mediante pruebas automatizadas. |
| S5-T25 | Pruebas de formatos, límite de tamaño, filtros, previsualización y descarga. Pendiente de integración. |

Las pruebas automatizadas permiten comprobar el comportamiento
de la aplicación utilizando almacenamiento simulado.

Sus resultados no acreditan por sí solos la conectividad,
los permisos ni la configuración vigente de Azure.

Durante esta tarea no se realizaron nuevas operaciones contra
el almacenamiento real ni cambios en la infraestructura.

## 14. Pendientes identificados

- Validar con EOP la lista definitiva de tipos documentales.
- Integrar el guardado seguro de facturas de venta (S5-T13).
- Completar la eliminación lógica de documentos de proyecto.
- Completar el acceso documental del presupuesto desde el proyecto.
- Implementar la consulta y descarga segura de PDF de facturas.
- Integrar las pruebas adicionales de S5-T25.
- Verificar las operaciones documentales y de facturación contra
  el entorno real de Azure cuando se disponga de acceso.
- Comprobar la recuperación controlada de archivos antes
  de la puesta en producción.

## 15. Trazabilidad

| Requerimiento | Aspecto documentado |
|---|---|
| RF-44 | Almacenamiento de propuestas comerciales. |
| RF-57 | Consulta documental del presupuesto asociado. |
| RF-59 | Carga de documentos de proyecto. |
| RF-60 | Consulta, filtros, previsualización y descarga. |
| RF-61 | Eliminación lógica de documentos. |
| RF-73 | Roles y restricciones de acceso. |
| RF-77 y RF-104 | Registro de facturas y PDF originales. |
| RF-78 | Eliminación lógica de facturas. |
| RF-83 | Consulta y descarga de PDF de facturas. |
| RNF-2 y RNF-3 | Autenticación y protección de credenciales. |
| RNF-4 | Autorización del lado del servidor. |
| RNF-5 | Protección de documentos privados. |
| RNF-6 | Almacenamiento fuera de la base de datos. |
| RNF-7 y RNF-8 | Protección y recuperación de información. |
| RNF-9 | Comunicación segura mediante HTTPS. |
| RNF-10 y RNF-18 | Validaciones del lado del servidor. |
| RNF-11 | Protección de secretos. |
| RNF-12 | Registro de errores. |
| RNF-13 | Tolerancia a fallos de servicios externos. |

## 16. Referencias

- [AGENTS.md](../../../AGENTS.md)
- [Requerimientos funcionales](../../requerimientos/requerimientos-funcionales.md)
- [Requerimientos no funcionales](../../requerimientos/requerimientos-no-funcionales.md)
- [Historias de usuario](../../historias-de-usuario/user-stories.md)
- [Configuración de Azure Blob Storage](../../infraestructura/azure-blob-storage.md)
- [S4-T02 — Entorno de pruebas en Azure](../sprint-4/s4-t02-entorno-pruebas-azure.md)
- [S4-T14 — Prueba manual de almacenamiento privado](../sprint-4/s4-t14-prueba-manual-almacenamiento-privado.md)
- [S5-T23 — Revisión del modelo documental y facturación](s5-t23-revision-modelo-documental-facturacion.md)
- [S5-T24 — Revisión de integridad y seguridad](s5-t24-revision-integridad-seguridad.md)

## 17. Conclusión

Se documentaron la configuración del almacenamiento, los formatos
admitidos, las validaciones, los permisos de acceso y los mecanismos
de conservación y protección de archivos.

La documentación distingue las funcionalidades implementadas de
los requerimientos pendientes de desarrollo, integración o
verificación en Azure.

Esta tarea no introduce modificaciones en el código de producción,
la base de datos ni los recursos de infraestructura.