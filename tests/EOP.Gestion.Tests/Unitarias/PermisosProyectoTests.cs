using EOP.Gestion.Core.Entidades.Proyectos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.ServiciosDominio.Proyectos;

namespace EOP.Gestion.Tests.Unitarias;

public class PermisosProyectoTests
{
    private const int ResponsableId = 7;

    [Theory]
    [InlineData(RolUsuario.Administrador, ResponsableId, true, true)]
    [InlineData(RolUsuario.Administrador, 8, true, true)]
    [InlineData(RolUsuario.Supervisor, 8, true, true)]
    [InlineData(RolUsuario.Operador, ResponsableId, true, true)]
    [InlineData(RolUsuario.Operador, 8, true, false)]
    [InlineData(RolUsuario.Administrador, 8, false, false)]
    [InlineData(RolUsuario.Operador, ResponsableId, false, false)]
    [InlineData((RolUsuario)0, ResponsableId, true, false)]
    public void PuedeCambiarEstado_SigueLaMatrizDeRf73(RolUsuario rol, int usuarioId, bool activo, bool esperado)
    {
        var proyecto = new Proyecto { ResponsableId = ResponsableId };
        // Participar no suma permisos.
        proyecto.IncorporarParticipante(usuarioId);
        var usuario = new Usuario { Id = usuarioId, Rol = rol, Activo = activo };

        Assert.Equal(esperado, PermisosProyecto.PuedeCambiarEstado(proyecto, usuario));
    }
}
