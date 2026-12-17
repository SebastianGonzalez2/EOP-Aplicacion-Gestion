# S4-T34 — Pruebas de aprobación y creación de proyectos

**Proyecto:** EOP — Sistema de Gestión
**Sprint:** 4
**Fecha:** 17/12/2026
**Historias de usuario:** US-019 y US-027.
**Requerimientos funcionales:** RF-35, RF-52, RF-56 y RF-73.
**Requerimientos no funcionales:** RNF-1, RNF-4, RNF-10 y RNF-18.

## 1. Objetivo

Verificar el funcionamiento de la aprobación de presupuestos
y la creación derivada de proyectos, comprobando la integridad
de las relaciones, las transacciones, las cancelaciones y
la ausencia de registros duplicados.

## 2. Entorno de pruebas

Las verificaciones se realizaron utilizando:

- ASP.NET Core MVC.
- xUnit.
- SQL Server local.
- Bases de datos temporales de pruebas.
- Autenticación mediante Microsoft Entra ID simulado.

No se utilizaron datos reales de clientes ni se realizaron
operaciones sobre la base de datos publicada en Azure.

## 3. Pruebas existentes

Se revisaron y ejecutaron las pruebas relacionadas con:

- Aprobación de presupuestos con proyecto existente.
- Creación de proyectos desde presupuestos.
- Relación única entre presupuesto y proyecto.
- Validación de clientes y responsables activos.
- Validación cronológica de fechas.
- Restricciones por rol.
- Cancelación del formulario.
- Cancelación de operaciones en ejecución.
- Reversión de transacciones ante errores.
- Prevención de duplicados ante solicitudes concurrentes.

Se reutilizó la cobertura existente para evitar duplicar
innecesariamente casos de prueba.

## 4. Nuevas pruebas incorporadas

Se incorporaron cinco casos de integración que verifican
el recorrido desde la aplicación web hasta SQL Server.

| ID | Escenario | Resultado |
|---|---|---|
| T34-01 | Creación derivada como Supervisor | Correcto |
| T34-02 | Creación derivada como Administrador | Correcto |
| T34-03 | Reenvío del formulario de creación | Correcto |
| T34-04 | Inactivación del cliente con el formulario abierto | Correcto |
| T34-05 | Error de persistencia, reversión y reintento | Correcto |

### 4.1. Creación derivada

Se comprobó que el proyecto conserva el nombre,
cliente y tipo provenientes del presupuesto.

También se verificó que los valores manipulados
mediante solicitudes HTTP no sustituyen dichos datos.

El proyecto se crea en Pendiente de inicio,
con su código interno y el responsable incorporado
automáticamente como participante.

El presupuesto queda Aprobado y vinculado al
proyecto creado.

La aplicación redirige correctamente a la ficha
del nuevo proyecto.

### 4.2. Prevención de duplicados

Se simuló el reenvío de un formulario de creación
que ya había sido procesado.

Se comprobó que:

- No se crea un segundo proyecto.
- No se duplica el participante.
- Se conserva el vínculo existente.
- No se modifican nuevamente los datos del presupuesto.

### 4.3. Cliente inactivado durante la operación

Se simuló la inactivación del cliente después de
abrir el formulario de creación derivada.

El servidor rechazó la operación sin crear
proyectos ni participantes.

El presupuesto conservó sus datos y el cliente
no fue reactivado automáticamente.

### 4.4. Integridad transaccional

Se provocó un error controlado en SQL Server
durante la actualización del presupuesto.

Se comprobó que:

- No se registra la aprobación.
- No permanece un proyecto parcialmente creado.
- No permanecen participantes asociados.
- Se informa al usuario que la operación falló.
- Es posible reintentar correctamente.

Al eliminar el error simulado, el nuevo intento
creó un único proyecto con su participante
y registró la aprobación correspondiente.

## 5. Resultados

### 5.1. Nuevas pruebas de integración

| Total | Correctas | Fallidas | Omitidas |
|---|---|---|---|
| 5 | 5 | 0 | 0 |

### 5.2. Suite completa del sistema

| Total | Correctas | Fallidas | Omitidas |
|---|---|---|---|
| 2962 | 2960 | 0 | 2 |

La compilación finalizó correctamente.

Las dos pruebas omitidas de la suite completa
no se consideran pruebas superadas.
Su identificación queda pendiente de revisión.

## 6. Archivos incorporados

- [ConfirmarDatosSqlServerTests.CreacionDerivada.cs](../../../tests/EOP.Gestion.Tests/Integracion/ConfirmarDatosSqlServerTests.CreacionDerivada.cs).
- Este documento de resultados.

No se modificó código de producción,
entidades ni migraciones.

## 7. Limitaciones y verificaciones pendientes

Las pruebas se realizaron sobre el entorno local,
sin acceder al entorno publicado en Azure.

El control del vencimiento durante la aprobación
corresponde a S4-T24 y deberá verificarse nuevamente
sobre la versión integrada de main.

Los resultados obtenidos corresponden a la rama
de trabajo de S4-T34.

La aceptación definitiva queda sujeta a la revisión
del equipo y a la integración continua.

## 8. Conclusión

Las verificaciones realizadas permiten comprobar
la integridad de la creación derivada de proyectos,
la relación entre presupuesto y proyecto, la
reversión de operaciones incompletas y la
prevención de registros duplicados.

Las cinco pruebas incorporadas finalizaron
correctamente y la suite completa no presentó
pruebas fallidas.