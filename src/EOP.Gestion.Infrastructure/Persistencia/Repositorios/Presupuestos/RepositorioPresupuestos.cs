using System.Data;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos
{
    public class RepositorioPresupuestos : IRepositorioPresupuestos, IRepositorioEnvioPresupuesto, IRepositorioRespuestaPresupuesto,
        IRepositorioAprobacionPresupuesto
    {
        private readonly EopDbContext _context;
        private readonly TimeProvider _reloj;

        public RepositorioPresupuestos(
            EopDbContext context,
            TimeProvider? reloj = null)
        {
            _context = context;
            _reloj = reloj ?? TimeProvider.System;
        }

        public async Task AgregarConCodigoAsignadoAsync(
            Presupuesto presupuesto,
            CancellationToken cancellationToken = default)
        {
            // Pedimos el correlativo a la base y no lo calculamos acá (por ejemplo, con el máximo
            // + 1), porque dos personas creando un presupuesto a la vez leerían el mismo máximo y
            // les tocaría el mismo número. La secuencia de SQL Server entrega cada número una sola
            // vez, aunque haya muchos pedidos simultáneos.
            int correlativo = await ObtenerSiguienteCorrelativoAsync(cancellationToken);

            presupuesto.NumeroCorrelativo = correlativo;

            // FechaCreacion está en UTC; el generador la pasa a hora de Uruguay para el AAAAMMDD.
            presupuesto.Codigo = GeneradorCodigoPresupuesto.GenerarDesdeFechaUtc(
                presupuesto.FechaCreacion,
                presupuesto.NombreProyecto,
                correlativo);

            _context.Presupuestos.Add(presupuesto);

            await _context.SaveChangesAsync(cancellationToken);
        }

        // S4-T14 (US-016, RF-44): asociamos el PDF que ya fue
        // guardado en Azure con el presupuesto correspondiente.
        public async Task<bool> AsociarPdfComercialSiPuedeEditarAsync(
            Presupuesto presupuesto,
            Usuario usuario,
            string referencia,
            string nombreArchivo,
            DateTime fechaCargaUtc,
            CancellationToken cancellationToken = default)
        {
            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.RepeatableRead,
                    cancellationToken);

            // Bloqueamos la fila del presupuesto mientras guardamos.
            // Así evitamos que dos solicitudes simultáneas puedan
            // asociar documentos al mismo presupuesto.
            Presupuesto? presupuestoActual = await _context.Presupuestos
                .FromSqlInterpolated(
                    $"SELECT * FROM Presupuestos WITH (UPDLOCK) WHERE Id = {presupuesto.Id}")
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);

            if (presupuestoActual == null)
            {
                return false;
            }

            Usuario? usuarioActual = await _context.Usuarios
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    actual => actual.Id == usuario.Id,
                    cancellationToken);

            if (usuarioActual == null
                || usuarioActual.EntraObjectId != usuario.EntraObjectId)
            {
                return false;
            }

            // Los permisos pueden haber cambiado mientras
            // se estaba subiendo el archivo a Azure.
            if (!PermisosConceptosPresupuesto.PuedeEditar(
                presupuestoActual, usuarioActual))
            {
                return false;
            }

            if (!presupuestoActual.TieneDatosConfirmados
                || presupuestoActual.ConfirmacionDesactualizada)
            {
                return false;
            }

            // Comprobamos que los datos del presupuesto no hayan
            // cambiado desde que comenzamos la operación.
            if (!ConservaLosDatosDelPresupuesto(
                presupuesto, presupuestoActual))
            {
                return false;
            }

            // S4-T15: si ya había un PDF, este lo sustituye y vuelve a estar vigente.
            // Si el UPDATE falla, la transacción se deshace y queda el PDF anterior.
            presupuestoActual.AsociarPdfComercial(
                referencia, nombreArchivo, fechaCargaUtc);

            // Actualizamos únicamente las propiedades del PDF.
            // No queremos modificar los totales, la cotización
            // ni ningún otro dato económico del presupuesto.
            int filasActualizadas = await _context.Presupuestos
                .Where(actual => actual.Id == presupuestoActual.Id)
                .ExecuteUpdateAsync(
                    cambios => cambios
                        .SetProperty(
                            actual => actual.ReferenciaPdfComercial,
                            presupuestoActual.ReferenciaPdfComercial)
                        .SetProperty(
                            actual => actual.NombrePdfComercial,
                            presupuestoActual.NombrePdfComercial)
                        .SetProperty(
                            actual => actual.PdfComercialDesactualizado,
                            presupuestoActual.PdfComercialDesactualizado)
                        .SetProperty(
                            actual => actual.FechaCargaPdfComercial,
                            presupuestoActual.FechaCargaPdfComercial),
                    cancellationToken);

            if (filasActualizadas != 1)
            {
                return false;
            }

            await transaccion.CommitAsync(cancellationToken);

            return true;
        }

        // S4-T16 (US-017, RF-32): pasa el presupuesto a Para revisión interna.
        //
        // Se hace dentro de una transacción con la fila bloqueada, como al asociar el PDF, porque
        // entre la consulta del caso de uso y este guardado otra persona pudo reemplazar el PDF,
        // guardar cambios, cambiar el estado o modificar los permisos del usuario. Acá se decide
        // con lo que hay realmente en la base, y si algo ya no se cumple no se guarda nada.
        public async Task<EstadoEnviarARevisionInterna> EnviarARevisionInternaSiCumpleAsync(
            int presupuestoId,
            Usuario usuario,
            CancellationToken cancellationToken = default)
        {
            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.RepeatableRead,
                    cancellationToken);

            Presupuesto? presupuestoActual = await _context.Presupuestos
                .FromSqlInterpolated(
                    $"SELECT * FROM Presupuestos WITH (UPDLOCK) WHERE Id = {presupuestoId}")
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);

            if (presupuestoActual == null)
            {
                return EstadoEnviarARevisionInterna.PresupuestoNoEncontrado;
            }

            // Volvemos a leer al usuario: su rol o su estado pueden haber cambiado
            // desde que se abrió la solicitud (RNF-4).
            Usuario? usuarioActual = await _context.Usuarios
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    actual => actual.Id == usuario.Id,
                    cancellationToken);

            if (usuarioActual == null
                || usuarioActual.EntraObjectId != usuario.EntraObjectId
                || !PermisosConceptosPresupuesto.PuedeEnviarARevisionInterna(
                    presupuestoActual, usuarioActual))
            {
                return EstadoEnviarARevisionInterna.AccesoNoPermitido;
            }

            EstadoEnviarARevisionInterna? motivoDeRechazo =
                ReglasRevisionInternaPresupuesto.ObtenerMotivoDeRechazo(presupuestoActual);

            if (motivoDeRechazo != null)
            {
                return motivoDeRechazo.Value;
            }

            EstadoPresupuesto estadoAnterior = presupuestoActual.Estado;

            presupuestoActual.PasarARevisionInterna();

            // Actualizamos solo el estado. Además de la clave pedimos que el estado siga siendo el
            // que leímos, por si algo lo cambió por otro camino. No tocamos totales, cotización
            // ni el PDF: enviar a revisión no modifica el contenido del presupuesto.
            int filasActualizadas = await _context.Presupuestos
                .Where(actual => actual.Id == presupuestoId
                    && actual.Estado == estadoAnterior)
                .ExecuteUpdateAsync(
                    cambios => cambios.SetProperty(
                        actual => actual.Estado,
                        presupuestoActual.Estado),
                    cancellationToken);

            if (filasActualizadas != 1)
            {
                return EstadoEnviarARevisionInterna.NoCompletado;
            }

            await transaccion.CommitAsync(cancellationToken);

            return EstadoEnviarARevisionInterna.Enviado;
        }

        // S4-T18 (US-018, RF-33, RF-34 y RF-36):
        // Registra el envío y confirma la revisión interna
        // dentro de una única transacción.
        public async Task<ResultadoRegistroEnvioPresupuesto> RegistrarEnvioAsync(
            int presupuestoId,
            Usuario usuario,
            MedioEnvioPresupuesto medioEnvio,
            DateOnly fechaEnvio,
            DateOnly fechaActual,
            CancellationToken cancellationToken = default)
        {
            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.RepeatableRead,
                    cancellationToken);

            // Bloqueamos la fila del presupuesto para evitar
            // modificaciones simultáneas durante el registro.
            Presupuesto? presupuestoActual = await _context.Presupuestos
                .FromSqlInterpolated(
                    $"SELECT * FROM Presupuestos WITH (UPDLOCK) WHERE Id = {presupuestoId}")
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);

            if (presupuestoActual == null)
            {
                return new ResultadoRegistroEnvioPresupuesto(
                    EstadoRegistroEnvioPresupuesto.PresupuestoNoEncontrado,
                    "El presupuesto no existe.");
            }

            // Volvemos a consultar al usuario porque su rol
            // o estado pudieron cambiar desde que abrió la pantalla.
            Usuario? usuarioActual = await _context.Usuarios
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    actual => actual.Id == usuario.Id,
                    cancellationToken);

            if (usuarioActual == null
                || usuarioActual.EntraObjectId != usuario.EntraObjectId
                || !PermisosConceptosPresupuesto.PuedeRegistrarEnvio(
                    usuarioActual))
            {
                return new ResultadoRegistroEnvioPresupuesto(
                    EstadoRegistroEnvioPresupuesto.AccesoNoPermitido,
                    "No tenés permiso para registrar el envío.");
            }

            // Comprobamos nuevamente el estado del presupuesto
            // y la vigencia del PDF con los datos de la base.
            string? motivoDeRechazo =
                ReglasEnvioPresupuesto.ObtenerMotivoDeRechazo(
                    presupuestoActual);

            if (motivoDeRechazo != null)
            {
                return new ResultadoRegistroEnvioPresupuesto(
                    EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
                    motivoDeRechazo);
            }

            // La entidad valida el medio, las fechas y el vencimiento
            // antes de modificar sus propiedades.
            try
            {
                presupuestoActual.RegistrarEnvio(
                    medioEnvio,
                    fechaEnvio,
                    fechaActual);
            }
            catch (ArgumentException excepcion)
            {
                return new ResultadoRegistroEnvioPresupuesto(
                    EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
                    excepcion.Message);
            }
            catch (InvalidOperationException excepcion)
            {
                return new ResultadoRegistroEnvioPresupuesto(
                    EstadoRegistroEnvioPresupuesto.CondicionesNoCumplidas,
                    excepcion.Message);
            }

            // Actualizamos únicamente los datos relacionados con el envío.
            // No modificamos los importes, la cotización ni el PDF.
            int filasActualizadas = await _context.Presupuestos
                .Where(actual =>
                    actual.Id == presupuestoId
                    && actual.Estado == EstadoPresupuesto.ParaRevisionInterna)
                .ExecuteUpdateAsync(
                    cambios => cambios
                        .SetProperty(
                            actual => actual.MedioEnvio,
                            presupuestoActual.MedioEnvio)
                        .SetProperty(
                            actual => actual.FechaEnvio,
                            presupuestoActual.FechaEnvio)
                        .SetProperty(
                            actual => actual.FechaVencimiento,
                            presupuestoActual.FechaVencimiento)
                        .SetProperty(
                            actual => actual.Estado,
                            presupuestoActual.Estado),
                    cancellationToken);

            if (filasActualizadas != 1)
            {
                return new ResultadoRegistroEnvioPresupuesto(
                    EstadoRegistroEnvioPresupuesto.NoCompletado,
                    "El presupuesto cambió mientras se registraba el envío.");
            }

            // Confirmamos la transacción únicamente cuando
            // todos los datos se guardaron correctamente.
            await transaccion.CommitAsync(cancellationToken);

            return new ResultadoRegistroEnvioPresupuesto(
                EstadoRegistroEnvioPresupuesto.Registrado);
        }

        // S4-T20 (US-019, RF-35 y RF-73):
        // Registra la respuesta comercial del cliente
        // dentro de una única transacción.
        public async Task<ResultadoRegistroRespuestaPresupuesto> RegistrarRespuestaAsync(
            int presupuestoId,
            Usuario usuario,
            RespuestaClientePresupuesto respuesta,
            MotivoRechazoPresupuesto? motivoRechazo,
            CancellationToken cancellationToken = default)
        {
            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.RepeatableRead,
                    cancellationToken);

            // Bloqueamos el presupuesto para evitar
            // que dos usuarios registren respuestas
            // simultáneamente.
            Presupuesto? presupuestoActual =
                await _context.Presupuestos
                    .FromSqlInterpolated(
                        $"SELECT * FROM Presupuestos WITH (UPDLOCK) WHERE Id = {presupuestoId}")
                    .AsNoTracking()
                    .SingleOrDefaultAsync(cancellationToken);

            if (presupuestoActual == null)
            {
                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.PresupuestoNoEncontrado,
                    "El presupuesto no existe.");
            }

            // Volvemos a consultar al usuario porque
            // sus permisos pudieron cambiar.
            Usuario? usuarioActual = await _context.Usuarios
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    actual => actual.Id == usuario.Id,
                    cancellationToken);

            if (usuarioActual == null
                || usuarioActual.EntraObjectId != usuario.EntraObjectId
                || !PermisosConceptosPresupuesto.PuedeRegistrarRespuesta(
                    usuarioActual))
            {
                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.AccesoNoPermitido,
                    "No tenés permiso para registrar la respuesta del cliente.");
            }

            // S4-T24 (US-019, RF-35 y RF-36):
            // Comprobamos el vencimiento antes de permitir
            // que se registre cualquier respuesta del cliente.
            if (await MarcarVencidoSiCorrespondeAsync(
                presupuestoActual.Id,
                cancellationToken))
            {
                // Confirmamos la transacción para conservar
                // el estado Vencido aunque se rechace la respuesta.
                await transaccion.CommitAsync(cancellationToken);

                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.PresupuestoVencido,
                    "El presupuesto está vencido y no permite registrar respuestas del cliente.");
            }

            // El estado se comprueba nuevamente con
            // la información actual de la base de datos.
            if (!ReglasRespuestaPresupuesto.EstadoPermiteRegistrarRespuesta(
                presupuestoActual.Estado))
            {
                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
                    "El presupuesto debe estar enviado y pendiente de respuesta del cliente.");
            }

            if (!ReglasRespuestaPresupuesto.RespuestaEsValida(respuesta))
            {
                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
                    "La respuesta seleccionada no es válida.");
            }

            // El motivo corresponde únicamente al rechazo.
            if (respuesta != RespuestaClientePresupuesto.Rechazar
                && motivoRechazo.HasValue)
            {
                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
                    "El motivo de rechazo solo corresponde a presupuestos rechazados.");
            }

            // RF-35 y RF-52:
            // Si la aprobación requiere crear un proyecto,
            // todavía no modificamos el presupuesto.
            if (respuesta == RespuestaClientePresupuesto.Aprobar
                && !presupuestoActual.ProyectoId.HasValue)
            {
                bool clienteActivo = await _context.Clientes
                    .AnyAsync(
                        cliente =>
                            cliente.Id == presupuestoActual.ClienteId
                            && cliente.Activo,
                        cancellationToken);

                if (!clienteActivo)
                {
                    return new ResultadoRegistroRespuestaPresupuesto(
                        EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
                        "El cliente debe ser reactivado antes de crear el proyecto.");
                }

                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.RequiereCrearProyecto);
            }

            // La entidad aplica las reglas de negocio
            // antes de modificar sus propiedades.
            try
            {
                presupuestoActual.RegistrarRespuesta(
                    respuesta,
                    motivoRechazo);
            }
            catch (InvalidOperationException excepcion)
            {
                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas,
                    excepcion.Message);
            }

            // Actualizamos únicamente los datos relacionados
            // con la respuesta del cliente.
            // Conservamos los importes, la cotización,
            // los datos del envío y la referencia del PDF.
            int filasActualizadas = await _context.Presupuestos
                .Where(actual =>
                    actual.Id == presupuestoId
                    && actual.Estado ==
                        EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)
                .ExecuteUpdateAsync(
                    cambios => cambios
                        .SetProperty(
                            actual => actual.Estado,
                            presupuestoActual.Estado)
                        .SetProperty(
                            actual => actual.MotivoRechazo,
                            presupuestoActual.MotivoRechazo)
                        .SetProperty(
                            actual => actual.PdfComercialDesactualizado,
                            presupuestoActual.PdfComercialDesactualizado),
                    cancellationToken);

            if (filasActualizadas != 1)
            {
                return new ResultadoRegistroRespuestaPresupuesto(
                    EstadoRegistroRespuestaPresupuesto.NoCompletada,
                    "El presupuesto cambió mientras se registraba la respuesta.");
            }

            // Confirmamos la transacción solamente
            // cuando todos los datos se guardaron.
            await transaccion.CommitAsync(cancellationToken);

            return new ResultadoRegistroRespuestaPresupuesto(
                EstadoRegistroRespuestaPresupuesto.Registrada);
        }

        // S4-T27 (US-027, RF-35 y RF-52): abre la transacción en la que se crea el proyecto y se
        // aprueba el presupuesto.
        //
        // El repositorio de proyectos recibe este mismo EopDbContext (hay uno solo por pedido), así
        // que lo que guarda entra en esta transacción sin que tenga que saber que existe.
        //
        // Usamos RepeatableRead, como en las demás operaciones del presupuesto: lo que se lee queda
        // bloqueado hasta el final. Si leímos que el cliente y el responsable están activos, nadie
        // los puede inactivar hasta que terminemos.
        public async Task<IBloqueoPresupuesto> BloquearPresupuestoAsync(
            int presupuestoId,
            CancellationToken cancellationToken = default)
        {
            IDbContextTransaction transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.RepeatableRead,
                    cancellationToken);

            try
            {
                // Con UPDLOCK una sola operación a la vez puede tener la fila. La segunda espera acá
                // y, cuando le toca, ya ve lo que guardó la primera.
                // Las pruebas con SQLite no entienden UPDLOCK y tampoco lo necesitan: ahí abrir la
                // transacción ya reserva toda la base.
                if (_context.Database.IsSqlServer())
                {
                    await _context.Database.ExecuteSqlAsync(
                        $"SELECT Id FROM Presupuestos WITH (UPDLOCK) WHERE Id = {presupuestoId}",
                        cancellationToken);
                }
            }
            catch
            {
                // Si no pudimos bloquear, nadie va a recibir el turno para liberarlo.
                await transaccion.DisposeAsync();

                throw;
            }

            return new BloqueoPresupuesto(transaccion);
        }

        // S4-T24 (US-019, RF-35 y RF-36):
        // Comprobamos si el presupuesto venció mientras
        // el usuario completaba la creación del proyecto.
        // Se ejecuta con el presupuesto bloqueado.
        public async Task<bool> MarcarVencidoSiCorrespondeAsync(
            int presupuestoId,
            CancellationToken cancellationToken = default)
        {
            Presupuesto? presupuestoActual = await _context.Presupuestos
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    actual => actual.Id == presupuestoId,
                    cancellationToken);

            if (presupuestoActual == null)
            {
                return false;
            }

            return await MarcarVencidoSiCorrespondeAsync(
                presupuestoActual,
                cancellationToken);
        }

        // S4-T24: centralizamos la comprobación y persistencia
        // del vencimiento para reutilizarla en las respuestas
        // comerciales y en la aprobación con proyecto nuevo.
        private async Task<bool> MarcarVencidoSiCorrespondeAsync(
            Presupuesto presupuestoActual,
            CancellationToken cancellationToken)
        {
            // Obtenemos la fecha actual utilizando
            // la zona horaria de Uruguay.
            DateTime fechaActualUtc = _reloj.GetUtcNow().UtcDateTime;

            DateOnly fechaActual = DateOnly.FromDateTime(
                ZonaHorariaUruguay.ConvertirUtcALocal(fechaActualUtc));

            if (!presupuestoActual.MarcarVencidoSiCorresponde(fechaActual))
            {
                return false;
            }

            // Actualizamos solamente el estado.
            // No modificamos los datos económicos,
            // el motivo de rechazo ni el PDF comercial.
            int filasActualizadas = await _context.Presupuestos
                .Where(actual =>
                    actual.Id == presupuestoActual.Id
                    && actual.Estado ==
                        EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)
                .ExecuteUpdateAsync(
                    cambios => cambios.SetProperty(
                        actual => actual.Estado,
                        EstadoPresupuesto.Vencido),
                    cancellationToken);

            if (filasActualizadas != 1)
            {
                throw new InvalidOperationException(
                    "No se pudo actualizar el vencimiento del presupuesto.");
            }

            return true;
        }

        public async Task<bool> AprobarConProyectoNuevoAsync(
            int presupuestoId,
            int proyectoId,
            CancellationToken cancellationToken = default)
        {
            Presupuesto? presupuestoActual = await _context.Presupuestos
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    actual => actual.Id == presupuestoId,
                    cancellationToken);

            if (presupuestoActual == null
                || presupuestoActual.ProyectoId.HasValue
                || !ReglasRespuestaPresupuesto.EstadoPermiteRegistrarRespuesta(presupuestoActual.Estado))
            {
                return false;
            }

            presupuestoActual.AprobarConProyectoNuevo(proyectoId);

            // Actualizamos solo el estado y el vínculo: los importes, la cotización, el PDF y los
            // datos del envío quedan como estaban. Las condiciones van también en el UPDATE, así un
            // presupuesto ya respondido o con proyecto no se modifica aunque se llame sin el turno.
            int filasActualizadas = await _context.Presupuestos
                .Where(actual =>
                    actual.Id == presupuestoId
                    && actual.ProyectoId == null
                    && actual.Estado ==
                        EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente)
                .ExecuteUpdateAsync(
                    cambios => cambios
                        .SetProperty(
                            actual => actual.ProyectoId,
                            presupuestoActual.ProyectoId)
                        .SetProperty(
                            actual => actual.Estado,
                            presupuestoActual.Estado),
                    cancellationToken);

            return filasActualizadas == 1;
        }

        private static bool ConservaLosDatosDelPresupuesto(
            Presupuesto presupuesto,
            Presupuesto presupuestoActual)
        {
            return presupuesto.FechaConfirmacion == presupuestoActual.FechaConfirmacion
                && presupuesto.TotalUYUConfirmado == presupuestoActual.TotalUYUConfirmado
                && presupuesto.TotalUSDConfirmado == presupuestoActual.TotalUSDConfirmado
                && presupuesto.CotizacionConfirmada == presupuestoActual.CotizacionConfirmada
                && presupuesto.FechaCotizacionConfirmada == presupuestoActual.FechaCotizacionConfirmada
                && presupuesto.NombreProyecto == presupuestoActual.NombreProyecto
                && presupuesto.FechaCreacion == presupuestoActual.FechaCreacion
                && presupuesto.ClienteId == presupuestoActual.ClienteId
                && presupuesto.TipoProyectoId == presupuestoActual.TipoProyectoId
                && presupuesto.PlazoVigenciaDias == presupuestoActual.PlazoVigenciaDias
                && presupuesto.ResponsableId == presupuestoActual.ResponsableId
                && presupuesto.Estado == presupuestoActual.Estado;
        }

        // Una secuencia no se deshace con una transacción: si el guardado falla después de pedir
        // el número (por ejemplo, el cliente no existe), ese número se pierde y el siguiente
        // presupuesto sale con el que sigue. Es el comportamiento normal de SQL Server y los
        // requerimientos no piden una numeración sin saltos. A cambio, nunca se repite un número.
        private async Task<int> ObtenerSiguienteCorrelativoAsync(
            CancellationToken cancellationToken)
        {
            // Usamos ToListAsync y no SingleAsync porque SingleAsync haría que EF envolviera la
            // consulta en otra, y SQL Server no permite NEXT VALUE FOR dentro de una subconsulta.
            List<int> resultado = await _context.Database
                .SqlQueryRaw<int>("SELECT NEXT VALUE FOR [" + EopDbContext.NombreSecuenciaPresupuestos + "] AS [Value]")
                .ToListAsync(cancellationToken);

            return resultado.Single();
        }
    }
}