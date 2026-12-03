# Evidencia de CP-S3-100

Registro de errores durante el cierre de sesión. Verificación del 03/12/2026 sobre `main` en el commit
`5f51b2a`, con la aplicación en entorno `Testing`, SQL Server LocalDB con bases descartables y Entra ID simulado.

| Archivo | Contenido |
| --- | --- |
| [resultados-ejecucion.txt](resultados-ejecucion.txt) | Resultado de las pruebas y de la regresión |
| [camino1-logs.txt](camino1-logs.txt), [consola](camino1-consola.txt), [pantalla](camino1-pantalla.html) | Falla al guardar uno de dos presupuestos |
| [camino2-guardar-logs.txt](camino2-guardar-logs.txt), [consola](camino2-guardar-consola.txt), [pantalla](camino2-guardar-pantalla.html) | Falla general al guardar |
| [camino2-descartar-logs.txt](camino2-descartar-logs.txt), [consola](camino2-descartar-consola.txt), [pantalla](camino2-descartar-pantalla.html) | Falla general al descartar |
| [VerificacionCpS3100Tests.cs.txt](VerificacionCpS3100Tests.cs.txt) | Código de las pruebas temporales |

Los archivos `*-logs.txt` tienen las entradas registradas durante el `POST /Cuenta/CerrarSesion`. Los de
consola incluyen toda la salida de cada prueba.

## Cómo repetirlo

1. Partir del commit `5f51b2a`.
2. Copiar `VerificacionCpS3100Tests.cs.txt` a `tests/EOP.Gestion.Tests/Integracion/`, sin la extensión `.txt`.
3. Declarar `partial` la clase `GestionCambiosPendientesSqlServerTests`.
4. Definir `EOP_PRUEBAS_SQLSERVER` con un SQL Server de prueba y `EOP_EVIDENCIA` con una carpeta existente.
5. Ejecutar `dotnet test` con `--filter "FullyQualifiedName~CpS3100"` y comprobar que no haya omitidas.

## Cambios sobre los originales

Se reemplazaron las rutas locales por `<copia-main>` o `<repo>` y se omitieron los tokens antifalsificación
de las pantallas. Los informes TRX no se copiaron porque incluyen datos del equipo local. Los datos que
aparecen en las pantallas son ficticios.
