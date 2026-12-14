# S4-T02 — Entorno de pruebas publicado en Azure App Service

**Proyecto:** EOP — Sistema de Gestión  
**Sprint:** 4  
**Fecha:** 14/12/2026  
**Rama:** `feat/S4-T02-entorno-pruebas-azure`  
**Versión publicada:** commit [c194745](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/commit/c194745) de `main` (merge de la PR #164), con la integración continua aprobada.

Continúa la preparación local de [S3-T02](../../s3-t02-configuracion-publicacion.md): ahora la aplicación queda publicada y se puede usar desde un navegador, sin Visual Studio.

## 1. Acceso

**URL:** <https://eop-gestion-pruebas.azurewebsites.net>

Se entra con una cuenta del tenant de identidad (el del registro `EOP-Gestion-Web-Dev`) que exista como usuario activo en la base **de pruebas**. Por ahora está cargado solo el administrador inicial. Los demás usuarios se dan de alta desde la pantalla Usuarios del propio entorno.

La primera carga después de un rato sin uso tarda entre 30 y 60 segundos: el plan gratuito apaga la app cuando no se usa (no tiene *Always On*), y la base gratuita se pausa sola.

## 2. Qué se creó y cómo quedó configurado

Todo está en la suscripción **Azure for Students** (tenant institucional), grupo `eop-dev`. El registro de Entra ID sigue en el tenant personal y no se creó ningún registro nuevo.

| Recurso | Configuración |
|---|---|
| Plan `eop-plan-pruebas` | App Service **F1 (Free)**, Windows, región **East US 2**. |
| App `eop-gestion-pruebas` | .NET 10 (`dotnet:10`), entorno `Production`. Solo HTTPS, TLS 1.2 como mínimo, HTTP/2. FTP deshabilitado y credenciales básicas de publicación (FTP y SCM) deshabilitadas. Identidad administrada asignada por el sistema. |
| Base `eop-db-pruebas` | Nueva, en el servidor `eop-sql-dev` (Brazil South). Oferta gratuita (General Purpose Serverless, Gen5, 2 vCores) con **pausa hasta el mes siguiente** si se agota el cupo: no genera cargos. Copias de seguridad con redundancia local. Tiene las 19 migraciones aplicadas. |
| Contenedor `documentos-eop-pruebas` | Nuevo y privado, en `eopstorage245`. Sin acceso anónimo. |
| Registros | Registros de la aplicación y del servidor web en el sistema de archivos del App Service. No se usa Application Insights ni Log Analytics, que tienen costo. |

`eop-db-dev`, el contenedor `documentos-eop` y la configuración local de los desarrolladores no se modificaron.

### Configuración de la app (sin secretos en el repositorio)

| Clave en App Service | Valor |
|---|---|
| Cadena de conexión `EopDb` (tipo SQLAzure) | Servidor `eop-sql-dev`, base `eop-db-pruebas`, `Authentication=Active Directory Managed Identity`, `Encrypt=True`. **No contiene contraseña.** |
| `AlmacenamientoBlob__NombreContenedor` | `documentos-eop-pruebas` |
| `AlmacenamientoBlob__UsarIdentidadAdministrada` | `true` |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `AzureAd__ClientCredentials__0__SourceType` / `__ClientSecret` | Secreto de cliente del registro existente, copiado por un integrante desde sus User Secrets **sin mostrarlo**. Vence el 26/04/2027. |

El resto (`TenantId`, `ClientId`, cuenta de almacenamiento) sale de `appsettings.json`, que no tiene secretos.

### Decisiones técnicas

1. **Región East US 2 y no Brazil South.** La cuenta `eopstorage245` rechaza por defecto el acceso de red y solo admite IP autorizadas. Microsoft documenta que las reglas de IP de Storage **no se aplican al tráfico que viene de la misma región**, y F1 no admite integración con red virtual (hace falta Basic o superior). Con la app en otra región, sus IP de salida públicas sí se pueden autorizar. La política de la suscripción solo permite `brazilsouth`, `eastus2`, `centralus`, `northcentralus` y `southcentralus`. La alternativa era abrir Storage a todas las redes, y se descartó.
2. **Firewall de SQL y de Storage limitado a las IP de salida posibles de la app** (21 direcciones, reglas `AppServicePruebas-01` a `-21` en SQL). No se habilitó «Permitir servicios de Azure», que deja pasar a cualquier recurso de Azure. Son IP compartidas con otros clientes del mismo centro de datos, por eso la protección principal sigue siendo la identidad: SQL acepta **solo autenticación Entra** y Storage tiene **las claves compartidas deshabilitadas**.
3. **Identidad administrada con permisos mínimos.**
   - En Storage: rol *Storage Blob Data Contributor* **solo sobre el contenedor `documentos-eop-pruebas`**.
   - En SQL: usuario contenido `eop-gestion-pruebas` (`TYPE = E`), con `db_datareader`, `db_datawriter` y `UPDATE` **solo sobre las secuencias** `SecuenciaPresupuestos` y `SecuenciaProyectos`. La app las necesita porque usa `NEXT VALUE FOR` para los códigos internos. La app no aplica migraciones, así que no tiene permisos de esquema.
4. **Datos aislados:** se usa una base y un contenedor propios del entorno de pruebas, sin costo adicional, para no mezclar datos con `eop-db-dev`.
5. **Entra ID:** se agregaron al registro existente las URI `https://eop-gestion-pruebas.azurewebsites.net/signin-oidc` y `/signout-callback-oidc`. Las de `https://localhost:7125` se conservaron.
6. **Windows y no Linux:** también hay .NET 10 en Linux, pero en Windows no hay que revisar distinciones de mayúsculas en rutas ni fuentes del sistema para los PDF. El plan Free funciona con proceso de 32 bits; la app es *framework-dependent* y arrancó sin problemas.

## 3. Costos

Los precios se verificaron el 14/12/2026 en la API pública de precios de Azure. El crédito de Azure for Students disponible ese día era de **USD 100, sin consumo**.

| Concepto | Costo |
|---|---|
| App Service F1 | USD 0 |
| Base `eop-db-pruebas` (oferta gratuita, pausa al agotar el cupo) | USD 0 |
| Contenedor nuevo | Centavos por mes con pocos MB |
| Transferencia entre regiones (Brasil → EE. UU.) | USD 0,08 a 0,16 por GB. Solo cuando se usa la app. |
| Registros en el sistema de archivos | USD 0 |

**Estimación hasta el 18/02/2027:** menos de USD 1, cubierto por el crédito. Sin uso, el costo es prácticamente nulo.

Como referencia, la alternativa de pago más barata con red privada (B1 Linux en Brazil South con integración de red virtual) cuesta alrededor de USD 13 por mes.

## 4. Limitaciones del plan

- 60 minutos de CPU por día y 1 GB de RAM. Si se agota la CPU, la app se detiene hasta el día siguiente.
- Sin *Always On*, sin SLA y sin dominio propio (solo `*.azurewebsites.net`). Microsoft no admite los planes gratuitos para producción: **este es un entorno de pruebas**.
- Cada consulta a SQL agrega unos 120 ms porque la app y la base están en regiones distintas.
- Las IP de salida cambian si se borra y se vuelve a crear la app, o si se cambia de plan. En ese caso hay que actualizar las reglas de firewall (sección 7).
- La base gratuita tiene 100.000 segundos de vCore por mes. Si se agotan, queda pausada hasta el mes siguiente y la app no puede iniciar sesión.

## 5. Verificaciones en el entorno publicado (14/12/2026)

Se realizaron contra la URL real, no en local.

| Comprobación | Resultado |
|---|---|
| HTTPS | `http://` responde 301 a `https://`. HTTPS envía `Strict-Transport-Security`. |
| Sin sesión | La raíz, el PDF y el Excel responden 302 al login del tenant de identidad, con `response_type=code`, PKCE y `redirect_uri` de Azure. |
| Inicio de sesión con Entra ID | Correcto con la cuenta del administrador inicial. La app lo identificó en `eop-db-pruebas` (rol Administrador). |
| Persistencia en Azure SQL | Se registró un cliente ficticio y apareció en el listado. Se creó el presupuesto `PRES-20261214-PRUEBA AZURE-0001`: la secuencia funciona con los permisos mínimos. |
| datosUruguay | Al guardar el borrador se obtuvo la cotización del BCU publicada el 14/12/2026. |
| Excel | Se descargó correctamente (200, archivo `.xlsx` válido, nombre con el código del presupuesto). |
| Blob Storage con identidad administrada | Se cargó un PDF de prueba de 617 bytes, generado en el navegador: «La propuesta comercial se guardó correctamente». |
| Consulta y descarga del PDF | Con el presupuesto «Para revisión interna», la consulta devolvió `application/pdf` con `nosniff`. La descarga devolvió el nombre «Pres. 20261214 - Prueba Azure.pdf». Ambas trajeron los mismos 617 bytes y el mismo contenido. Antes de pasar a revisión interna, la consulta respondió 409, como indica la regla de negocio. |
| Privacidad de documentos | Un listado anónimo del contenedor y un blob anónimo respondieron `AuthorizationFailure`. El contenedor no tiene acceso público, y la cuenta tiene el acceso público y las claves compartidas deshabilitados. |
| Cierre de sesión | La cookie de EOP se elimina: después de «Cerrar sesión», `/Clientes` responde con redirección al login. Con el cierre completo en Microsoft, para volver a entrar hay que elegir la cuenta y autenticarse de nuevo (passkey). Ver las observaciones. |
| Registros del servidor | Sin respuestas 5xx. El registro de eventos solo muestra el arranque de la app y una advertencia de Data Protection (ver observaciones). |
| Desarrollo local | Las URI de `localhost` siguen en el registro de Entra ID. No se modificaron User Secrets, `appsettings` ni LocalDB. |

### Observaciones y pendientes

- **Permisos por rol:** no se verificaron en el entorno publicado porque hay un solo usuario (Administrador). Para probarlos hacen falta otras cuentas del tenant de identidad dadas de alta como Supervisor u Operador. Las restricciones están cubiertas por las pruebas automatizadas.
- **Cierre de sesión con cuenta personal de Microsoft:** después del cierre en Microsoft, la página queda en «You signed out of your account» y no vuelve a `/Cuenta/SesionCerrada`. En un primer intento, al abrir enseguida otra página de EOP, se volvió a entrar sin pedir la cuenta. En el segundo intento sí la pidió. No se determinó si pasa lo mismo en local ni la causa exacta. La sesión propia de EOP sí se cierra.
- **Data Protection:** ASP.NET Core guarda las claves en el almacenamiento privado del App Service, sin cifrado adicional (advertencia `XmlKeyManager`, EventId 35). Es el comportamiento estándar del servicio y no bloquea el uso. Conviene revisarlo antes de un entorno productivo.
- **Registros de la aplicación:** como la app no usa el proveedor de registros de App Service, en el entorno solo quedan las advertencias y errores que ASP.NET Core escribe en el registro de eventos (`LogFiles/eventlog.xml`), además de los registros HTTP.
- **Datos de prueba que quedaron:** el cliente «Cliente de prueba S4-T02», el presupuesto `PRES-20261214-PRUEBA AZURE-0001` (Para revisión interna) y su PDF en `documentos-eop-pruebas/propuestas-comerciales/`. Son ficticios.
- Las pantallas Proyectos, Proveedores, Materiales y Usuarios no se recorrieron en esta verificación.

## 6. Cómo publicar una nueva versión

Publicar solo un commit de `main` (o de `deploy`, si se decide usar este entorno para demostraciones) que tenga la integración continua aprobada. Se necesitan Azure CLI con la cuenta institucional y el SDK de .NET 10.

```powershell
git switch --detach origin/main
dotnet publish src/EOP.Gestion.WebApp/EOP.Gestion.WebApp.csproj -c Release -o publicacion
Compress-Archive -Path publicacion\* -DestinationPath eop.zip -Force
az webapp deploy -g eop-dev -n eop-gestion-pruebas --src-path eop.zip --type zip --clean true --restart true
```

Antes de publicar, revisar que la carpeta `publicacion` no tenga `secrets.json` ni otros secretos. Si la versión trae migraciones nuevas, **primero** hay que aplicarlas sobre `eop-db-pruebas`, y nunca sobre `eop-db-dev` sin autorización:

1. Generar el script con `dotnet ef migrations script --idempotent --project src/EOP.Gestion.Infrastructure --startup-project src/EOP.Gestion.WebApp --context EopDbContext -o migraciones.sql` y revisarlo.
2. Agregar temporalmente la IP propia al firewall de `eop-sql-dev`.
3. Ejecutar el script con la cuenta administradora de Entra del servidor.
4. Quitar la regla temporal.

Si la migración crea una secuencia nueva, darle `UPDATE` sobre ella al usuario `eop-gestion-pruebas`.

## 7. Cómo detener o eliminar solo el alojamiento

**Detener sin borrar nada:**

```powershell
az webapp stop -g eop-dev -n eop-gestion-pruebas
```

**Eliminar el alojamiento** (no toca la base ni los documentos):

```powershell
az webapp delete -g eop-dev -n eop-gestion-pruebas
az appservice plan delete -g eop-dev -n eop-plan-pruebas --yes
```

Al borrar la app se elimina también su identidad administrada. Después conviene limpiar lo que quedó asociado a ella:

- Borrar las reglas `AppServicePruebas-01` a `-21` del firewall de `eop-sql-dev`.
- Borrar las mismas IP de las reglas de red de `eopstorage245`: son todas menos la IP de desarrollo original.
- Borrar la asignación de rol huérfana del contenedor `documentos-eop-pruebas`.
- Quitar las dos URI de `eop-gestion-pruebas.azurewebsites.net` del registro de Entra ID.

**Datos:** `eop-db-pruebas` y `documentos-eop-pruebas` se eliminan aparte, solo si ya no se necesitan sus datos. Nunca borrar `eop-db-dev`, `documentos-eop`, `eop-sql-dev` ni `eopstorage245` como parte de esta limpieza.

## 8. Trazabilidad

RNF-003 (Entra ID con MFA), RNF-004 (autorización del lado del servidor, comprobada sin sesión), RNF-005 y RNF-006 (documentos privados en Blob), RNF-009 (HTTPS), RNF-011 (sin secretos en el repositorio: SQL y Storage se usan sin credenciales y el secreto de Entra solo está en la configuración del App Service) y RNF-013 (integración con datosUruguay desde el entorno). No es una certificación de cumplimiento para producción.

Referencias: [Azure SQL Database](../../infraestructura/azure-sql-database.md) · [Azure Blob Storage](../../infraestructura/azure-blob-storage.md) · [Integración continua](../../infraestructura/integracion-continua.md).
