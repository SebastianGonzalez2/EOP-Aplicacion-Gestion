using EOP.Gestion.Core.Entidades.Clientes;
using EOP.Gestion.Core.Entidades.Documentos;
using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Documentos;
using EOP.Gestion.Tests.Compartido;
using Microsoft.EntityFrameworkCore;

namespace EOP.Gestion.Tests.Integracion;

// S5-T06: la tabla de documentos creada por la migración, en SQL Server real (US-033, RF-59).
public class DocumentosProyectoSqlServerTests : IAsyncLifetime
{
    private readonly string _cadenaConexion = ServidorSqlDePrueba.CrearCadenaParaBaseNueva();
    private int _proyectoId;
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
            NombreCompleto = "Usuario de prueba",
            CorreoCorporativo = "prueba@eop.com.uy",
            Rol = RolUsuario.Supervisor,
            Activo = true
        };
        contexto.AddRange(cliente, usuario);
        await contexto.SaveChangesAsync();

        var proyecto = new Proyecto
        {
            Codigo = "PRO-20261221-OBRA-0001",
            NumeroCorrelativo = 1,
            Nombre = "Obra",
            ClienteId = cliente.Id,
            ResponsableId = usuario.Id,
            TipoProyectoId = (await contexto.TiposProyecto.FirstAsync()).Id,
            FechaInicio = new DateOnly(2026, 12, 21),
            FechaEstimadaFinalizacion = new DateOnly(2027, 2, 21),
            FechaCreacion = new DateTime(2026, 12, 21, 15, 0, 0)
        };
        contexto.Proyectos.Add(proyecto);
        await contexto.SaveChangesAsync();

        _proyectoId = proyecto.Id;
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
    public async Task Agregar_ConservaTodosLosDatos()
    {
        await GuardarAsync(_ => { });

        using EopDbContext contexto = CrearContexto();
        DocumentoProyecto guardado = await contexto.DocumentosProyecto.SingleAsync();
        DocumentoProyecto esperado = CrearDocumento();
        esperado.Id = guardado.Id;
        Assert.Equivalent(esperado, guardado, strict: true);
    }

    public static TheoryData<string, Action<DocumentoProyecto>> DatosQueLaBaseRechaza => new()
    {
        { "FK_DocumentosProyecto_Proyectos_ProyectoId", d => d.ProyectoId = 999 },
        { "FK_DocumentosProyecto_TiposDocumento_TipoDocumentoId", d => d.TipoDocumentoId = 999 },
        { "FK_DocumentosProyecto_Usuarios_SubidoPorId", d => d.SubidoPorId = 999 },
        { "CK_DocumentosProyecto_ArchivoNoVacio", d => d.NombreArchivo = " " },
        { "CK_DocumentosProyecto_ArchivoNoVacio", d => d.ReferenciaArchivo = " " },
        { "CK_DocumentosProyecto_TamanioPositivo", d => d.TamanioEnBytes = 0 }
    };

    [TheoryConSqlServer]
    [MemberData(nameof(DatosQueLaBaseRechaza))]
    public async Task Agregar_ConDatosInvalidos_LoRechazaLaBase(string restriccion, Action<DocumentoProyecto> cambiar)
    {
        var falla = await Assert.ThrowsAsync<DbUpdateException>(() => GuardarAsync(cambiar));

        Assert.Contains(restriccion, falla.InnerException!.Message);
    }

    [FactConSqlServer]
    public async Task Agregar_UnArchivoQueYaEsDeOtroDocumento_LoRechazaLaBase()
    {
        await GuardarAsync(_ => { });

        var falla = await Assert.ThrowsAsync<DbUpdateException>(() => GuardarAsync(_ => { }));

        Assert.Contains("IX_DocumentosProyecto_ReferenciaArchivo", falla.InnerException!.Message);
    }

    private DocumentoProyecto CrearDocumento() => new()
    {
        ProyectoId = _proyectoId,
        TipoDocumentoId = 1,
        NombreArchivo = "Plano año 1.pdf",
        ReferenciaArchivo = "documentos-proyecto/0123456789abcdef0123456789abcdef.pdf",
        TamanioEnBytes = 100L * 1024 * 1024,
        FechaSubida = new DateTime(2026, 12, 21, 18, 30, 15),
        SubidoPorId = _usuarioId
    };

    private async Task GuardarAsync(Action<DocumentoProyecto> cambiar)
    {
        DocumentoProyecto documento = CrearDocumento();
        cambiar(documento);

        using EopDbContext contexto = CrearContexto();
        await new RepositorioDocumentos(contexto).AgregarAsync(documento);
    }

    private EopDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<EopDbContext>().UseSqlServer(_cadenaConexion).Options);
}
