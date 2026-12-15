using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Presupuestos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S4-T22 (US-019, RF-35 y RF-44): recorrido completo de una Solicitud de modificación con SQL Server
// real: se registra la solicitud, se edita, se carga un PDF nuevo y se vuelve a revisión interna.
public class SolicitudModificacionSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();

    private static readonly DateOnly FechaEnvio = new(2026, 12, 13);
    private static readonly DateTime FechaConfirmacion = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime FechaCargaPdfNuevo = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private int _presupuestoId;
    private Usuario _supervisor = null!;
    private Usuario _operadorResponsable = null!;
    private Usuario _operadorAjeno = null!;

    public async Task InitializeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync();

        _supervisor = CrearUsuario("Supervisor", "supervisor@eop.com.uy", RolUsuario.Supervisor);
        _operadorResponsable = CrearUsuario("Operador responsable", "responsable@eop.com.uy", RolUsuario.Operador);
        _operadorAjeno = CrearUsuario("Operador ajeno", "ajeno@eop.com.uy", RolUsuario.Operador);

        var cliente = new Cliente
        {
            Nombre = "Cliente de prueba S.A.",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456",
            Activo = true
        };

        var tipoProyecto = new TipoProyecto { Nombre = "Iluminación" };

        contexto.AddRange(_supervisor, _operadorResponsable, _operadorAjeno, cliente, tipoProyecto);
        await contexto.SaveChangesAsync();

        var presupuesto = new Presupuesto
        {
            Codigo = "PRES-20261212-PROYECTO-0001",
            NumeroCorrelativo = 1,
            NombreProyecto = "Proyecto de prueba",
            ClienteId = cliente.Id,
            TipoProyectoId = tipoProyecto.Id,
            ResponsableId = _operadorResponsable.Id,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.ParaRevisionInterna,
            FechaCreacion = FechaConfirmacion.AddHours(-1)
        };

        presupuesto.ConfirmarDatosEconomicos(4000m, 100m, 40m, new DateOnly(2026, 12, 11), FechaConfirmacion);
        presupuesto.AsociarPdfComercial("propuestas-comerciales/original.pdf", "Propuesta comercial.pdf", FechaConfirmacion.AddMinutes(30));
        presupuesto.RegistrarEnvio(MedioEnvioPresupuesto.WhatsApp, FechaEnvio, FechaEnvio);

        contexto.Presupuestos.Add(presupuesto);
        await contexto.SaveChangesAsync();

        _presupuestoId = presupuesto.Id;
    }

    public async Task DisposeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.EnsureDeletedAsync();
    }

    private static Usuario CrearUsuario(string nombre, string correo, RolUsuario rol) => new()
    {
        NombreCompleto = nombre,
        CorreoCorporativo = correo,
        Rol = rol,
        Activo = true,
        EntraObjectId = Guid.NewGuid().ToString()
    };

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);

    private async Task<Presupuesto> LeerPresupuestoAsync()
    {
        using EopDbContext contexto = CrearContexto();
        return await contexto.Presupuestos.AsNoTracking().SingleAsync(p => p.Id == _presupuestoId);
    }

    private async Task RegistrarSolicitudAsync(Usuario? usuario = null)
    {
        using EopDbContext contexto = CrearContexto();

        ResultadoRegistroRespuestaPresupuesto resultado = await new RepositorioPresupuestos(contexto)
            .RegistrarRespuestaAsync(
                _presupuestoId,
                usuario ?? _supervisor,
                RespuestaClientePresupuesto.SolicitudDeModificacion,
                null);

        Assert.Equal(EstadoRegistroRespuestaPresupuesto.Registrada, resultado.Estado);
    }

    private async Task<bool> CargarPdfNuevoAsync(Usuario usuario)
    {
        Presupuesto presupuesto = await LeerPresupuestoAsync();

        using EopDbContext contexto = CrearContexto();

        return await new RepositorioPresupuestos(contexto).AsociarPdfComercialSiPuedeEditarAsync(
            presupuesto,
            usuario,
            "propuestas-comerciales/nuevo.pdf",
            "Propuesta comercial.pdf",
            FechaCargaPdfNuevo);
    }

    private async Task<EstadoEnviarARevisionInterna> EnviarARevisionAsync(Usuario usuario)
    {
        using EopDbContext contexto = CrearContexto();
        return await new RepositorioPresupuestos(contexto).EnviarARevisionInternaSiCumpleAsync(_presupuestoId, usuario);
    }

    // Lo que hace guardar cambios económicos en el borrador: la confirmación y el PDF quedan
    // desactualizados desde el guardado.
    private async Task GuardarModificacionEconomicaAsync()
    {
        using EopDbContext contexto = CrearContexto();

        Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
        presupuesto.MarcarConfirmacionDesactualizada();
        presupuesto.MarcarPdfComercialDesactualizado();
        await contexto.SaveChangesAsync();
    }

    private async Task ReconfirmarAsync(decimal totalUyu, decimal totalUsd)
    {
        using EopDbContext contexto = CrearContexto();

        Presupuesto presupuesto = await contexto.Presupuestos.SingleAsync(p => p.Id == _presupuestoId);
        presupuesto.ConfirmarDatosEconomicos(totalUyu, totalUsd, 40m, new DateOnly(2026, 12, 11), FechaConfirmacion.AddDays(2));
        await contexto.SaveChangesAsync();
    }

    [FactConSqlServer]
    public async Task LaSolicitudCambiaElEstadoYDesactualizaElPdfJuntos()
    {
        await RegistrarSolicitudAsync();

        Presupuesto presupuesto = await LeerPresupuestoAsync();

        Assert.Equal(EstadoPresupuesto.SolicitudDeModificacionDelCliente, presupuesto.Estado);
        Assert.True(presupuesto.PdfComercialDesactualizado);
        Assert.Equal("propuestas-comerciales/original.pdf", presupuesto.ReferenciaPdfComercial);
        Assert.False(presupuesto.ConfirmacionDesactualizada);
    }

    [FactConSqlServer]
    public async Task ElOperadorNoPuedeRegistrarLaSolicitud_NiSiEsResponsable()
    {
        using EopDbContext contexto = CrearContexto();

        ResultadoRegistroRespuestaPresupuesto resultado = await new RepositorioPresupuestos(contexto)
            .RegistrarRespuestaAsync(
                _presupuestoId,
                _operadorResponsable,
                RespuestaClientePresupuesto.SolicitudDeModificacion,
                null);

        Assert.Equal(EstadoRegistroRespuestaPresupuesto.AccesoNoPermitido, resultado.Estado);

        Presupuesto presupuesto = await LeerPresupuestoAsync();
        Assert.Equal(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, presupuesto.Estado);
        Assert.True(presupuesto.PdfComercialVigente);
    }

    [FactConSqlServer]
    public async Task SinPdfNuevo_NoPuedeVolverARevisionInterna()
    {
        await RegistrarSolicitudAsync();

        Assert.Equal(EstadoEnviarARevisionInterna.SinPdfVigente, await EnviarARevisionAsync(_supervisor));

        Assert.Equal(
            EstadoPresupuesto.SolicitudDeModificacionDelCliente,
            (await LeerPresupuestoAsync()).Estado);
    }

    [FactConSqlServer]
    public async Task SinModificacionesEconomicas_PdfNuevoYRevisionSinReconfirmar()
    {
        await RegistrarSolicitudAsync();

        Presupuesto antes = await LeerPresupuestoAsync();

        Assert.True(await CargarPdfNuevoAsync(_supervisor));
        Assert.Equal(EstadoEnviarARevisionInterna.Enviado, await EnviarARevisionAsync(_supervisor));

        Presupuesto despues = await LeerPresupuestoAsync();

        Assert.Equal(EstadoPresupuesto.ParaRevisionInterna, despues.Estado);
        Assert.True(despues.PdfComercialVigente);
        Assert.Equal("propuestas-comerciales/nuevo.pdf", despues.ReferenciaPdfComercial);
        Assert.Equal<DateTime?>(FechaCargaPdfNuevo, despues.FechaCargaPdfComercial);

        // La confirmación económica original sigue vigente: no se pidió reconfirmar.
        Assert.False(despues.ConfirmacionDesactualizada);
        Assert.Equal(antes.FechaConfirmacion, despues.FechaConfirmacion);
        Assert.Equal(antes.TotalUYUConfirmado, despues.TotalUYUConfirmado);
        Assert.Equal(antes.TotalUSDConfirmado, despues.TotalUSDConfirmado);
    }

    [FactConSqlServer]
    public async Task ConModificacionesEconomicas_ExigeReconfirmarYCargarPdfNuevo()
    {
        await RegistrarSolicitudAsync();
        await GuardarModificacionEconomicaAsync();

        // Sin reconfirmar no se puede cargar el PDF ni volver a revisión.
        Assert.False(await CargarPdfNuevoAsync(_supervisor));
        Assert.Equal(EstadoEnviarARevisionInterna.ConfirmacionDesactualizada, await EnviarARevisionAsync(_supervisor));

        await ReconfirmarAsync(4500m, 112.5m);

        // Reconfirmar no devuelve la vigencia al PDF.
        Assert.Equal(EstadoEnviarARevisionInterna.SinPdfVigente, await EnviarARevisionAsync(_supervisor));

        Assert.True(await CargarPdfNuevoAsync(_supervisor));
        Assert.Equal(EstadoEnviarARevisionInterna.Enviado, await EnviarARevisionAsync(_supervisor));

        Presupuesto presupuesto = await LeerPresupuestoAsync();

        Assert.Equal(EstadoPresupuesto.ParaRevisionInterna, presupuesto.Estado);
        Assert.Equal<decimal?>(4500m, presupuesto.TotalUYUConfirmado);
        Assert.False(presupuesto.ConfirmacionDesactualizada);
    }

    [FactConSqlServer]
    public async Task ElOperadorResponsablePuedeCargarElPdfNuevoYVolverARevision()
    {
        await RegistrarSolicitudAsync();

        Assert.True(await CargarPdfNuevoAsync(_operadorResponsable));
        Assert.Equal(EstadoEnviarARevisionInterna.Enviado, await EnviarARevisionAsync(_operadorResponsable));
    }

    [FactConSqlServer]
    public async Task UnOperadorAjenoNoPuedeCargarElPdfNiVolverARevision()
    {
        await RegistrarSolicitudAsync();

        Presupuesto antes = await LeerPresupuestoAsync();

        Assert.False(await CargarPdfNuevoAsync(_operadorAjeno));
        Assert.Equal(EstadoEnviarARevisionInterna.AccesoNoPermitido, await EnviarARevisionAsync(_operadorAjeno));

        Presupuesto despues = await LeerPresupuestoAsync();

        Assert.Equal(EstadoPresupuesto.SolicitudDeModificacionDelCliente, despues.Estado);
        Assert.Equal(antes.ReferenciaPdfComercial, despues.ReferenciaPdfComercial);
        Assert.True(despues.PdfComercialDesactualizado);
    }

    [FactConSqlServer]
    public async Task LaSolicitudNoSePuedeRegistrarSiElPresupuestoYaNoEstaPendiente()
    {
        await RegistrarSolicitudAsync();

        using EopDbContext contexto = CrearContexto();

        ResultadoRegistroRespuestaPresupuesto resultado = await new RepositorioPresupuestos(contexto)
            .RegistrarRespuestaAsync(
                _presupuestoId,
                _supervisor,
                RespuestaClientePresupuesto.SolicitudDeModificacion,
                null);

        Assert.Equal(EstadoRegistroRespuestaPresupuesto.CondicionesNoCumplidas, resultado.Estado);
        Assert.Equal(
            EstadoPresupuesto.SolicitudDeModificacionDelCliente,
            (await LeerPresupuestoAsync()).Estado);
    }
}
