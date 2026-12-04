using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Interfaces.Proyectos;
using EOP.Gestion.Infrastructure;
using EOP.Gestion.Infrastructure.Persistencia;
using EOP.Gestion.Infrastructure.Persistencia.Repositorios.Proyectos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T03: revisa el modelo de Proyecto que armó Entity Framework, sin conectarse a ninguna base.
public class ConfiguracionProyectosTests
{
    private static IModel CrearModelo()
    {
        using var contexto = new EopDbContext(new DbContextOptionsBuilder<EopDbContext>()
            .UseSqlServer("Server=.;Database=SinConexion")
            .Options);

        return contexto.GetService<IDesignTimeModel>().Model;
    }

    private static IEntityType ObtenerProyecto() => CrearModelo().FindEntityType(typeof(Proyecto))!;

    [Theory]
    [InlineData(nameof(Proyecto.Codigo))]
    [InlineData(nameof(Proyecto.NumeroCorrelativo))]
    public void Proyecto_TieneIndiceUnicoEn(string propiedad)
    {
        IIndex indice = ObtenerProyecto().GetIndexes()
            .Single(i => i.Properties.Count == 1 && i.Properties[0].Name == propiedad);

        Assert.True(indice.IsUnique);
    }

    [Theory]
    [InlineData(nameof(Proyecto.ClienteId), "Clientes")]
    [InlineData(nameof(Proyecto.TipoProyectoId), "TiposProyecto")]
    [InlineData(nameof(Proyecto.ResponsableId), "Usuarios")]
    public void Proyecto_TieneClaveForaneaQueNoBorraEnCascada(string propiedad, string tablaPrincipal)
    {
        IForeignKey clave = ObtenerProyecto().GetForeignKeys()
            .Single(fk => fk.Properties.Single().Name == propiedad);

        Assert.Equal(tablaPrincipal, clave.PrincipalEntityType.GetTableName());
        Assert.Equal(DeleteBehavior.Restrict, clave.DeleteBehavior);
    }

    [Fact]
    public void Participante_SeIdentificaPorProyectoYUsuario_YNoPermiteBorrarAlUsuario()
    {
        IEntityType participante = CrearModelo().FindEntityType(typeof(ParticipanteProyecto))!;

        Assert.Equal(
            [nameof(ParticipanteProyecto.ProyectoId), nameof(ParticipanteProyecto.UsuarioId)],
            participante.FindPrimaryKey()!.Properties.Select(p => p.Name));
        Assert.Equal(
            [("Proyectos", DeleteBehavior.Cascade), ("Usuarios", DeleteBehavior.Restrict)],
            participante.GetForeignKeys()
                .Select(fk => (fk.PrincipalEntityType.GetTableName()!, fk.DeleteBehavior))
                .OrderBy(fk => fk.Item1));
    }

    [Fact]
    public void SecuenciaDeProyectos_ArrancaEn1_LlegaA9999_YNoEsCiclica()
    {
        ISequence secuencia = CrearModelo().FindSequence(EopDbContext.NombreSecuenciaProyectos)!;

        Assert.Equal(1, secuencia.StartValue);
        Assert.Equal(1, secuencia.IncrementBy);
        Assert.Equal(1, secuencia.MinValue);
        Assert.Equal(9999, secuencia.MaxValue);
        Assert.False(secuencia.IsCyclic);
    }

    [Fact]
    public void RepositorioDeProyectos_QuedaRegistrado()
    {
        IConfiguration configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{InyeccionDeDependencias.NombreCadenaConexion}"] = "Server=.;Database=SinConexion"
            })
            .Build();

        ServiceDescriptor registro = new ServiceCollection()
            .AgregarInfraestructura(configuracion)
            .Single(s => s.ServiceType == typeof(IRepositorioProyectos));

        Assert.Equal(typeof(RepositorioProyectos), registro.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, registro.Lifetime);
    }
}
