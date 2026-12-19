# Integración continua en EOP — guía de GitHub Actions (S2-T36, S3-T01 y S4-T01)

**Fecha original:** 16/11/2026. **Tarea:** [S2-T36](https://trello.com/c/E4LOqFwO).  
**Actualización:** 26/11/2026, tarea S3-T01 (ampliar la integración continua).  
**Actualización:** 07/12/2026, tarea S4-T01 (verificar migraciones pendientes, sección 12).  
**Actualización:** 08/12/2026, incorporación de la rama `deploy` al flujo de integración continua (sección 13).  
**Actualización:** 18/12/2026, ampliación de los límites de tiempo (sección 5).  
**Objetivo:** explicar qué hace la integración continua, cómo la configuramos en EOP y cómo comprobar que funciona cuando trabajamos con ramas y Pull Requests.

## Estado actual: GitHub Actions operativo (26/11/2026)

El **26 de noviembre de 2026** comprobamos con GitHub CLI que:

- El repositorio ahora es **público**.
- El workflow `Integración continua EOP` figura **activo** y tiene ejecuciones terminadas con éxito; por ejemplo, la [ejecución del push a `main` posterior al PR #104](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/45835585013).

Según la [documentación de facturación de GitHub Actions](https://docs.github.com/en/billing/concepts/product-billing/github-actions), los **runners estándar** que ofrece GitHub no tienen costo en repositorios públicos. Por eso usamos solamente `ubuntu-24.04` y no contratamos ningún servicio. Los runners más grandes sí se cobran, así que **no hay que cambiar el tipo de runner** sin revisar antes ese punto. Si el repositorio volviera a ser privado, vuelven a aplicar los límites de uso gratuito.

### Antecedente: suspensión temporal desde el 16/11/2026

Esto ya **no está vigente**, pero lo dejamos registrado porque explica cómo trabajamos esos días.

- El 16/11/2026 el equipo informó que se había agotado el uso gratuito incluido de GitHub Actions del propietario del repositorio (en ese momento había un límite que alcanzar) y decidió **desactivar temporalmente el workflow**, para no contratar consumo adicional.
- El archivo `ci.yml` se mantuvo en el repositorio y no se eliminó ninguna prueba. Mientras duró la pausa, la compilación y las pruebas se ejecutaban en nuestras computadoras y se dejaba constancia en cada Pull Request.
- Se había previsto esperar a la renovación mensual de la cuota, a comienzos de diciembre ([ciclos de facturación](https://docs.github.com/en/billing/concepts/billing-cycles)), y [habilitar el workflow a mano](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/disable-and-enable-workflows). **Esa espera ya no corresponde:** el workflow está habilitado.
- El estado de desactivación fue comunicado por el equipo; no se verificó en su momento desde la configuración administrativa de GitHub.

## 1. ¿Qué significa «integración continua»?

Cuando desarrollamos una aplicación entre dos personas, cada uno puede modificar archivos distintos o incluso el mismo archivo. Al juntar los cambios, existe el riesgo de que algo deje de funcionar.

La **integración continua** (también llamada **CI**, por *Continuous Integration*) nos ayuda a detectar algunos de esos problemas **antes de integrar los cambios a la rama principal**.

En EOP usamos **GitHub Actions**, una herramienta de GitHub que ejecuta pasos automáticamente sobre nuestro código. Por ejemplo, comprueba si la aplicación compila y si pasan las pruebas.

**Ejemplo de EOP:** terminamos la tarea de registrar un material y abrimos un Pull Request (PR) para agregarla a `main`. GitHub Actions descarga el código de ese PR, intenta compilarlo y ejecuta las pruebas. Si alguna falla, podemos revisarla antes de integrar los cambios.

> **Importante:** que las pruebas den bien es una señal positiva, pero no garantiza que toda la aplicación funcione perfectamente. Por eso también revisamos el código y hacemos las pruebas manuales necesarias.

### Algunas palabras que vamos a encontrar

| Término | Qué significa |
|---|---|
| **Repositorio** | El lugar de GitHub donde guardamos el código y su historial. |
| **Rama (branch)** | Una versión de trabajo del código; cada tarea tiene su propia rama. |
| **`main`** | La rama principal del proyecto, donde integramos los cambios aprobados. |
| **`deploy`** | Rama permanente que conserva la última versión validada para demostraciones al cliente. No es una rama de desarrollo. |
| **Pull Request (PR)** | La solicitud para revisar los cambios de una rama antes de unirlos a otra; de una rama de tarea a `main`, o de `main` a `deploy`. |
| **Fork** | Una copia del repositorio en la cuenta de otra persona, desde la que puede proponernos un PR. |
| **Workflow** | La lista de pasos automáticos que GitHub tiene que ejecutar. |
| **Job** | Un trabajo dentro del workflow; nuestro trabajo se llama `compilar-y-probar`. |
| **Runner** | La computadora temporal que GitHub prepara para ejecutar los pasos. |
| **Secret** | Un valor privado, como una contraseña, que GitHub guarda sin ponerlo dentro del código. |
| **Check** | El resultado que informa si una comprobación automática terminó bien o mal. |
| **Artefacto** | Archivos que una ejecución deja guardados para descargarlos después. |
| **Informe TRX** | Archivo con el resultado de cada prueba de .NET; Visual Studio lo puede abrir. |
| **Cobertura** | Qué parte del código se ejecutó mientras corrían las pruebas. |

## 2. ¿Qué configuramos en nuestro proyecto?

La implementación está guardada en el archivo **[`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)**. El formato **YAML** es simplemente una manera de escribir instrucciones de configuración; no es una pantalla de la aplicación.

La tarea [S2-T04 — Configurar integración continua](https://trello.com/c/M3ctKqUB) creó el workflow y S3-T01 lo amplió. El archivo define lo siguiente:

| Configuración | Qué significa |
|---|---|
| Nombre: `Integración continua EOP` | Así aparece en la pestaña Actions de GitHub. |
| Pull Request hacia `main` o `deploy` | Cuando abrimos o actualizamos un PR hacia alguna de estas ramas, GitHub ejecuta las comprobaciones. |
| Push a `main` o `deploy` | Después de que se actualiza alguna de estas ramas, GitHub vuelve a comprobar el código integrado. |
| `workflow_dispatch` | También podemos iniciar el workflow manualmente desde Actions. |
| `ubuntu-24.04` | GitHub prepara una computadora temporal con Ubuntu (Linux). Es un runner estándar. |
| `.NET 10` | Es la versión de .NET que utiliza nuestro proyecto para compilar y hacer pruebas. |
| `contents: read` | El workflow tiene permiso para leer el repositorio, no para modificarlo directamente. |
| `concurrency` | Si un PR recibe un commit nuevo, se cancela la ejecución anterior de ese PR (sección 5). |
| `timeout-minutes` | Tiempos máximos para que una ejecución colgada no quede corriendo (sección 5). |

**Esto es integración continua, no despliegue automático.** El workflow **no publica EOP en Azure App Service**, no actualiza la base de Azure SQL ni guarda documentos en Azure Blob Storage. Su función es **comprobar nuestro código**.

## 3. ¿Qué hace GitHub Actions paso a paso?

Cuando el workflow se inicia, GitHub prepara una computadora temporal y ejecuta estos pasos:

| Paso | Nombre en GitHub | Qué hace |
|---|---|---|
| 1 | Descargar el código | `actions/checkout@v7` baja los archivos, sin dejar guardado el token de GitHub. |
| 2 | Iniciar SQL Server de pruebas | Genera una contraseña al azar y arranca un contenedor con SQL Server 2022. Un **contenedor** es un entorno aislado que permite ejecutar ese servicio durante las pruebas. |
| 3 | Instalar .NET 10 | `actions/setup-dotnet@v6` prepara lo necesario para compilar la aplicación. |
| 4 | Recuperar la caché de paquetes NuGet | `actions/cache@v6` trae los paquetes guardados en una ejecución anterior. |
| 5 | Restaurar dependencias | Descarga los paquetes y bibliotecas que falten, por ejemplo para ASP.NET Core y EF Core. |
| 6 | Compilar la solución | Es parecido a comprobar que el código se pueda construir en Visual Studio. Si hay un error de compilación, el trabajo falla. |
| 7 | Restaurar herramientas de .NET | `dotnet tool restore` instala `dotnet-ef` en la versión que indica [`.config/dotnet-tools.json`](../../.config/dotnet-tools.json). |
| 8 | Esperar a que SQL Server esté disponible | Consulta la base hasta que responda. SQL Server arranca mientras se restaura y compila. |
| 9 | Verificar migraciones pendientes | Comprueba que no haya cambios en el modelo de EF Core sin su migración (sección 12). |
| 10 | Ejecutar pruebas automatizadas | Usa `dotnet test` y genera los informes TRX y de cobertura. Si alguna prueba termina mal, el resultado será de fallo. |
| 11 | Verificar pruebas omitidas y resumir resultados | Un script propio revisa los informes y escribe el resumen de la ejecución. |
| 12 | Quitar la contraseña temporal de los informes | Reemplaza la contraseña por `***` si apareciera dentro de algún informe. |
| 13 | Guardar informes de pruebas y cobertura | `actions/upload-artifact@v7` los deja descargables durante 7 días. |

Los pasos 11, 12 y 13 **se ejecutan aunque las pruebas fallen**, porque es justamente cuando más necesitamos los informes. Si el código no compila o falla la verificación de migraciones, no hay pruebas y esos tres pasos se saltean.

En `ci.yml`, las instrucciones principales son:

```bash
dotnet restore EOP.Gestion.slnx
dotnet build EOP.Gestion.slnx --configuration Release --no-restore
dotnet tool restore
dotnet ef migrations has-pending-model-changes \
  --project src/EOP.Gestion.Infrastructure \
  --startup-project src/EOP.Gestion.WebApp \
  --configuration Release \
  --no-build
dotnet test EOP.Gestion.slnx --configuration Release --no-build --no-restore \
  --logger "console;verbosity=normal" \
  --logger "trx;LogFilePrefix=pruebas" \
  --collect "XPlat Code Coverage" \
  --settings tests/cobertura.runsettings \
  --results-directory TestResults
```

**Qué significan:** `restore` descarga las dependencias, `build` compila, `tool restore` instala las herramientas del proyecto, `has-pending-model-changes` revisa las migraciones y `test` ejecuta las pruebas. Los parámetros `--no-restore` y `--no-build` evitan repetir trabajos que ya se completaron. Los dos `--logger` muestran los resultados en el log y los guardan en un archivo TRX; `--collect` mide la cobertura.

## 4. ¿Por qué GitHub prepara otra base SQL?

Muchas pruebas necesitan guardar o consultar información. **No queremos que una prueba automática modifique los clientes o presupuestos de nuestra base real de Azure.**

Por eso, el workflow utiliza un **SQL Server temporal para las pruebas** que se inicia en la computadora de GitHub y se descarta al terminar el trabajo. Las pruebas reciben su dirección mediante la variable `EOP_PRUEBAS_SQLSERVER`, y cada una crea su propia base con un nombre al azar y la borra al terminar.

Esto tiene dos ventajas: no se utilizan datos reales de EOP y las pruebas no dependen de que nuestro Azure SQL esté disponible.

### La contraseña de la base de pruebas

Desde S3-T01 la contraseña **se genera al azar en cada ejecución**. No está escrita en el archivo ni guardada en GitHub:

- Solo sirve para un contenedor que existe mientras dura la ejecución.
- El puerto se publica únicamente en la propia computadora del runner (`127.0.0.1`).
- GitHub la muestra como `***` en los logs (`::add-mask::`).
- Antes de subir los informes, se reemplaza si apareciera en alguno.

**El secret `EOP_CI_SQLSERVER_PASSWORD` ya no lo usa este workflow.** Sigue configurado en el repositorio; se puede borrar desde **Settings → Secrets and variables → Actions** **después de integrar a `main` el cambio de S3-T01**, porque hasta entonces la versión anterior del workflow todavía lo necesita. Nunca hay que usar en la CI la contraseña de Azure SQL real.

En la conexión de pruebas aparece `TrustServerCertificate=True`: se utiliza allí para la conexión cifrada al SQL Server temporal. **No debemos copiar esta excepción a la configuración de producción de Azure SQL**, donde se debe validar el certificado.

## 5. Controles agregados en S3-T01

### Informes de pruebas (TRX)

Cada ejecución genera un archivo `pruebas_….trx` con el resultado de cada prueba, su duración, el mensaje de error de las que fallaron y la salida que produjeron.

### Verificación de pruebas omitidas

**El problema:** las pruebas de integración que necesitan SQL Server usan `[FactConSqlServer]` o `[TheoryConSqlServer]`. Si no encuentran un servidor, se marcan como **omitidas** y `dotnet test` termina **en verde**. En una comprobación controlada del 26/11/2026 sin SQL Server quedaron omitidas 278 pruebas que lo necesitan y `dotnet test` igual informó éxito.

**El control:** el script [`.github/scripts/Verificar-ResultadosPruebas.ps1`](../../.github/scripts/Verificar-ResultadosPruebas.ps1) lee los TRX y hace fallar la ejecución si:

- hay alguna prueba omitida que **no** esté en la lista de omisiones permitidas;
- no se ejecutó ninguna prueba de las clases `*SqlServerTests`;
- falta el informe TRX o el de cobertura.

Hoy la única omisión permitida es `DatosUruguayRealTests` (dos pruebas), porque llaman a la API real de datosUruguay y la CI no tiene que depender de un servicio externo. Esas omisiones igual aparecen listadas en el resumen.

Si en el futuro hace falta omitir otra prueba, hay que agregar su clase a `$clasesQuePuedenOmitirse` dentro del script. Así el cambio queda a la vista en el PR y lo revisa la otra persona.

### Cobertura de código

La mide `coverlet.collector`, que ya estaba incluido en el proyecto de pruebas, y genera un archivo `coverage.cobertura.xml`. El resumen muestra el porcentaje de **líneas** y de **ramas** (los distintos caminos de un `if`, por ejemplo) de cada proyecto.

- **No hay un porcentaje mínimo** y la ejecución no falla por la cobertura. Sirve para ver qué zonas quedaron sin probar.
- Se excluyen las **migraciones de EF Core** ([`tests/cobertura.runsettings`](../../tests/cobertura.runsettings)): son código generado que las pruebas ejecutan entero y harían parecer mayor la cobertura.
- Una cobertura alta no demuestra que las pruebas verifiquen lo correcto, solo que ese código se ejecutó.

### Artefactos

Se suben **solo** los archivos TRX y de cobertura, con el nombre `informes-de-pruebas-intento-N`, y GitHub los borra a los **7 días** (por defecto serían 90). Si necesitamos conservar una evidencia por más tiempo, hay que descargarla.

### Caché de NuGet

Se guardan los paquetes descargados (`~/.nuget/packages`). La clave depende de los archivos `.csproj` de `src/` y `tests/`: si cambian las dependencias, se genera una caché nueva. `dotnet restore` se ejecuta siempre; la caché solo evita volver a descargar. Se guarda únicamente cuando el trabajo termina bien.

### Cancelación de ejecuciones obsoletas

Si subimos un commit nuevo a un PR mientras corre la ejecución anterior, esa se **cancela** porque ya no representa el código actual. Las ejecuciones de `main`, de `deploy` y las manuales **no se cancelan** entre sí.

### Límites de tiempo

| Qué | Máximo |
|---|---:|
| Trabajo completo | 30 minutos |
| Ejecutar pruebas | 20 minutos |
| Iniciar SQL Server (incluye descargar la imagen) | 5 minutos |
| Esperar a SQL Server | 4 minutos (además de 40 intentos) |

Si una ejecución llega a un límite figura como fallida o cancelada. Antes de aumentar el número, conviene averiguar qué se colgó.

El 18/12/2026 subimos el límite de las pruebas de 12 a 20 minutos y el del trabajo de 20 a 30: la ejecución se estaba cortando sin que fallara ninguna prueba. Con unas 3070 pruebas, ese paso tarda entre 8 y 13 minutos. Casi todo ese tiempo se va en las pruebas de navegador y de SQL Server.

## 6. Seguridad en un repositorio público

Al ser público, **cualquier persona puede leer el código, el historial, los logs y los resúmenes de las ejecuciones**, descargar los artefactos si inició sesión en GitHub y proponernos un PR desde un fork.

| Riesgo | Cómo lo tratamos |
|---|---|
| Un PR de un fork intenta leer secretos | El workflow **no usa ningún secret**. Además usa `pull_request`, con el que GitHub no entrega secretos a los forks y les da un token de solo lectura. |
| Código del PR modifica el repositorio | Permiso `contents: read` y `persist-credentials: false` al descargar el código. |
| La contraseña de pruebas queda en un log o informe | Es temporal, se oculta en los logs y se reemplaza en los informes antes de subirlos. |
| Los informes publican datos sensibles | Las pruebas deben usar **solo datos inventados**: no copiar clientes, RUT, correos ni claves reales. Lo que imprime una prueba queda dentro del TRX. |
| Un fork altera la caché de `main` | GitHub aísla la caché creada por un PR: `main` no la usa. |
| Gasto no previsto | Solo runners estándar, límites de tiempo y retención corta. |

Reglas para quien modifique el workflow:

- **No usar `pull_request_target`** ni disparadores equivalentes para compilar o probar código de un PR: correrían código externo con acceso a secretos.
- No agregar secretos reales (Azure, Entra ID, OpenAI) a este workflow.
- Antes de aprobar la ejecución de un PR externo, revisar qué cambia, en especial dentro de `.github/`, los `.csproj` y las pruebas.

Las acciones usadas son las oficiales de GitHub (`actions/…`), referenciadas por versión mayor. Fijarlas por el identificador exacto del commit sería más estricto, pero obliga a actualizarlas a mano; por ahora no lo hacemos.

### Configuración del repositorio comprobada el 26/11/2026

Consultada con la API de GitHub, **sin modificarla**:

- Los colaboradores externos que contribuyen **por primera vez** necesitan aprobación manual para que corra el workflow.
- El token de los workflows es de **solo lectura** por defecto.
- `main` exige **una revisión aprobatoria** en los PR y no admite *force push* ni borrado. Los administradores no están obligados a cumplirlo.
- **No hay checks obligatorios:** GitHub **no bloquea automáticamente** un merge aunque `compilar-y-probar` falle. Antes de integrar hay que mirar el resultado. Hacerlo obligatorio es una decisión pendiente del equipo.

## 7. ¿Cómo sabemos que está funcionando?

Además de revisar el archivo, se comprueban **ejecuciones reales** en GitHub.

### Evidencia anterior (S2)

| Dato | Evidencia |
|---|---|
| Fecha | 15/11/2026 |
| Ejecución | [GitHub Actions — ejecución #14](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/43768608926) |
| Pull Request | #74 |
| Rama | `test/S2-T33-qa-materiales-precios` |
| Resultado | **Correcto (success)** |

En esa ejecución terminaron correctamente las etapas de instalación, descarga de dependencias, compilación, preparación de SQL Server y pruebas automatizadas.

**Qué demuestra:** el workflow pudo completar esos controles para ese cambio concreto. **Qué no demuestra:** que Azure SQL de producción funciona, que EOP ya está desplegada o que no pueda existir ningún otro error.

También se verificó una ejecución del PR de documentación S2-T36: [GitHub Actions — PR #75](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/43882013526), con resultado correcto para el commit inicial del PR. **Si hacemos nuevos commits, hay que comprobar las ejecuciones nuevas**, no dar por válido automáticamente el resultado anterior.

### Evidencia de S3-T01 (26/11/2026)

Ejecuciones del [PR #105](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/105) y de dos ramas temporales creadas solo para provocar fallos. Esos cambios temporales **no forman parte de S3-T01 y no se deben integrar**.

| Qué se comprobó | Ejecución | Resultado observado |
|---|---|---|
| Ejecución completa del PR (commit `46686f9`) | [#91](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/45839580322) | **success**. 1892 pruebas: 1890 aprobadas, 0 fallidas y 2 omitidas permitidas; 403 ejecutadas de clases `*SqlServerTests`. Se subió el artefacto y se guardó la caché de NuGet, que todavía no existía. |
| Cancelación de una ejecución obsoleta | [#88](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/45839476835) | **cancelled** mientras restauraba dependencias, al subir un commit nuevo al mismo PR. |
| Una prueba que falla a propósito | [#89](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/45839548405) | **failure** en «Ejecutar pruebas automatizadas» (1 fallida de 1893). Los pasos siguientes corrieron igual y el artefacto incluye el fallo. |
| SQL Server inalcanzable para las pruebas | [#90](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/45839553461) | `dotnet test` terminó bien con 280 omitidas, y la ejecución quedó en **failure** en «Verificar pruebas omitidas»: 278 omisiones no permitidas y ninguna prueba `*SqlServerTests` ejecutada. |

Cobertura de la ejecución #91, sin migraciones:

| Proyecto | Líneas | Ramas |
|---|---:|---:|
| `EOP.Gestion.Core` | 95,0 % | 88,8 % |
| `EOP.Gestion.Infrastructure` | 98,4 % | 93,9 % |
| `EOP.Gestion.WebApp` | 91,5 % | 76,7 % |
| **Total** | **94,7 %** (5544 de 5854) | **82,5 %** (2384 de 2891) |

Es una foto de ese día, no un objetivo a mantener.

También se descargaron los artefactos de las ejecuciones #89, #90 y #91: contenían solamente un TRX y un informe de cobertura, sin migraciones y sin la contraseña temporal. En los logs de esas tres ejecuciones la contraseña aparece como `***`.

**Límite de esta evidencia:** no se probó un PR enviado desde un fork. Su funcionamiento sin secretos se deduce de que el workflow ya no usa ninguno.

## 8. ¿Cómo lo usamos al terminar una tarea?

1. Trabajamos en la **rama propia de la tarea**, desde `main` actualizado, sin modificar directamente `main` ni `deploy`.
2. Compilamos y probamos en nuestra computadora lo que modificamos, desde la carpeta que contiene `EOP.Gestion.slnx`:

   ```powershell
   dotnet build EOP.Gestion.slnx --configuration Release
   ```

   ```powershell
   dotnet test EOP.Gestion.slnx --configuration Release
   ```

   **Hay que mirar la cantidad de omitidas:** sin SQL Server, las pruebas que lo necesitan se omiten y el resultado igual sale en verde. Se usa LocalDB o una **base de pruebas aislada** indicada en `EOP_PRUEBAS_SQLSERVER`; nunca una base de producción.

3. Probamos manualmente la funcionalidad modificada y sus criterios de aceptación.
4. Abrimos el **Pull Request hacia `main`**; GitHub Actions ejecuta automáticamente el workflow.
5. Revisamos el resultado del trabajo `compilar-y-probar` en **Checks / Actions**, incluido el resumen. Si falla, investigamos y corregimos la causa antes de integrar.
6. El otro integrante revisa el PR. **Solo integramos después de las verificaciones, la revisión y la autorización.**

### Generar los mismos informes en la computadora (opcional)

```powershell
dotnet test EOP.Gestion.slnx --configuration Release --logger "trx;LogFilePrefix=pruebas" --collect "XPlat Code Coverage" --settings tests/cobertura.runsettings --results-directory TestResults
```

```powershell
powershell -ExecutionPolicy Bypass -File .github/scripts/Verificar-ResultadosPruebas.ps1 -CarpetaResultados TestResults
```

La carpeta `TestResults` está en `.gitignore`. Conviene borrarla antes de volver a medir, porque el script lee todos los informes que encuentre. **Los informes generados en nuestra computadora pueden incluir rutas, el nombre de usuario y salida de la aplicación configurada localmente: no los publiquemos sin revisarlos.**

## 9. ¿Dónde vemos los resultados?

1. Abrimos el repositorio de GitHub.
2. Entramos a la pestaña **Actions**.
3. Seleccionamos **Integración continua EOP**.
4. Elegimos la ejecución que corresponde a nuestra rama o PR.
5. En la página **Summary** vemos:
   - la cantidad de pruebas aprobadas, fallidas y omitidas, y cuántas se ejecutaron de las clases `*SqlServerTests`;
   - los nombres de las pruebas fallidas y las omisiones con su motivo;
   - la cobertura por proyecto;
   - abajo, la sección **Artifacts**, para descargar los informes (disponibles 7 días).
6. Abrimos **compilar-y-probar** para revisar el detalle de cada paso.

El archivo `.trx` descargado se puede abrir con Visual Studio. `coverage.cobertura.xml` es un formato estándar que leen distintas herramientas de cobertura; para el día a día alcanza con la tabla del resumen.

Un resultado **verde** (`success`) indica que terminaron correctamente los pasos del workflow. Un resultado **rojo** (`failure`) indica que al menos un paso falló. **Gris** (`cancelled`) indica que se canceló, normalmente porque se subió un commit más nuevo.

## 10. ¿Qué hacemos si falla?

| Qué vemos | Qué revisamos |
|---|---|
| No aparece ninguna ejecución | Que el PR apunte a `main` o `deploy`, que no tenga conflictos y que el workflow siga habilitado. En un PR externo puede estar esperando aprobación. En una promoción inicial a `deploy`, comprobar también que la configuración actualizada de CI esté incluida en el PR. |
| Falla «Iniciar SQL Server de pruebas» | La descarga de la imagen del contenedor o el arranque de Docker. |
| Falla «Esperar a que SQL Server esté disponible» | Las últimas líneas del contenedor, que se muestran en ese mismo paso. |
| Falla `restore` | Problemas al descargar las dependencias del proyecto. |
| Falla `build` | Errores del código que impiden compilar. |
| Falla «Verificar migraciones pendientes» | El mensaje del log. Si dice `Changes have been made to the model`, falta generar y subir la migración. Si dice que falta la cadena de conexión `EopDb`, revisar la variable `ConnectionStrings__EopDb` de ese paso (sección 12). |
| Falla «Ejecutar pruebas automatizadas» | La prueba concreta que no pasó (resumen, log o TRX). |
| Falla «Verificar pruebas omitidas» | El mensaje del error: omisiones no permitidas, pruebas de SQL Server sin ejecutar o informes faltantes. |
| CI pasa, pero la app no conecta con Azure SQL | Es un problema diferente: revisar la [guía de Azure SQL](azure-sql-database.md). |

No debemos solucionar fallos usando bases productivas para las pruebas, quitando controles de seguridad, agregando pruebas a la lista de omisiones sin motivo o mostrando contraseñas en los logs.

## 11. Archivos relacionados y mantenimiento

- [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml): las instrucciones reales que ejecuta GitHub.
- [`.github/scripts/Verificar-ResultadosPruebas.ps1`](../../.github/scripts/Verificar-ResultadosPruebas.ps1): control de omisiones y resumen.
- [`tests/cobertura.runsettings`](../../tests/cobertura.runsettings): configuración de la cobertura.
- [`AGENTS.md`](../../AGENTS.md): reglas del equipo sobre ramas, commits y Pull Requests.
- [S2-T04](https://trello.com/c/M3ctKqUB): tarea original de implementación de GitHub Actions.
- [Revisión de integraciones S2-T31](revision-integracion-tecnica.md): revisión de la solución técnica.
- [Azure SQL Database](azure-sql-database.md): documentación de la base de datos real, distinta del SQL Server temporal de pruebas.

Si cambiamos el workflow, sus pasos o las condiciones de ejecución, también tenemos que actualizar esta guía y verificar una ejecución nueva.

## 12. Ampliación de la integración continua — S4-T01

### Verificación de migraciones pendientes

Se incorporaron dos nuevos pasos al workflow ci.yml:

- Restaurar herramientas de .NET mediante dotnet tool restore.
- Verificar cambios pendientes en el modelo de Entity Framework Core
  mediante dotnet ef migrations has-pending-model-changes.

El objetivo es detectar modificaciones en el modelo de datos que no
tengan su correspondiente migración antes de integrar los cambios a main.

Si se detectan cambios pendientes, el workflow falla y no continúa
con la ejecución de las pruebas automatizadas.

Esta verificación no genera migraciones ni modifica la base de datos.

### La cadena de conexión que necesita EF Core

La primera versión de estos pasos ([PR #136](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/136))
falló en GitHub Actions con el mensaje `Falta la cadena de conexión 'EopDb'`.

**Por qué pasaba:** para conocer el modelo, `dotnet ef` arranca la configuración de la
aplicación y crea el `EopDbContext`, y la aplicación exige que exista la cadena
`ConnectionStrings:EopDb`. En nuestras computadoras sale de los secretos locales
(*user secrets*), que no están en el repositorio ni en la computadora de GitHub.

**Cómo quedó resuelto** ([PR #137](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/pull/137)):
el paso «Verificar migraciones pendientes» define la variable de entorno
`ConnectionStrings__EopDb` (el doble guion bajo equivale a los dos puntos) apuntando al
SQL Server temporal, con la misma contraseña al azar que usan las pruebas. La variable
existe solo durante ese paso, así que no hay ningún secreto nuevo en el repositorio ni en GitHub.

`has-pending-model-changes` **no se conecta a la base**: compara el modelo del código con
la foto que guardó la última migración. La cadena hace falta para poder crear el contexto.
El paso está ubicado después de «Esperar a que SQL Server esté disponible», pero la
verificación en sí no depende de que el servidor responda.

### Resultados en GitHub Actions (07/12/2026)

| Ejecución | Commit | Resultado observado |
|---|---|---|
| [PR #136](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/47824479740) | `728a930` | **failure** en «Verificar migraciones pendientes» por la cadena de conexión faltante. No se llegaron a ejecutar las pruebas. |
| [PR #137, intento 1](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/47825222394/attempts/1) | `28a89c9` | La verificación de migraciones terminó bien. **failure** en las pruebas: 2401 en total, 2398 aprobadas, 1 fallida y 2 omitidas. |
| [PR #137, intento 2](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/47825222394/attempts/2) | `28a89c9` | **success**. `No changes have been made to the model since the last migration.` 2401 pruebas: 2399 aprobadas, 0 fallidas y 2 omitidas permitidas; 585 ejecutadas de clases `*SqlServerTests`. Compilación con 12 advertencias y 0 errores. |

Cobertura del intento 2, sin migraciones:

| Proyecto | Líneas | Ramas |
|---|---:|---:|
| `EOP.Gestion.Core` | 95,8 % | 91,2 % |
| `EOP.Gestion.Infrastructure` | 99,0 % | 95,8 % |
| `EOP.Gestion.WebApp` | 94,2 % | 83,2 % |
| **Total** | **96,0 %** (7758 de 8085) | **87,2 %** (3534 de 4051) |

**Prueba intermitente detectada:** la que falló en el intento 1 es
`GuardadoYEdicionNavegadorTests.EdicionRechazadaOCerradaConDatosEscritos_NoPierdeNadaSinAvisar`
(prueba de navegador). El intento 2 pasó sin cambiar el código, y la misma prueba también había
fallado en la [ejecución del push a `main` posterior al PR #135](https://github.com/SebastianGonzalez2/EOP-Aplicacion-Gestion/actions/runs/47819039341),
anterior a S4-T01. No la corrige esta tarea: queda pendiente revisarla.

### Resultados de las verificaciones locales

| Verificación | Resultado |
|---|---|
| Restauración de herramientas .NET | Correcto |
| Compilación en Release | Correcto, 12 advertencias |
| Modelo sin cambios pendientes | Correcto |
| Modelo con una propiedad temporal sin migración | Detectado correctamente |
| Código de salida ante cambios pendientes | 1 |
| Pruebas automatizadas totales | 2401 |
| Pruebas aprobadas | 2399 |
| Pruebas fallidas | 0 |
| Pruebas omitidas | 2 |

La propiedad temporal utilizada para comprobar la detección de cambios
pendientes fue eliminada y no forma parte de la implementación.

Al consolidar la documentación en la PR #137 se repitieron las comprobaciones
de EF Core simulando un entorno sin secretos locales:

| Verificación | Resultado |
|---|---|
| Sin la cadena `EopDb` | Falla igual que la PR #136, código de salida 1 |
| Con una cadena que apunta a un servidor inexistente | Correcto, código de salida 0 |
| Con una propiedad temporal sin migración | Detectado, código de salida 1 |
| Pruebas automatizadas con LocalDB | 2401: 2399 aprobadas, 0 fallidas y 2 omitidas permitidas |

La ejecución de GitHub Actions del workflow actualizado ya está verificada
(ver los resultados más arriba). Si se suben commits nuevos, hay que revisar
la ejecución que corresponda a ese commit.

## 13. Rama estable para demostraciones — deploy (08/12/2026)

### Propósito

Se incorpora `deploy` como segunda rama permanente del repositorio. `main` sigue siendo la rama de integración del desarrollo y el punto de partida de las ramas de tarea. `deploy` conserva una versión previamente validada para demostrar al cliente sin incorporar automáticamente los cambios nuevos de `main`.

La rama se creó inicialmente desde el mismo commit de `main` (`c8dc8e9`); esa igualdad no significa que la versión esté validada. En el momento de crearla, las comprobaciones automáticas de ese commit todavía estaban en ejecución.

### Flujo de promoción

```text
Rama de tarea (desde main)
        |
        | PR revisada + CI correcta
        v
      main
        |
        | Validación del código integrado
        | PR main -> deploy + revisión + CI correcta
        v
      deploy
        |
        | CI posterior al merge + prueba del entorno de demo
        v
  Versión apta para demostrar
```

1. Completar e integrar cada tarea a `main` siguiendo la sección 8.
2. Elegir un commit candidato de `main` con la CI correcta. Verificar manualmente las funcionalidades a demostrar, sus criterios de aceptación y los flujos que podrían haberse afectado (regresión).
3. Abrir un PR con **base `deploy` y compare `main`**. No es necesario hacerlo por cada tarea: se pueden agrupar varias funcionalidades ya integradas y validadas.
4. Revisar los cambios, obtener la aprobación del otro integrante y comprobar que el trabajo `compilar-y-probar` del PR termine correctamente. Si llega un commit nuevo a `main` durante la revisión, verificar el nuevo candidato y no usar como evidencia los resultados del anterior.
5. Integrar la promoción mediante **merge commit** (no squash ni rebase), para conservar la ascendencia de las promociones anteriores. Si hay un fallo, no integrar: corregir en una rama de tarea, llevar la corrección a `main` y volver a validar.
6. Comprobar la CI posterior al merge y que la aplicación funcione con la configuración y los datos del entorno de demostración. Identificar el commit de `deploy` efectivamente validado con un tag, por ejemplo `demo-v0.1.0`. Conservar el tag como referencia de la versión mostrada.

No hacer push directo, force push ni borrar `deploy`. No desarrollar funcionalidades ni correcciones directamente en ella. Si `main` falla después de una promoción, `deploy` permanece en el último estado promovido hasta que se apruebe una nueva versión. Si falla el entorno de demostración tras una promoción, no considerar esa versión apta; evaluar la recuperación del último tag validado junto con la compatibilidad de datos y migraciones.

### Controles automáticos y protecciones

En `.github/workflows/ci.yml` se amplían los disparadores `push` y `pull_request` a las dos ramas:

```yaml
on:
  push:
    branches: [main, deploy]
  pull_request:
    branches: [main, deploy]
  workflow_dispatch:
```

Se mantienen todos los pasos existentes: compilación, SQL Server temporal, verificación de migraciones pendientes, pruebas y control de omisiones, cobertura e informes. No se agregan secretos ni se configura un despliegue automático.

La ampliación de CI no equivale a una protección de ramas. El equipo debe configurar y verificar en GitHub las protecciones correspondientes: PR obligatoria, una revisión del otro integrante, check `compilar-y-probar` obligatorio, bloqueo de force push y eliminación, sin excepciones que permitan saltarse estos controles. Es recomendable exigirlas también en `main`. Hasta que estén configuradas, el equipo debe respetar manualmente los controles. Esta actualización de archivos no modifica las protecciones del repositorio.

Para comprobar la ampliación de CI, verificar el resultado del PR de configuración hacia `main` y luego las ejecuciones reales de la primera promoción autorizada hacia `deploy` (PR y push posterior al merge). Registrar sus enlaces y resultados cuando se produzcan; no dar por ejecutadas estas comprobaciones por el solo hecho de modificar el YAML.

### Separación del entorno de demostración

La rama `deploy` protege una versión del código, no una copia de la base de datos ni de los archivos. Si el desarrollo modifica el esquema de una base compartida o los documentos, una versión estable del código podría dejar de funcionar.

Para evitarlo, se recomienda que la demostración utilice una base de datos y almacenamiento de archivos aislados de desarrollo, con datos ficticios, migraciones compatibles y configuración de acceso verificada. Antes de presentar al cliente, comprobar los flujos de autenticación, persistencia y las integraciones que se vayan a mostrar.

La creación de la rama y este cambio de CI no aprovisionan recursos de Azure, no modifican Azure SQL ni Blob Storage y no publican la aplicación en Azure App Service. Esas tareas se gestionan por separado.
