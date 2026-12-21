using EOP.Gestion.Core.DTOs.Documentos;
using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Consultas.Documentos;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S5-T07: la consulta del listado de documentos (US-034, RF-60) en SQL Server real, donde la búsqueda
// por nombre depende de la intercalación y los comodines de LIKE de la base. Tipos: 1 Plano, 2 Contrato, 3 Informe.
public class ConsultarDocumentosProyectoSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private int _proyectoId;
    private int _otroProyectoId;
    private int _usuarioId;

    public async Task InitializeAsync()
    {
        if (!ServidorSqlDePrueba.EstaDisponible)
        {
            return;
        }

        using EopDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync();

        var cliente = new Cliente
        {
            Nombre = "Cliente de prueba",
            Rut = "215521750017",
            CorreoContacto = "cliente@ejemplo.com",
            NumeroWhatsApp = "+59899123456"
        };
        var usuario = new Usuario
        {
            NombreCompleto = "Ana Pérez",
            CorreoCorporativo = "ana@eop.com.uy",
            Rol = RolUsuario.Supervisor,
            Activo = true
        };
        contexto.AddRange(cliente, usuario);
        await contexto.SaveChangesAsync();

        int tipoProyectoId = (await contexto.TiposProyecto.FirstAsync()).Id;
        var proyecto = CrearProyecto(1, cliente.Id, usuario.Id, tipoProyectoId);
        var otroProyecto = CrearProyecto(2, cliente.Id, usuario.Id, tipoProyectoId);
        contexto.Proyectos.AddRange(proyecto, otroProyecto);
        await contexto.SaveChangesAsync();

        _proyectoId = proyecto.Id;
        _otroProyectoId = otroProyecto.Id;
        _usuarioId = usuario.Id;
    }

    public async Task DisposeAsync()
    {
        if (ServidorSqlDePrueba.EstaDisponible)
        {
            using EopDbContext contexto = CrearContexto();
            await contexto.Database.EnsureDeletedAsync();
        }
    }

    [FactConSqlServer]
    public async Task SinCriterios_DevuelveSoloLosDelProyectoConTodosSusDatos()
    {
        await AgregarAsync(_proyectoId, "Plano año 1.pdf", 1, new DateTime(2026, 12, 20, 15, 30, 0), 4096);
        await AgregarAsync(_otroProyectoId, "De otro.pdf", 1, new DateTime(2026, 12, 20, 15, 30, 0));

        DocumentoListadoDto documento = Assert.Single(await ConsultarAsync(_proyectoId));

        Assert.Equal(
            ("Plano año 1.pdf", "Plano", new DateTime(2026, 12, 20, 15, 30, 0), "Ana Pérez", 4096L),
            (documento.NombreArchivo, documento.NombreTipoDocumento, documento.FechaSubida, documento.NombreUsuarioQueSubio,
                documento.TamanioEnBytes));
    }

    [FactConSqlServer]
    public async Task Nombre_NoDistingueMayusculasYAceptaUnaParte()
    {
        await AgregarAsync(_proyectoId, "Plano Planta BAJA.pdf", 1, new DateTime(2026, 12, 20, 15, 0, 0));
        await AgregarAsync(_proyectoId, "Contrato.pdf", 2, new DateTime(2026, 12, 20, 16, 0, 0));

        DocumentoListadoDto encontrado = Assert.Single(await ConsultarAsync(_proyectoId, nombre: " planta baja "));

        Assert.Equal("Plano Planta BAJA.pdf", encontrado.NombreArchivo);
    }

    [FactConSqlServer]
    public async Task Nombre_TomaLosComodinesDeLikeComoTexto()
    {
        await AgregarAsync(_proyectoId, "informe 100%.pdf", 3, new DateTime(2026, 12, 20, 15, 0, 0));
        await AgregarAsync(_proyectoId, "informe final.pdf", 3, new DateTime(2026, 12, 20, 16, 0, 0));
        await AgregarAsync(_proyectoId, "informe_v2.pdf", 3, new DateTime(2026, 12, 20, 17, 0, 0));
        await AgregarAsync(_proyectoId, "informe-v2.pdf", 3, new DateTime(2026, 12, 20, 18, 0, 0));

        Assert.Equal(["informe 100%.pdf"], (await ConsultarAsync(_proyectoId, nombre: "100%")).Select(d => d.NombreArchivo));
        Assert.Equal(["informe_v2.pdf"], (await ConsultarAsync(_proyectoId, nombre: "e_v")).Select(d => d.NombreArchivo));
        Assert.Empty(await ConsultarAsync(_proyectoId, nombre: "[a-z]"));
    }

    [FactConSqlServer]
    public async Task Fecha_CubreElDiaCompletoEnUruguayConLimitesExactos()
    {
        // Uruguay es UTC-3: su día 20/12 va de las 03:00 UTC del 20 hasta las 03:00 UTC del 21 (sin incluirlas).
        await AgregarAsync(_proyectoId, "a-antes.pdf", 1, new DateTime(2026, 12, 20, 2, 59, 59));
        await AgregarAsync(_proyectoId, "b-inicio.pdf", 1, new DateTime(2026, 12, 20, 3, 0, 0));
        await AgregarAsync(_proyectoId, "c-final.pdf", 1, new DateTime(2026, 12, 21, 2, 59, 59));
        await AgregarAsync(_proyectoId, "d-despues.pdf", 1, new DateTime(2026, 12, 21, 3, 0, 0));

        List<DocumentoListadoDto> del20 = await ConsultarAsync(_proyectoId, fechaSubida: new DateTime(2026, 12, 20, 18, 45, 0));

        Assert.Equal(["c-final.pdf", "b-inicio.pdf"], del20.Select(d => d.NombreArchivo));
    }

    [FactConSqlServer]
    public async Task Criterios_SeCombinanYNingunoTraeDocumentosDeOtroProyecto()
    {
        await AgregarAsync(_proyectoId, "plano-hoy.pdf", 1, new DateTime(2026, 12, 20, 15, 0, 0));
        await AgregarAsync(_proyectoId, "plano-ayer.pdf", 1, new DateTime(2026, 12, 19, 15, 0, 0));
        await AgregarAsync(_proyectoId, "contrato-hoy.pdf", 2, new DateTime(2026, 12, 20, 16, 0, 0));
        await AgregarAsync(_otroProyectoId, "plano-hoy-ajeno.pdf", 1, new DateTime(2026, 12, 20, 17, 0, 0));

        List<DocumentoListadoDto> resultado = await ConsultarAsync(
            _proyectoId, nombre: "hoy", tipoDocumentoId: 1, fechaSubida: new DateTime(2026, 12, 20));

        Assert.Equal(["plano-hoy.pdf"], resultado.Select(d => d.NombreArchivo));
        Assert.Equal(["contrato-hoy.pdf"], (await ConsultarAsync(_proyectoId, tipoDocumentoId: 2)).Select(d => d.NombreArchivo));
    }

    [FactConSqlServer]
    public async Task Orden_LosMasRecientesPrimeroYElIdDesempata()
    {
        await AgregarAsync(_proyectoId, "viejo.pdf", 1, new DateTime(2026, 12, 18, 12, 0, 0));
        await AgregarAsync(_proyectoId, "empate-1.pdf", 1, new DateTime(2026, 12, 20, 12, 0, 0));
        await AgregarAsync(_proyectoId, "empate-2.pdf", 1, new DateTime(2026, 12, 20, 12, 0, 0));

        List<DocumentoListadoDto> resultado = await ConsultarAsync(_proyectoId);

        Assert.Equal(["empate-2.pdf", "empate-1.pdf", "viejo.pdf"], resultado.Select(d => d.NombreArchivo));
    }

    private async Task<List<DocumentoListadoDto>> ConsultarAsync(
        int proyectoId, string? nombre = null, int? tipoDocumentoId = null, DateTime? fechaSubida = null)
    {
        using EopDbContext contexto = CrearContexto();

        return await new ConsultarDocumentosProyecto(contexto).EjecutarAsync(proyectoId, nombre, tipoDocumentoId, fechaSubida);
    }

    private async Task AgregarAsync(int proyectoId, string nombre, int tipoDocumentoId, DateTime fechaSubidaUtc, long tamanio = 2048)
    {
        using EopDbContext contexto = CrearContexto();

        contexto.DocumentosProyecto.Add(new DocumentoProyecto
        {
            ProyectoId = proyectoId,
            TipoDocumentoId = tipoDocumentoId,
            NombreArchivo = nombre,
            ReferenciaArchivo = $"documentos-proyecto/{Guid.NewGuid():N}.pdf",
            TamanioEnBytes = tamanio,
            FechaSubida = fechaSubidaUtc,
            SubidoPorId = _usuarioId
        });
        await contexto.SaveChangesAsync();
    }

    private static Proyecto CrearProyecto(int numero, int clienteId, int responsableId, int tipoProyectoId) => new()
    {
        Codigo = $"PRO-20261221-OBRA-{numero:0000}",
        NumeroCorrelativo = numero,
        Nombre = $"Obra {numero}",
        ClienteId = clienteId,
        ResponsableId = responsableId,
        TipoProyectoId = tipoProyectoId,
        FechaInicio = new DateOnly(2026, 12, 21),
        FechaEstimadaFinalizacion = new DateOnly(2027, 2, 21),
        FechaCreacion = new DateTime(2026, 12, 21, 15, 0, 0)
    };

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);
}
