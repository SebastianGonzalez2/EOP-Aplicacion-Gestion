# Sistema de Gestión EOP

Aplicación web de gestión para **EOP (Estudios, Obras y Proyectos)**, una empresa de servicios energéticos (ESCO) de Montevideo. Centraliza presupuestación, proyectos, documentación, facturación y catálogo de materiales.

Proyecto Integrador — Universidad ORT Uruguay. Equipo de 2 integrantes. 8 sprints de 2 semanas, del 26/10/2026 al 14/02/2027.

> Este archivo define las instrucciones técnicas y de trabajo del proyecto.
> **No sustituye el anteproyecto ni los requerimientos funcionales y no funcionales.**
> Antes de escribir código, leé este archivo y consultá en `docs/` los requisitos
> aplicables a la tarea. Ante contradicciones, informalas y solicitá una decisión
> antes de implementar; no inventes ni cambies reglas de negocio.
>
> El equipo trabaja con dos asistentes distintos: Codex lee este archivo
> automáticamente, y Claude Code llega hasta acá desde `CLAUDE.md`. Cualquier
> cambio en las instrucciones de los asistentes se hace **en este archivo**, no en el otro.

---

## Stack

| Capa | Tecnología |
|---|---|
| Lenguaje | C# |
| Framework | ASP.NET Core MVC sobre .NET 10 LTS |
| Vistas | Razor Views, HTML, CSS, Bootstrap, JavaScript |
| ORM | Entity Framework Core (code first, con migraciones) |
| Base de datos | SQL Server en desarrollo · Azure SQL Database en producción |
| Identidad | Microsoft Entra ID + Microsoft.Identity.Web + MFA |
| Archivos | Azure Blob Storage (privado) |
| IA | OpenAI API — transcripción de audios y análisis de relevamientos |
| Audio | MediaRecorder API del navegador |
| Excel | ClosedXML |
| Gantt | Frappe Gantt |
| Gráficos | Chart.js |
| Cotizaciones | datosUruguay API (USD/UYU, datos del BCU) |
| Hosting | Azure App Service |

**Fuera del alcance de la primera versión** (no implementar, aunque aparezca mencionado en documentación vieja):

- Azure AI Document Intelligence / OCR de facturas — las facturas se registran **manualmente**
- Generación del Word de propuesta comercial mediante IA — EOP la prepara afuera y sube el PDF
- Sincronización automática de precios con Fivisa
- Pantallas de administración de tipos de proyecto, tipos de documento y unidades (son conjuntos fijos)
- Azure WebJobs dedicados al vencimiento de presupuestos — se comprueba al listar, consultar u operar, sin tarea programada (RF-36 / US-020)
- Envío automático de propuestas comerciales por correo o WhatsApp, incluido Azure Communication Services Email — EOP realiza el envío por fuera de la aplicación y registra medio y fecha; WhatsApp Click to Chat solo abre la conversación (RF-34 / US-018)

---

## Arquitectura

**Monolito modular.** Una sola aplicación web, con responsabilidades internas separadas por área funcional: presupuestación, proyectos, gestión documental, clientes, proveedores, materiales, facturas y administración de usuarios.

Separar siempre presentación, lógica de negocio, persistencia e integraciones externas:

- Los **Controllers** coordinan la solicitud, no contienen reglas de negocio
- Las **reglas de negocio** van en servicios reutilizables
- El **acceso a datos** pasa por EF Core
- Cada **integración externa** se encapsula en su propio servicio, nunca se llama desde un Controller

### Estructura de la solución

```
EOP.Gestion.slnx
├── src/
│   ├── EOP.Gestion.Core/              ← no referencia a ningún otro proyecto
│   │   ├── Entidades/                 ← por módulo
│   │   ├── ServiciosDominio/
│   │   ├── CasosDeUso/                ← por módulo
│   │   ├── Interfaces/
│   │   ├── DTOs/
│   │   └── Comun/
│   ├── EOP.Gestion.Infrastructure/    ← referencia a Core
│   │   ├── Persistencia/              ← DbContext, Configuraciones, Migraciones, Repositorios
│   │   ├── Consultas/                 ← servicios de consulta para listados (ver «Repositorios»), por módulo
│   │   ├── Telefonia/                 ← reglas de numeración telefónica por país (libphonenumber)
│   │   ├── Almacenamiento/            ← Blob Storage
│   │   ├── Integraciones/             ← OpenAi, DatosUruguay
│   │   └── Excel/                     ← ClosedXML
│   └── EOP.Gestion.WebApp/            ← referencia a Core e Infrastructure
│       ├── Controllers/  Views/  ViewModels/  Autorizacion/  wwwroot/
└── tests/
    └── EOP.Gestion.Tests/             ← xUnit
```

**Dirección de las dependencias:** `WebApp → Core ← Infrastructure`.
`Core` no referencia a nadie. Si alguna vez hace falta agregarle una referencia,
hay código en la capa equivocada.

### Dónde va cada cosa

- **`ServiciosDominio/`** — reglas de negocio puras, que valen siempre: validar un
  RUT, calcular el margen de un presupuesto, decidir si un presupuesto está vencido.
  No saben de base de datos ni de pantallas, y se testean sin infraestructura.
- **`CasosDeUso/`** — orquestan una operación completa del usuario. «Registrar
  factura de compra» busca el proveedor, valida, pide la cotización, guarda y
  actualiza los indicadores. Usan servicios de dominio e interfaces, nunca EF Core
  directamente.
- **`Interfaces/`** — contratos de persistencia e integraciones que `Core` necesita
  y que `Infrastructure` implementa.
- **`DTOs/`** — datos que cruzan la frontera de `Core`. Los `ViewModels` de la capa
  web son otra cosa y viven en `WebApp`.
- **`Comun/`** — tipos y validaciones compartidas entre módulos.

Si una regla sirve para más de un caso de uso, es servicio de dominio. Si describe
un flujo que el usuario reconoce como una acción, es caso de uso.

### Repositorios

Se usa el patrón Repositorio para que `Core` no dependa de EF Core. Tres reglas:

1. **Uno por agregado, nunca genérico.** `IRepositorioPresupuestos`, no `IRepositorio<T>`.
2. **Los métodos se nombran según lo que necesita el caso de uso**, no según la tabla:
   `ObtenerVigentesDelCliente(id)`, no `GetAll()` para filtrar afuera.
3. **Nunca devolver `IQueryable`** desde la interfaz. Si se devuelve, EF Core se filtró
   a `Core` y se pierde el desacoplamiento.

**Excepción:** los listados con filtros combinables y los indicadores económicos no
pasan por repositorios. Van por servicios de consulta en `Infrastructure` que usan EF
Core directamente y devuelven DTOs. Meterlos en los repositorios los infla hasta
volverlos inmanejables.

El contexto de EF Core es `EopDbContext` (`Infrastructure/Persistencia`). Cada entidad tiene
su `DbSet` ahí y su mapeo en una clase propia dentro de `Persistencia/Configuraciones`.

**Duplicados al guardar.** Cuando un dato debe ser único, el caso de uso consulta antes si ya
existe (para dar el mensaje), pero la respuesta definitiva la da el índice único de la base,
porque dos solicitudes simultáneas pueden pasar las dos la consulta previa. Todos los
repositorios lo resuelven de la misma forma:

- Se atrapa el error solo con `catch (DbUpdateException excepcion) when (IndicesUnicos.RepitioElIndice(excepcion, IndicesUnicos.<Índice>))`
  y se devuelve un resultado de duplicado (por ejemplo `false`) para que el caso de uso muestre el
  mismo mensaje que en el caso normal.
- No se atrapa cualquier `DbUpdateException` ni se vuelve a consultar la base para deducir si era
  un duplicado: cualquier otro error sigue de largo hasta el manejo de errores de la aplicación.
- Cada índice nuevo que se use así se agrega a `IndicesUnicos` y a `IndicesUnicosTests`.

---

## Reglas que todo código debe cumplir

Vienen de los requerimientos no funcionales. No son sugerencias.

**Seguridad y acceso**

- **RNF-4** — Todo control de acceso se verifica **del lado del servidor**. Ocultar un botón en la vista no es control de acceso.
- **RNF-3** — Autenticación mediante Entra ID con MFA. La app no gestiona contraseñas.
- **RNF-2 / RNF-11** — Ningún secreto, cadena de conexión ni credencial de servicio externo va en el código ni en archivos versionados.
- **RNF-5** — Los documentos son privados. No hay URLs públicas a archivos.
- **RNF-9** — Toda comunicación por HTTPS.

**Datos**

- **RNF-10 / RNF-18** — Toda validación se hace del lado del servidor. La validación en el navegador es comodidad, no control.
- **RNF-21** — Todo RUT ingresado o modificado se valida en el servidor con la misma regla para todos los módulos: 12 dígitos, prefijo 01–22, serie distinta de 000000, sufijo 001 y dígito verificador correcto. No afirmar que esta validación certifica la existencia del RUT.
- **RNF-6** — Los archivos van a Blob Storage. En la base quedan los datos estructurados y la referencia. Nunca el binario.
- **RNF-1** — Toda acción destructiva pide confirmación explícita cuando corresponde según los requerimientos. La excepción de RF-18 se aplica exclusivamente a las filas propuestas por el análisis mediante IA; eliminar conceptos agregados manualmente al presupuesto, incluido el margen, sí requiere confirmación.

**Integraciones**

- **RNF-13** — Si un servicio externo falla, la aplicación sigue funcionando y lo informa. Nunca se rompe la operación entera.
- **RNF-12** — Los errores y las llamadas a servicios externos se registran.

**Interfaz**

- **RNF-14** — Adaptable a distintos tamaños de pantalla (Bootstrap).
- **RNF-19 / RNF-20** — Toda operación que demore muestra avance o retroalimentación visual.
- **RNF-17** — El sistema debe poder extenderse sin reescribir lo existente.

---

## Reglas de negocio transversales

**Roles.** Tres, fijos: `Administrador`, `Supervisor`, `Operador`.

No existen permisos individuales, ni excepciones por usuario, ni creación de roles nuevos. Además del rol, hay restricciones por responsabilidad o participación en un proyecto. Siempre verificadas en el servidor.

Nunca se puede dejar al sistema sin administradores activos.

**Estados de presupuesto.** Exactamente estos ocho, escritos así:

```
Borrador
Para revisión interna
Enviado / pendiente de respuesta del cliente
Aprobado
Rechazado
Solicitud de modificación del cliente
Vencido
Cancelado
```

Editables: Borrador, Para revisión interna, Solicitud de modificación del cliente.

**Códigos internos.** Los genera el sistema, nunca el usuario:

- Presupuesto: `PRES-AAAAMMDD-<NOMBRE DEL PROYECTO>-####` (correlativo global de 4 cifras)
- Factura de venta: `FV-####`
- Factura de compra: `FC-####`

**Bajas.** Clientes y usuarios no se eliminan: se inactivan. Los documentos de proyecto y las facturas se eliminan de forma **lógica**; el archivo original se conserva en Blob Storage.

**Proyecto y presupuesto.** Un proyecto tiene como máximo un presupuesto, y un presupuesto pertenece como máximo a un proyecto.

**Facturas.** Toda factura activa pertenece a exactamente un proyecto. No se editan los datos de una factura ya guardada ni se reasigna a otro proyecto. El PDF original es obligatorio.

**Monedas.** Importes y monedas originales se conservan siempre. Las conversiones usan la cotización válida de datosUruguay que corresponda a la operación según sus requerimientos. Como regla general, si no hay cotización utilizable, se rechaza el guardado de la operación que requiere la conversión y se informa el motivo; no se guardan conversiones pendientes como definitivas. **Excepción para borradores de presupuesto (RF-29 y RF-31):** si no hay cotización válida o la publicada no puede representarse o conservarse con exactitud, se permite editar y guardar el borrador conforme a sus propias validaciones, sin presentar totales convertidos como definitivos ni confirmar los datos económicos. No se redondea, trunca ni sustituye por una publicación anterior una cotización positiva que no se pueda conservar con exactitud. Se conservan los valores económicos previamente confirmados hasta una nueva confirmación exitosa.

**Precios del catálogo.** Al tomar un precio para un presupuesto, se copia como valor histórico de ese presupuesto. Actualizar el catálogo después no modifica presupuestos anteriores. EOP aprobó que el concepto conserve cuatro datos históricos: nombre del material, unidad, precio unitario y moneda (DT-11).

**Fechas y zona horaria.** Las fechas se guardan en UTC. Para mostrarlas, armar el código del presupuesto o filtrar por día se convierten a la hora de Uruguay (`America/Montevideo`) con `ZonaHorariaUruguay` (`Core/Comun`), una sola vez y nunca con la zona horaria del servidor.

---

## Diseño visual

Toda vista, componente o estilo nuevo o modificado sigue la guía aprobada en
[`docs/diseno-visual/diseno-visual.md`](./docs/diseno-visual/diseno-visual.md) (alternativa A — Corporativa moderna).
Antes de tocar la interfaz, leé las secciones de los componentes que vas a usar y
reutilizá sus tokens, clases y patrones; no inventes colores, tipografías ni componentes
que la guía ya resuelve. Si algo no está cubierto, resolvelo con los tokens existentes y
proponé el agregado a la guía. La Skill `frontend-design` puede usarse como apoyo, pero
ante cualquier diferencia prevalece `docs/diseno-visual/diseno-visual.md`.

---

## Convenciones

**Código** — Convenciones estándar de C# y .NET. Nombres descriptivos en clases, métodos y variables. Comentarios solo donde el código no se explica solo.

**Idioma** — Entidades, propiedades y textos de interfaz en español, siguiendo el vocabulario del documento (Presupuesto, Proveedor, Relevamiento, Concepto). Palabras clave y tipos del framework en inglés, como corresponde.

**Ramas** — Dos ramas permanentes: `main` (integración del desarrollo) y `deploy` (última versión validada para demostraciones al cliente). Nunca se trabaja directamente sobre ninguna de ellas. Crear una rama por tarea desde `main` actualizado; reutilizarla si ya existe:

```
feat/US-053-validaciones-cliente
fix/US-042-restricciones-acceso
```

**Promoción a `deploy`** — El flujo normal es rama de tarea → PR a `main` → validación del código integrado → PR de `main` a `deploy`.

- Antes de abrir o aprobar la PR a `deploy`, comprobar que el commit candidato de `main` pasó la integración continua, que las funcionalidades a demostrar cumplen sus criterios de aceptación y que las pruebas manuales de regresión no detectan problemas. Si `main` cambia, repetir las comprobaciones necesarias sobre el nuevo candidato.
- La PR a `deploy` debe tener las comprobaciones de CI aprobadas y revisión del otro integrante. Si hay errores, corregirlos en una rama de tarea e integrar primero a `main`; no promover una versión fallida o no validada.
- No hacer pushes directos, force push ni borrar `deploy`. No sincronizarla automáticamente con cada cambio de `main`. Para las promociones usar merge commit (no squash ni rebase), para conservar la ascendencia de los cambios ya promovidos.
- Después del merge, comprobar la CI de `deploy` y la ejecución en el entorno de demostración antes de presentarla al cliente. Marcar las versiones relevantes con tags, por ejemplo `demo-v0.1.0`.
- La rama no sustituye un entorno de ejecución: para las demostraciones se recomienda una base de datos y almacenamiento de archivos aislados de desarrollo, con migraciones, datos y configuración compatibles. No usar datos reales ni secretos en el código o en las pruebas. La creación de la rama no configura Azure ni acredita que la versión inicial haya sido validada.

Las reglas anteriores son obligatorias para el equipo y los asistentes; su aplicación automática mediante protecciones de GitHub requiere configurar las reglas del repositorio.

**Commits** — Mensaje descriptivo que empieza con la referencia:

```
US-053: validar RUT y correos obligatorios en alta de cliente
S1-T03: configurar DbContext y migración inicial
```

**Pull requests** — Todo cambio entra por PR, revisada por el otro integrante. Las ramas de tarea apuntan a `main`; las promociones de versiones validadas apuntan de `main` a `deploy`. Antes de aprobar se verifica que compile, funcione y no rompa lo existente, que la CI termine correctamente y que se cumplan los criterios de aceptación aplicables. Las versiones de entregas se marcan con tags.

### Estilo de código: claridad y facilidad de comprensión

Estas convenciones de estilo didáctico se aplican al código de producción de `src/EOP.Gestion.Core/`, `src/EOP.Gestion.Infrastructure/` y `src/EOP.Gestion.WebApp/`, tanto para Claude Code como para Codex. Para el proyecto de pruebas se aplica la excepción indicada al final de esta sección. Las reglas de seguridad, autorización y arquitectura siguen vigentes en todo el repositorio.

**1. Priorizar claridad sobre brevedad**

El código debe estar pensado para un estudiante con conocimientos básicos e intermedios de programación que necesita entender su funcionamiento.

No busques escribir la menor cantidad posible de líneas. Si una solución requiere algunas líneas adicionales pero resulta significativamente más fácil de entender, preferila.

Esto no significa duplicar código ni introducir complejidad innecesaria. Queremos código sencillo, correcto y mantenible.

**2. Utilizar estructuras de control explícitas**

- Preferir `if`, `else if` y `else` claramente escritos.
- Utilizar llaves `{ }`, incluso cuando un bloque tenga una sola instrucción.
- Evitar operadores ternarios (`condicion ? valor1 : valor2`) cuando un `if/else` sea más claro.
- Evitar expresiones `switch` compactas si un `switch` tradicional se entiende mejor.
- Evitar combinar múltiples condiciones complejas en una sola expresión difícil de leer.
- Evitar operadores de acceso condicional (`?.`) y coalescencia nula (`??`) cuando oculten decisiones relevantes o hagan menos claro el flujo. Se permiten cuando su significado es inmediato.
- Mantener los tipos anulables (`Usuario?`, `string?`, etc.) cuando correspondan. Son parte del sistema de tipos de C# y no deben eliminarse por preferencias de estilo.

**3. Nombres descriptivos**

Utilizar nombres de clases, métodos, propiedades y variables claros y descriptivos, preferentemente en español siguiendo las convenciones del proyecto.

Evitar abreviaturas poco evidentes. Preferir `cantidadAdministradoresActivos` antes que `cantAdmin`, y `usuarioEncontrado` antes que nombres genéricos.

**4. Métodos fáciles de seguir**

- Organizar el código en pasos lógicos.
- Separar validaciones, operaciones y resultados cuando mejore la comprensión.
- Evitar métodos excesivamente largos que mezclen responsabilidades.
- Evitar expresiones lambda complejas cuando existan alternativas más legibles.
- Evitar encadenamientos largos de métodos cuando dificulten comprender el resultado.
- No introducir patrones, abstracciones, clases auxiliares o librerías que la funcionalidad no necesite.
- Utilizar características normales de C#, EF Core y ASP.NET Core cuando sean apropiadas. No sacrificar seguridad, eficiencia o integridad de los datos por evitar una sintaxis que sea necesaria.

**5. Comentarios explicativos en español**

Los comentarios deben tener un lenguaje natural, claro y relativamente informal, parecido a una explicación entre compañeros de facultad.

Comentar principalmente:

- Por qué existe una validación importante.
- Qué regla de negocio se está aplicando.
- Qué hace una operación que no resulta evidente a primera vista.
- Por qué se eligió una solución técnica que requiere explicación.

No agregar comentarios por obligación a cada línea. Evitar comentarios excesivamente técnicos, ceremoniosos o que simplemente repitan el código.

No eliminar, resumir ni reescribir los comentarios explicativos existentes del estudiante por considerarlos largos o redundantes. Si un comentario contiene un error conceptual real, señalarlo y explicar la corrección antes de modificarlo.

**6. Código didáctico sin sacrificar calidad**

La simplicidad de escritura no debe comprometer:

- Seguridad y autorización.
- Validaciones del servidor.
- Integridad y consistencia de los datos.
- Manejo correcto de errores.
- Seguridad ante operaciones concurrentes.
- Separación de responsabilidades.
- Capacidad de realizar pruebas.
- Rendimiento razonable.

Cuando una solución técnicamente correcta requiera código menos sencillo, implementarla correctamente y agregar una explicación clara de cómo funciona.

**7. Explicar las implementaciones**

Al finalizar una tarea, explicar en términos sencillos:

- Qué se implementó.
- Qué archivos se modificaron y por qué.
- Cómo se relacionan las clases principales.
- Cuál es el recorrido de una operación.
- Qué validaciones se realizan.
- Qué pruebas se ejecutaron.

**8. Escribir directamente los roles en los atributos de autorización**

Cuando un Controller o una acción necesite restringir el acceso por rol, escribir los nombres
de los roles permitidos directamente en el atributo `[Authorize]`, sin crear una
constante auxiliar para agruparlos ni armar la cadena con `nameof`.

Ejemplo para una acción disponible para Administrador o Supervisor:

```csharp
[Authorize(Roles = "Administrador,Supervisor")]
```

- Usar exactamente los nombres definidos en `RolUsuario`: `Administrador`, `Supervisor`
  y `Operador`. Si se cambia el nombre de un rol, revisar también los atributos
  que lo mencionen, porque las cadenas de texto no se actualizan automáticamente.
- Separar los roles con comas significa que alcanza con tener **uno** de ellos.
- Para acciones que solo requieren una sesión iniciada, utilizar `[Authorize]`
  sin especificar `Roles`.
- Aplicar las restricciones correspondientes **en cada acción**, incluidos los métodos
  `GET` que muestran formularios restringidos y los métodos `POST` que procesan datos.
  Restringir la pantalla no sustituye la autorización de la operación en el servidor.
- Esta regla es una convención de legibilidad: nunca debe ampliar los permisos
  establecidos por los requerimientos ni sustituir las verificaciones de seguridad.

### Excepción de estilo para `tests/EOP.Gestion.Tests/`

El proyecto de pruebas unitarias y de integración queda exceptuado **únicamente de las convenciones de estilo didáctico** de los apartados 1 a 7 anteriores. Esta excepción también se aplica a los archivos auxiliares de pruebas dentro de esa carpeta. No se extiende al código de producción ni a otros proyectos.

En las pruebas:

- Priorizar buenas prácticas profesionales de testing en C#, .NET y xUnit. Elegir soluciones idiomáticas, concisas y mantenibles, sin adaptar artificialmente cada prueba a un formato de explicación para principiantes.
- Usar cuando corresponda pruebas parametrizadas (`[Theory]`, `[InlineData]`), expresiones lambda, LINQ, helpers, fixtures y sintaxis compacta; no exigir `if/else` verbosos ni nombres de variables deliberadamente extensos por motivos didácticos.
- Los nombres de las pruebas deben comunicar el comportamiento verificado. No es obligatorio escribir comentarios explicativos en español ni agregar comentarios que repitan el código; comentar solo cuando aporte contexto relevante.
- Reutilizar los patrones, herramientas e infraestructura de pruebas existentes y evitar duplicación, complejidad o abstracciones innecesarias.
- **Conservar los comentarios explicativos existentes del estudiante**. No eliminarlos, abreviarlos ni reescribirlos solo para compactar el código; si un comentario contiene un error conceptual, señalarlo y explicarlo antes de proponer su corrección.
- Al finalizar tareas exclusivamente de testing, informar de forma concisa qué escenarios se cubrieron, qué archivos cambiaron y qué pruebas se ejecutaron o fallaron. Si el usuario solicita una explicación pedagógica, brindarla.

**Esta excepción no relaja la corrección, calidad, cobertura, independencia o aislamiento de las pruebas.** Tampoco modifica las reglas de seguridad, arquitectura, trazabilidad, alcance, integración continua ni el flujo de Git y Pull Requests. Todo el código de producción sigue sujeto a las convenciones didácticas anteriores.

---

## Fuentes de verdad y trazabilidad

`AGENTS.md` establece las convenciones técnicas, la arquitectura y las instrucciones de trabajo para los asistentes. La especificación funcional proviene del anteproyecto corregido en Word. Los archivos Markdown de `docs/` son copias de trabajo de ese documento y deben mantenerse sincronizados con él.

La documentación ya está cargada en `docs/`. Para implementar una tarea, seguí este procedimiento:

1. Identificá la User Story (US), los requerimientos funcionales (RF), los no funcionales (RNF) y las restricciones de alcance relacionados.
2. Leé las **secciones aplicables** de `docs/historias-de-usuario/user-stories.md`, `docs/requerimientos/requerimientos-funcionales.md`, `docs/requerimientos/requerimientos-no-funcionales.md` y `docs/requerimientos/alcance.md`. No es necesario cargar completos todos los documentos en cada tarea.
3. Inspeccioná el código y la configuración existentes para reutilizar lo ya implementado y evitar duplicaciones.
4. Respetá el alcance concreto de la tarea y sus dependencias. No adelantes tareas posteriores ni inventes requisitos o reglas.
5. Si detectás contradicciones entre documentación, instrucciones, pedido actual o código, **informalas antes de modificar el comportamiento**; no resuelvas diferencias de negocio por tu cuenta.
6. Después de implementar, explicá los archivos modificados, las pruebas realizadas y la trazabilidad entre tarea, US y RF/RNF.

Si cambia el anteproyecto original, actualizá también las copias Markdown correspondientes de `docs/` antes de tratarlas como vigentes.

El tablero de Trello `EOP - Sistema de Gestion` tiene cinco listas: Product Backlog, Sprint Backlog, In Progress, Testing, Done. Las tareas se nombran `S<sprint>-T<nn> [categoría] descripción (<horas>h)`.

---

## Horas estimadas — regla obligatoria para asistentes de IA

Las horas estimadas de las tareas son estimaciones internas del equipo y **deben ignorarse por completo**. No las busques, consultes, analices, interpretes ni menciones, salvo que el usuario lo solicite expresamente. Si aparecen incidentalmente en el título, la descripción o la documentación de una tarea, ignorá ese dato.

**Nunca utilices las horas estimadas** para planificar, dividir tareas, asignar duraciones a etapas, dimensionar, limitar, simplificar, recortar o ampliar el trabajo. Tampoco ajustes la implementación para que coincida con una estimación, ni repartas horas entre pasos por iniciativa propia.

La planificación y la implementación deben basarse en los requerimientos (RF/RNF), historias de usuario, criterios de aceptación, dependencias, estado real del código, complejidad técnica y buenas prácticas. **El alcance y la calidad determinan el trabajo necesario; las horas estimadas no intervienen en ninguna decisión.**

---

## Qué NO hacer

- No implementar funcionalidad que esté fuera del alcance de la primera versión
- No inventar reglas de negocio: si el requerimiento no lo dice, preguntá
- No poner secretos en el código ni en `appsettings.json` versionado
- No hacer validación solo en el navegador
- No guardar archivos en la base de datos
- No eliminar físicamente registros que el documento define como baja lógica
- No hacer push directo a `main` ni a `deploy`

---

## Pendiente de definir

- Convención de nombres de las pruebas

La integración continua ya está implementada en [`.github/workflows/ci.yml`](./.github/workflows/ci.yml) y se explica en [`docs/infraestructura/integracion-continua.md`](./docs/infraestructura/integracion-continua.md) (S2-T36).
