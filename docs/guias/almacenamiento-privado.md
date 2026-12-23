# Cómo se guardan los archivos privados (Azure Blob Storage)

**Tarea:** S4-T35 — documentar el almacenamiento privado.
**Para quién es:** cualquiera que recién empieza a programar y quiere entender qué pasa cuando se sube, se mira, se descarga o se reemplaza un PDF.
**Qué cubre:** RNF-5 (documentos privados), RNF-6 (archivos fuera de la base), RNF-2 / RNF-11 (sin secretos en el código), RNF-4 (permisos en el servidor), RNF-13 (si Azure falla, la app sigue). Funcionalmente: US-016 y RF-44 (PDF de la propuesta comercial) y US-018 (consultarlo al registrar el envío).
**Estado del documento:** describe el código que hay hoy en `main` (revisado el 15/12/2026). Lo que todavía falta se avisa en la sección 12.

> Cómo se **creó y configuró** el almacenamiento en el portal de Azure (cuenta, red, retención, roles) está en [`azure-blob-storage.md`](../infraestructura/azure-blob-storage.md). Cómo quedó el entorno publicado está en [`s4-t02-entorno-pruebas-azure.md`](../sprints/sprint-4/s4-t02-entorno-pruebas-azure.md). Acá explico **cómo lo usa el código**, sin repetir eso.

---

## 1. La idea en pocas palabras

Los archivos (hoy, los PDF de las propuestas comerciales) **no van a la base de datos**. Se guardan en un lugar de Azure que es privado. En la base solo anotamos **dónde quedó** cada archivo, como cuando anotás en un papelito en qué estante guardaste un libro.

Para ver un archivo, la persona no entra a Azure: **le pide el archivo a nuestra aplicación**, la aplicación comprueba que tenga permiso, lo trae de Azure y se lo entrega.

---

## 2. Qué es Azure Blob Storage y por qué lo usamos

**Azure** es la nube de Microsoft: computadoras de Microsoft a las que nos conectamos por internet.

**Blob Storage** es el servicio de Azure para guardar archivos. «Blob» viene de *Binary Large Object*, que en criollo es «un archivo cualquiera»: un PDF, una foto, un Excel. Cada archivo se llama **blob**.

Se organiza en tres niveles, como un mueble:

| Nivel | Qué es | Cuál usamos |
|---|---|---|
| **Cuenta de almacenamiento** | El mueble entero | `eopstorage245` |
| **Contenedor** | Un cajón del mueble | `documentos-eop` (desarrollo) y `documentos-eop-pruebas` (entorno de pruebas) |
| **Blob** | Cada archivo dentro del cajón | Por ejemplo `propuestas-comerciales/61a1a285faca453db05b2b68b0899a0b.pdf` |

**¿Por qué no guardamos los PDF en la base de datos?**

- Es una regla del proyecto (RNF-6, y `AGENTS.md`: «No guardar archivos en la base de datos»). En la base quedan datos estructurados y la referencia.
- Los archivos pesan mucho más que un texto o un número. Meterlos en la base la hace más lenta, más grande y más cara.
- Blob Storage está pensado justo para esto: guardar muchos archivos grandes, con copias de seguridad, y se puede dejar **privado**.

**¿Por qué privado?** Porque las propuestas tienen precios y datos de clientes. Nadie tiene que poder abrir un PDF solo porque conoce o adivina su dirección (RNF-5). Por eso:

- El contenedor no permite acceso anónimo.
- La aplicación **nunca entrega direcciones directas a los archivos**. No hay enlaces públicos ni firmados. El navegador siempre le pide el archivo a nuestra aplicación.

---

## 3. Qué archivos guardamos hoy

| Qué | Carpeta dentro del contenedor | Estado |
|---|---|---|
| **PDF de la propuesta comercial** del presupuesto | `propuestas-comerciales/` | Implementado (S4-T14 y S4-T15) |
| Documentos de proyecto | — | Todavía no implementado |
| PDF de facturas | — | Todavía no implementado |

**Y qué NO guardamos:** el **Excel del presupuesto**. Ese se genera cada vez y no se almacena (ver [`generacion-de-excel.md`](./generacion-de-excel.md)).

El servicio de almacenamiento está hecho para que lo usen los demás casos de uso cuando existan (documentos, facturas). Por eso la carpeta la elige cada caso de uso, no el usuario.

---

## 4. Cómo se conecta nuestra aplicación con Azure

Tres ideas:

### 4.1 Una interfaz en `Core` y una clase en `Infrastructure`

Es la misma separación de siempre en este proyecto:

- **`IServicioAlmacenamiento`** (en `Core/Interfaces/Almacenamiento/`) es un **contrato**. Dice qué se puede hacer, sin decir cómo: `GuardarAsync` (guardar un archivo y devolver su referencia) y `ObtenerAsync` (traer un archivo a partir de su referencia).
- **`ServicioAlmacenamientoBlob`** (en `Infrastructure/Almacenamiento/`) es quien **cumple** el contrato hablando con Azure, usando el paquete oficial `Azure.Storage.Blobs`.

Los casos de uso solo conocen la interfaz. Así no se enteran de que existe Azure, y en las pruebas se puede cambiar por un Azure «de mentira» (`AzureBlobSimulado`).

### 4.2 Las piezas que arman la conexión

| Clase | Para qué sirve |
|---|---|
| `AlmacenamientoBlobOpciones` | Lee los datos de configuración (cuenta, contenedor, tipo de identidad) y comprueba que tengan sentido. |
| `FabricaContenedorBlob` | Con esos datos arma el `BlobContainerClient`, que es «el control remoto» del contenedor. Lo crea con una dirección HTTPS y una credencial. |
| `ServicioAlmacenamientoBlob` | Usa ese control remoto para subir y bajar archivos. |

### 4.3 Cuándo se crea

En `InyeccionDeDependencias.AgregarInfraestructura` el servicio se registra como **Singleton**: se crea **una sola vez** y se reutiliza (el cliente de Azure está pensado para eso y guarda en memoria su token de acceso). Se crea **la primera vez que alguien lo pide**, no cuando arranca la aplicación. Así, si Azure no está disponible o falta una configuración, la aplicación igual inicia y el problema aparece recién al usar archivos (RNF-13).

Los casos de uso que guardan y consultan PDF no reciben el servicio directo, sino una función (`Func<IServicioAlmacenamiento>`) que lo busca recién cuando lo necesitan. Así, ver un presupuesto no depende de que Azure esté funcionando.

---

## 5. Cómo se configura la conexión y dónde van las credenciales

### 5.1 No hay contraseñas ni claves

La cuenta de Azure tiene **desactivadas las claves compartidas**, así que no existe una «contraseña de la cuenta» para poner en ningún archivo, y tampoco usamos cadenas de conexión ni firmas (SAS).

En vez de eso, la aplicación se identifica con **Microsoft Entra ID**, como si tuviera una credencial de empleado propia. Esa identidad tiene un único permiso: el rol *Storage Blob Data Contributor*, **solo sobre el contenedor** que usa. Cuál identidad se usa depende del entorno (`FabricaContenedorBlob.CrearCredencial`):

| Entorno | Qué credencial usa | Cómo se activa |
|---|---|---|
| **Azure App Service** (publicado) | `ManagedIdentityCredential`: la **identidad administrada** de la app. Azure le da el token solo, sin que nadie guarde nada. Si fuera una identidad «asignada por el usuario» se indica su `ClientId`; si es la del propio App Service se deja vacío. | `UsarIdentidadAdministrada = true` |
| **Desarrollo** (tu computadora) | `DefaultAzureCredential`, que prueba entre otras la sesión de Visual Studio y la de Azure CLI (`az login`). Hay que haber iniciado sesión con una cuenta que tenga el rol sobre el contenedor. | `UsarIdentidadAdministrada = false` |

Si no se dice nada, `AlmacenamientoBlobOpciones.Leer` usa `UsarIdentidadAdministrada = true`, que es la opción más segura.

### 5.2 Qué se configura y dónde

La sección se llama `AlmacenamientoBlob`.

| Clave | Qué es | ¿Es secreto? | Dónde está |
|---|---|---|---|
| `NombreCuenta` | Nombre de la cuenta de almacenamiento | No | `appsettings.json` |
| `NombreContenedor` | Nombre del contenedor privado | No | `appsettings.json` (en el entorno de pruebas se pisa con `AlmacenamientoBlob__NombreContenedor` en la configuración del App Service) |
| `UsarIdentidadAdministrada` | `true` en Azure, `false` en desarrollo | No | `appsettings.json` (`true`) y `appsettings.Development.json` (`false`) |
| `ClientIdIdentidadAdministrada` | Solo si la identidad es «asignada por el usuario» | No | Configuración del App Service, si hiciera falta |
| `TenantId` | El tenant de Entra ID donde está la cuenta (el institucional), si es distinto del predeterminado de tu sesión | No es una clave, pero es de cada persona | **User Secrets** de cada desarrollador. No se versiona. |

En desarrollo, para cargar el `TenantId` en tus User Secrets:

```powershell
dotnet user-secrets set "AlmacenamientoBlob:TenantId" "<tenant-institucional>" --project src/EOP.Gestion.WebApp
```

En Azure App Service, las claves de configuración con «secciones» se escriben con doble guion bajo: `AlmacenamientoBlob__NombreContenedor` es la clave `NombreContenedor` de la sección `AlmacenamientoBlob`.

### 5.3 Por qué `AlmacenamientoBlobOpciones` valida los nombres

El nombre de la cuenta y del contenedor arman la dirección a la que se conecta la aplicación (`https://<cuenta>.blob.core.windows.net/<contenedor>`). Si tuvieran cualquier carácter raro, la aplicación podría terminar hablando con otro servidor. Por eso se exige el formato que Azure acepta (cuenta: 3 a 24 minúsculas y números; contenedor: 3 a 63 minúsculas, números y guiones). Si falta algo o es inválido, se lanza un error que dice qué falta.

### 5.4 Qué pasa con los secretos del resto de la aplicación

El almacenamiento **no necesita ningún secreto**. Lo único con secreto en la aplicación es el inicio de sesión con Entra ID (el *client secret* del registro de la aplicación). Ese se guarda en los **User Secrets** de cada desarrollador y, en el entorno publicado, en la configuración del App Service. Nunca en archivos del repositorio (RNF-2 / RNF-11). Los valores concretos no se anotan en la documentación.

---

## 6. Qué pasa cuando alguien carga un PDF

La carga arranca desde la pantalla *Documentos* del presupuesto. Es la acción `ValidarPdf` de `ConceptosPresupuestoController` (`POST`, con `[ValidateAntiForgeryToken]` y `[Authorize(Roles = "Operador,Supervisor,Administrador")]`). Después, todo lo decide el caso de uso `GuardarPdfComercialPresupuesto.EjecutarAsync`.

Los pasos, en orden. Si falla uno, se frena ahí y no se hace nada de lo que sigue:

1. **Se busca el presupuesto.** Si no existe → «El presupuesto no existe.»
2. **Se revisan los permisos** (`PermisosConceptosPresupuesto.PuedeEditar`, y otra vez contra la base con `PuedeEditarEnBaseAsync`). Puede cargar el PDF quien puede editar el presupuesto: el **Operador** solo si es el Responsable, el **Supervisor** y el **Administrador** siempre, y siempre que el presupuesto esté en un estado editable. Si no → «No tenés permiso para cargar un PDF en este presupuesto.»
3. **Los datos económicos tienen que estar confirmados y actualizados.** Porque el PDF tiene que reflejar los valores confirmados. Si no → «Primero tenés que confirmar los datos del presupuesto.» o «Confirmá nuevamente los datos del presupuesto antes de cargar el PDF.»
4. **Se valida el archivo.** Dos revisiones:
   - `ValidadorPdfPresupuesto.ObtenerError` (en `Core`): que haya archivo y no esté vacío, que se llame `.pdf`, que empiece con la firma `%PDF-` y termine con `%%EOF`. Se mira el contenido porque cambiarle el nombre a otro archivo no lo convierte en un PDF.
   - `ValidadorEstructuraPdf.ObtenerError` (en `Infrastructure`, usando la librería PDFsharp, y llamado desde el caso de uso a través de `IValidadorEstructuraPdf`): que el PDF **se pueda abrir de verdad** y tenga al menos una página.
5. **Se arma el nombre comercial** con `GenerarNombreArchivo`, según RF-44: `Pres. AAAAMMDD - Nombre del Proyecto.pdf`. La fecha es la de creación del presupuesto en hora de Uruguay. Ejemplo: `Pres. 20261214 - Prueba Azure.pdf`. Este es el nombre que verá la gente. **No es el nombre que tiene el archivo en Azure.**
6. **Se pide el servicio de almacenamiento.** Si no se puede crear (por ejemplo, falta configuración) → «El almacenamiento de archivos no está disponible.»
7. **Se sube el archivo a Azure con `GuardarAsync`.** Por dentro (`ServicioAlmacenamientoBlob`):
   - Valida los datos otra vez (carpeta, nombre, tipo de contenido y que el archivo no esté vacío).
   - **Inventa el nombre con el que se guarda:** `<carpeta>/<32 caracteres al azar>.<extensión>`. Del nombre original solo conserva la extensión. Esos 32 caracteres salen de un `Guid`, imposible de adivinar. Ejemplo: `propuestas-comerciales/61a1a285faca453db05b2b68b0899a0b.pdf`. Esa cadena es la **referencia**.
   - Lo sube con la condición «solo si todavía no existe» (`IfNoneMatch = ETag.All`): **nunca pisa otro archivo**.
   - Registra en el log la carpeta y la referencia (nunca el contenido).
   - Devuelve la referencia.
   - Si Azure falla (sin permiso, sin red, servicio caído), registra el error técnico y lanza `AlmacenamientoNoDisponibleException`. El caso de uso la atrapa y responde «No se pudo guardar el PDF. Intentá nuevamente más tarde.» Lo demás de la aplicación sigue funcionando.
8. **Se anota la referencia en SQL Server.** `RepositorioPresupuestos.AsociarPdfComercialSiPuedeEditarAsync` abre una transacción, bloquea la fila del presupuesto y **vuelve a comprobar** todo (que el usuario siga siendo el mismo, que todavía tenga permiso, que siga confirmado y actualizado y que el presupuesto no haya cambiado). Esto es porque mientras se subía el archivo pudo haber cambiado algo. Si todo sigue bien, llama a `Presupuesto.AsociarPdfComercial`, que guarda la referencia, el nombre comercial y la fecha de carga, y deja el PDF como vigente.
9. **Se avisa al usuario:** «La propuesta comercial se guardó correctamente.»

**¿Y si Azure guardó el archivo pero la base falló en el paso 8?** El archivo queda en Azure pero sin estar asociado a ningún presupuesto («archivo huérfano»). El usuario ve «No se pudo guardar la propuesta comercial. Volvé a consultar el presupuesto.» y la referencia queda anotada en el log del servidor para que alguien la pueda revisar. Se eligió ese orden (primero Azure, después la base) para que, si algo sale mal, **nunca quede en la base una referencia a un archivo que no existe**.

**Límite de tamaño:** el código no define un tamaño máximo propio para este PDF (los requerimientos de RF-44 y US-016 no lo fijan). Rige el límite predeterminado de ASP.NET Core para las solicitudes, que S4-T32 estimó en unos 28,6 MB. Es una decisión que queda para el equipo y EOP; no se agregó una regla inventada.

---

## 7. Qué pasa cuando alguien reemplaza un PDF

**Es exactamente la misma operación que cargar** (S4-T15). Si el presupuesto ya tenía PDF, el nuevo lo sustituye. Tiene las mismas condiciones: permisos, datos confirmados y actualizados, y las mismas validaciones.

Lo que cambia es lo que queda:

- **Se sube un archivo nuevo con un nombre aleatorio nuevo.** El anterior **no se toca ni se borra de Azure**.
- **En SQL Server se pisa la referencia** con la del archivo nuevo, y también el nombre y la fecha de carga. El PDF vuelve a quedar **vigente**.
- **No se guarda historial.** Para la aplicación, el PDF viejo deja de existir: ya no hay ninguna referencia que apunte a él. En Azure sigue ocupando lugar, pero la aplicación no lo ofrece en ninguna pantalla.
- **Si algo falla antes de terminar**, el PDF anterior sigue asociado al presupuesto y sin cambios. Como cada subida crea un archivo nuevo, no hay forma de «romper» el viejo.

**¿Qué es «vigente»?** El PDF es la propuesta con los valores confirmados. Si después de cargarlo se guardan modificaciones en el presupuesto, queda **desactualizado** (`PdfComercialDesactualizado = true`): no se borra, pero deja de servir hasta que se cargue uno nuevo. Confirmar de nuevo los datos no lo vuelve vigente por sí solo. La regla está en `Presupuesto.PdfComercialVigente` (tiene PDF y no está desactualizado), y los pasos siguientes, como enviar a revisión interna, la usan.

---

## 8. Qué pasa cuando alguien consulta o descarga un PDF

Hoy se hace desde la pantalla **Registrar envío**, que tiene dos botones: «Consultar PDF» (se abre en una pestaña nueva) y «Descargar PDF». Los dos llaman a la acción `ConsultarPdfComercial` de `ConceptosPresupuestoController`, con `descargar = false` o `true`.

Esa acción es un `GET` con `[Authorize(Roles = "Supervisor,Administrador")]`: **un Operador no puede consultar el PDF**, aunque sea el Responsable del presupuesto. Después, el caso de uso `ConsultarPdfComercialPresupuesto.EjecutarAsync`:

1. **Revisa los permisos** (`PuedeRegistrarEnvio`: Supervisor o Administrador activo). Si no → acceso denegado.
2. **Busca el presupuesto.** Si no existe → 404.
3. **Revisa las condiciones** con `ReglasEnvioPresupuesto.ObtenerMotivoDeRechazo`: el presupuesto tiene que estar en **Para revisión interna** y tener un **PDF vigente**. Si no → 409 con el motivo.
4. **Pide el servicio de almacenamiento** recién ahora, después de todas las comprobaciones.
5. **Saca la referencia de la base de datos** (`presupuesto.ReferenciaPdfComercial`). **Nunca la recibe del navegador.** El navegador solo manda el id del presupuesto.
6. **Trae el archivo con `ObtenerAsync`.** Por dentro: comprueba que la referencia tenga la forma exacta que genera `GuardarAsync` (si no, se rechaza), y descarga el archivo **en streaming**, es decir, se va leyendo de a poquito en vez de cargar todo en la memoria del servidor. Si Azure responde que el archivo no existe, devuelve `null` y el usuario ve 404 con «No se encontró el PDF comercial en el almacenamiento.» (sin mostrar la referencia). Si Azure falla por otro motivo, es el mismo `AlmacenamientoNoDisponibleException`.
7. **El Controller responde:**
   - Con `descargar = true`: el PDF como archivo adjunto, con el **nombre comercial** (`NombrePdfComercial`).
   - Con `descargar = false`: el PDF en línea, para que el navegador lo muestre.
   - En ambos casos: tipo `application/pdf`, el encabezado `X-Content-Type-Options: nosniff` (para que el navegador no «adivine» que es otra cosa) y `NoStore` (para que no guarde una copia).

Si hay un error inesperado, se registra solo el tipo de error y un id de solicitud, y el usuario ve «No se pudo recuperar la propuesta comercial. Intentá nuevamente.»

---

## 9. Cómo evitamos que alguien sin autorización acceda a los archivos

Hay varias capas, una detrás de otra. Si una fallara, las demás siguen protegiendo.

| Capa | Qué hace | Dónde está |
|---|---|---|
| **El contenedor es privado** | Azure rechaza cualquier pedido anónimo. Se comprobó: un pedido sin credenciales a un archivo respondió `PublicAccessNotPermitted` (11/11/2026) y a un listado del contenedor `AuthorizationFailure` (14/12/2026). | Configuración de Azure |
| **Sin claves compartidas** | No hay clave que se pueda filtrar o copiar. | Configuración de Azure |
| **Solo entra la identidad de la aplicación** | Con permiso solo sobre el contenedor que usa, y sin permisos sobre el resto de la cuenta. | Roles (RBAC) en Azure |
| **Red restringida** | El firewall de la cuenta solo deja pasar direcciones autorizadas (la del equipo de desarrollo y las de salida del App Service). | Configuración de Azure; ver [S4-T02](../sprints/sprint-4/s4-t02-entorno-pruebas-azure.md) |
| **Todo por HTTPS** | La dirección siempre empieza con `https://` (RNF-9). | `FabricaContenedorBlob.Crear` |
| **No hay enlaces a los archivos** | La aplicación nunca entrega una URL de Azure. El archivo siempre pasa por ella. | `IServicioAlmacenamiento` (solo guarda y trae) |
| **Permisos en el servidor** | Rol, responsabilidad sobre el presupuesto, estado del presupuesto y vigencia del PDF se comprueban en el caso de uso, no en la pantalla (RNF-4). Ocultar un botón no alcanza. | `GuardarPdfComercialPresupuesto`, `ConsultarPdfComercialPresupuesto` |
| **La referencia nunca viene del navegador** | Sale de la base de datos. Nadie puede pedir un archivo ajeno cambiando un valor en la dirección. | `ConsultarPdfComercialPresupuesto` |
| **La referencia se valida** | Tiene que tener exactamente la forma `carpeta/32 hexadecimales.extensión`. Las carpetas no admiten barras ni puntos, así que nadie puede «salirse» de su carpeta con algo como `../`. | `ServicioAlmacenamientoBlob.ValidarReferencia` |
| **Nombres imposibles de adivinar** | Los 32 caracteres salen de un `Guid`. El nombre que eligió el usuario nunca llega a Azure. | `CrearReferenciaNueva` |
| **No se sobrescribe** | La condición `IfNoneMatch` impide pisar un archivo existente. | `GuardarAsync` |
| **Errores y logs sin datos sensibles** | Se registra el tipo de error, el estado HTTP y el código de Azure. Nunca el contenido del archivo, tokens ni el mensaje completo de la excepción. Al usuario le llega un mensaje genérico (RNF-12 / RNF-13). | `ConvertirFalla` |
| **El navegador no se queda con copias** | `NoStore` y `nosniff`. | `ConsultarPdfComercial` |

---

## 10. Qué se guarda en SQL Server y qué en Azure Blob Storage

| | SQL Server | Azure Blob Storage |
|---|---|---|
| **Qué guarda** | Datos y referencias | El archivo en sí (los bytes del PDF) |
| **Del PDF comercial** | Tabla `Presupuestos`:<br>• `ReferenciaPdfComercial`: dónde está el archivo (`propuestas-comerciales/<32 caracteres>.pdf`)<br>• `NombrePdfComercial`: el nombre que ve la gente (`Pres. AAAAMMDD - …`)<br>• `FechaCargaPdfComercial`: cuándo se cargó, en UTC<br>• `PdfComercialDesactualizado`: si perdió vigencia | Un blob con el contenido, guardado con tipo `application/pdf` |
| **Nunca guarda** | El PDF, ni sus bytes, ni una URL | Datos del presupuesto, ni quién lo cargó |

Detalles:

- `ReferenciaPdfComercial` y `NombrePdfComercial` admiten hasta 250 caracteres.
- Una restricción de la base (`CK_Presupuestos_PdfComercialCompleto`) obliga a que la referencia y el nombre vayan juntos: o están los dos o no está ninguno.
- La referencia es lo único que une los dos mundos. Si se perdiera, no habría forma de encontrar el archivo en Azure.
- El nombre en Azure y el que ve la gente son **distintos a propósito**: el de Azure es aleatorio y seguro, y el otro es el que RF-44 pide para los usuarios.
- Como los documentos se «eliminan» de forma lógica en este sistema, el archivo original **se conserva** en Azure (`AGENTS.md`). El único borrado de `IServicioAlmacenamiento`, `EliminarNoRegistradoAsync`, es para deshacer la subida de un archivo que no llegó a registrarse en la base; hoy lo usan las facturas de compra (S5-T17).

---

## 11. Qué clases y métodos participan

| Clase / archivo | Capa | Método principal | Qué hace |
|---|---|---|---|
| `ConceptosPresupuestoController` | WebApp | `ValidarPdf`, `ConsultarPdfComercial` | Reciben el pedido, comprueban que haya un usuario activo y traducen el resultado del caso de uso a una respuesta. No contienen reglas de negocio. |
| `GuardarPdfComercialPresupuesto` | Core / CasosDeUso | `EjecutarAsync`, `GenerarNombreArchivo` | Carga y sustitución del PDF. Revisa permisos y confirmación, valida el archivo, lo sube y asocia la referencia. |
| `ConsultarPdfComercialPresupuesto` | Core / CasosDeUso | `EjecutarAsync` | Revisa permisos y condiciones, saca la referencia de la base y trae el archivo. |
| `ValidadorPdfPresupuesto` | Core / ServiciosDominio | `ObtenerError` | Revisa nombre, extensión, firma `%PDF-` y marcador `%%EOF`. |
| `IValidadorEstructuraPdf` → `ServicioValidacionEstructuraPdf` → `ValidadorEstructuraPdf` | Core (interfaz) / Infrastructure | `ObtenerError` | Abre el PDF con PDFsharp para comprobar que se puede leer y tiene páginas. |
| `PermisosConceptosPresupuesto` | Core / ServiciosDominio | `PuedeEditar`, `PuedeRegistrarEnvio` | Quién puede cargar y quién puede consultar el PDF. |
| `ReglasEnvioPresupuesto` | Core / ServiciosDominio | `ObtenerMotivoDeRechazo` | Estado «Para revisión interna» y PDF vigente. |
| `Presupuesto` | Core / Entidades | `AsociarPdfComercial`, `MarcarPdfComercialDesactualizado`, `PdfComercialVigente` | Guarda la referencia y el nombre, y lleva la cuenta de si el PDF sigue vigente. |
| `IRepositorioPresupuestos` → `RepositorioPresupuestos` | Core (interfaz) / Infrastructure | `AsociarPdfComercialSiPuedeEditarAsync` | Anota la referencia en SQL Server dentro de una transacción, volviendo a comprobar las condiciones. |
| `IServicioAlmacenamiento` | Core / Interfaces | `GuardarAsync`, `ObtenerAsync` | El contrato: guardar un archivo y traerlo. |
| `ArchivoParaGuardar`, `ArchivoDescargado` | Core / DTOs | — | Lo que se le entrega al servicio para guardar, y lo que devuelve al traer. |
| `AlmacenamientoNoDisponibleException` | Core / Comun | — | La falla técnica de Azure, sin tipos de Azure, para que los casos de uso la atrapen sin depender de Azure. |
| `ServicioAlmacenamientoBlob` | Infrastructure | `GuardarAsync`, `ObtenerAsync`, `CrearReferenciaNueva`, `ValidarReferencia`, `ConvertirFalla` | Habla con Azure: sube, descarga, inventa y valida referencias, traduce los errores. |
| `FabricaContenedorBlob` | Infrastructure | `Crear` | Arma el cliente del contenedor y elige la credencial. |
| `AlmacenamientoBlobOpciones` | Infrastructure | `Leer` | Lee la sección `AlmacenamientoBlob` de la configuración y la valida. |
| `InyeccionDeDependencias` | Infrastructure | `AgregarInfraestructura` | Registra el servicio como Singleton, creado la primera vez que se usa. |

---

## 12. Qué está hecho y qué falta

**Implementado y comprobado:**

- Carga, sustitución, consulta y descarga del PDF comercial, con permisos en el servidor.
- Prueba contra el Azure real, desde desarrollo: guardar y recuperar un archivo con el servicio de C# (11/11/2026, [`azure-blob-storage.md`](../infraestructura/azure-blob-storage.md), sección 8) y cargar un PDF real (11/12/2026, [S4-T14](../sprints/sprint-4/s4-t14-prueba-manual-almacenamiento-privado.md)).
- Prueba contra el entorno publicado en Azure App Service, con identidad administrada (14/12/2026, [S4-T02](../sprints/sprint-4/s4-t02-entorno-pruebas-azure.md), sección 5): carga de un PDF, consulta y descarga con los mismos bytes, y pedidos anónimos rechazados.
- Pruebas automáticas contra un Azure simulado, sin red ni credenciales (S4-T32). Estas **no prueban la conexión real**.

**Pendiente o sin comprobar:**

- **Falla real de Azure** (sin red o sin permiso) al cargar y al consultar: solo está cubierta con el Azure simulado.
- **Pruebas negativas de acceso:** probar una identidad sin el rol y una IP no autorizada (esperado: acceso denegado y falla controlada).
- **Permisos por rol en el entorno publicado:** no se probaron ahí (hay un solo usuario); están cubiertos por pruebas automáticas.
- **Recuperación de archivos:** la eliminación temporal (14 días) y el versionado están configurados en Azure, pero **no se probó recuperar** un archivo borrado o una versión anterior. Además, como la aplicación nunca sobrescribe y solo borra archivos que no llegaron a registrarse, esas protecciones hoy cubrirían sobre todo una operación manual en el portal.
- **Tamaño máximo del PDF comercial:** sin definir (sección 6).
- **Archivos huérfanos:** si Azure guarda un archivo y después falla SQL Server, o si se reemplaza un PDF, los archivos sin asociar quedan en Azure. No hay un proceso que los revise ni los limpie.
- **Producción:** todo lo anterior se probó en desarrollo y en el entorno de pruebas (plan gratuito). No hay un entorno de producción definitivo configurado.
- **Documentos de proyecto y PDF de facturas:** todavía no usan este servicio.
