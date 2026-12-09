# S4-T28 — Revisión del modelo de proyectos

Revisión de análisis: no se modificó código ni reglas de negocio. Se contrastó lo implementado en S4-T03 (tabla `Proyectos`), S4-T04 (formulario), S4-T05 (participantes) y el listado, la ficha y el cambio de estado con US-025, US-026, US-027 y US-030 y con RF-48, RF-51, RF-52 y RF-56.

## 1. Resultado

No se encontraron errores ni contradicciones con los requerimientos. Lo que falta del modelo corresponde a tareas posteriores y se detalla en la sección 3.

## 2. Qué se verificó

| Tema | Resultado | Dónde |
|---|---|---|
| Atributos y tipos | Correcto. Fechas como `DateOnly`/`date`, `FechaCreacion` en UTC, nombre de 200 caracteres (igual que `Presupuesto.NombreProyecto`, que se traslada al proyecto). | `Proyecto.cs`, `ProyectoConfiguracion.cs` |
| Relaciones | Cliente, tipo de proyecto y responsable con clave foránea `Restrict`. Participantes con clave compuesta `(ProyectoId, UsuarioId)`, que impide duplicados. | `ProyectoConfiguracion.cs`, `ParticipanteProyectoConfiguracion.cs` |
| Código `PRO-AAAAMMDD-NOMBRE-####` | Lo arma el sistema, usa el día de Uruguay, no cambia al editar el nombre. El correlativo sale de `SecuenciaProyectos` (1 a 9999, sin ciclo), independiente de la de presupuestos, con índices únicos en `Codigo` y `NumeroCorrelativo`. | `GeneradorCodigoProyecto.cs`, `RepositorioProyectos.cs` |
| Estados | Los cinco de RF-51, con restricción CHECK. Todo proyecto nuevo queda en Pendiente de inicio y el estado no se elige. | `EstadoProyecto.cs`, `CrearProyecto.cs` |
| Fechas | Ambas obligatorias; finalización igual o posterior al inicio, con una sola regla reutilizable. | `ValidadorFechasProyecto.cs`, `CrearProyecto.cs` |
| Responsable | Se valida activo en el servidor y entra como participante sin duplicarse. | `CrearProyecto.cs`, `Proyecto.IncorporarParticipante` |
| Permisos | Crear es solo Supervisor y Administrador; consultar, los tres roles; en cada acción GET y POST. | `ProyectosController.cs` |
| Migraciones | Las dos migraciones coinciden con el modelo (`has-pending-model-changes`: sin cambios pendientes). | `Persistencia/Migraciones` |

## 3. Lo que todavía no existe (no es un error)

- **Vínculo presupuesto–proyecto.** `Presupuesto` aún no tiene `ProyectoId`. Es viable: columna anulable en `Presupuesto`, clave foránea `Restrict` e índice único filtrado `WHERE [ProyectoId] IS NOT NULL`, como ya anticipó la revisión S2-T29. Con eso la base garantiza «un presupuesto, un proyecto» y «un proyecto, un presupuesto». Entra con las tareas de aprobación y vínculo.
- **Aprobación + creación del proyecto en una sola operación (US-027).** Es viable: el `EopDbContext` es uno solo por solicitud y no hay estrategia de reintentos, por lo que un único `SaveChanges` (o una transacción explícita, como ya se usa en `RepositorioConceptosPresupuesto`) deja todo o nada. El correlativo de la secuencia no se deshace si algo falla; es aceptable, porque nunca se repite y no se exige numeración sin saltos.
- **Medio de comunicación.** Lo aporta el envío registrado del presupuesto; el proyecto no tiene ese campo, y así debe seguir.

## 4. Conclusiones de diseño para la creación derivada

1. `CrearProyecto` valida y guarda en un solo paso, y `AgregarConCodigoAsignadoAsync` hace su propio `SaveChanges`. Para la creación derivada no hay que duplicar las reglas: conviene reutilizar el armado y la validación de los datos del proyecto y que el guardado se combine con el cambio del presupuesto en la misma operación de `Infrastructure`.
2. `CrearProyecto` exige un cliente activo. Si el cliente de un presupuesto se inactiva después de crearlo, la creación derivada lo rechazaría; US-027 no define ese caso, por lo que debe consultarse antes de implementarlo.
3. Al agregar `Presupuesto.ProyectoId`, la clave foránea debe ser `Restrict` (no `Cascade`), igual que el resto de las relaciones de `Presupuesto`.

## 5. Observaciones menores

- El MER nombra `ProyectoParticipante` y `NombreProyecto`; el código usa `ParticipanteProyecto` y `Nombre`. Es solo de nombres, sin efecto en el modelo.
- La base no impone que la finalización sea posterior al inicio; lo hace el servidor (RNF-10 y RNF-18), como se registró en S4-T04. Cuando se implemente la modificación (US-029) debe validar las fechas resultantes con `ValidadorFechasProyecto`.

## 6. Pruebas

Compilación sin errores. Se ejecutaron las pruebas de proyectos, presupuestos, índices únicos y migraciones contra SQL Server real (LocalDB): 387 correctas, 0 fallidas, 0 omitidas.
