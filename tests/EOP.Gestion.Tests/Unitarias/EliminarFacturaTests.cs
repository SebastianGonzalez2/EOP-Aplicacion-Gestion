using EOP.Gestion.Core.CasosDeUso.Facturacion;
using EOP.Gestion.Core.CasosDeUso.Usuarios;
using EOP.Gestion.Core.DTOs.Facturacion;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Facturacion;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

// S5-T19 (US-049): quién puede eliminar facturas y qué se informa. La marca en la base se prueba contra SQL Server.
public class EliminarFacturaTests
{
    private const string Identidad = "identidad-de-prueba";

    private readonly EliminacionFalsa _eliminacion = new();
    private readonly RepositorioUsuariosQueAnotaLasConsultas _usuarios = new();

    [Theory]
    [InlineData(RolUsuario.Supervisor, true)]
    [InlineData(RolUsuario.Supervisor, false)]
    [InlineData(RolUsuario.Administrador, true)]
    [InlineData(RolUsuario.Administrador, false)]
    public async Task RolAutorizado_EliminaSoloLaFacturaDeEsaCategoria(RolUsuario rol, bool esVenta)
    {
        AgregarUsuario(rol);

        Assert.Equal(ResultadoEliminarFactura.Eliminada, await EliminarAsync(esVenta));
        Assert.Equal([(esVenta, 3, 7)], _eliminacion.Pedidos);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FacturaQueNoEstaActiva_NoSeInformaComoEliminada(bool esVenta)
    {
        AgregarUsuario(RolUsuario.Administrador);
        _eliminacion.EstaActiva = false;

        Assert.Equal(ResultadoEliminarFactura.FacturaNoEncontrada, await EliminarAsync(esVenta));
    }

    [Theory]
    [InlineData(RolUsuario.Operador, true, Identidad)]
    [InlineData(RolUsuario.Administrador, false, Identidad)]
    [InlineData(RolUsuario.Administrador, true, "otra-identidad")]
    [InlineData(RolUsuario.Administrador, true, null)]
    public async Task SinAutorizacion_NoTocaLaFactura(RolUsuario rol, bool activo, string? identidad)
    {
        AgregarUsuario(rol, activo);

        Assert.Equal(ResultadoEliminarFactura.SinAutorizacion, await EliminarAsync(esVenta: true, identidad));
        Assert.Equal(ResultadoEliminarFactura.SinAutorizacion, await EliminarAsync(esVenta: false, identidad));
        Assert.Empty(_eliminacion.Pedidos);
    }

    private Task<ResultadoEliminarFactura> EliminarAsync(bool esVenta, string? identidad = Identidad)
    {
        var casoDeUso = new EliminarFactura(_eliminacion, new VerificarUsuarioHabilitado(_usuarios));

        return esVenta ? casoDeUso.EliminarVentaAsync(3, 7, identidad) : casoDeUso.EliminarCompraAsync(3, 7, identidad);
    }

    private void AgregarUsuario(RolUsuario rol, bool activo = true) =>
        _usuarios.Usuarios.Add(new Usuario
        {
            NombreCompleto = "Usuario de prueba",
            CorreoCorporativo = "prueba@eop.com.uy",
            Rol = rol,
            Activo = activo,
            EntraObjectId = Identidad
        });

    private sealed class EliminacionFalsa : IRepositorioEliminacionFacturas
    {
        public bool EstaActiva { get; set; } = true;
        public List<(bool EsVenta, int ProyectoId, int Id)> Pedidos { get; } = [];

        public Task<bool> MarcarVentaEliminadaAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default) =>
            Anotar(true, proyectoId, facturaId);

        public Task<bool> MarcarCompraEliminadaAsync(
            int proyectoId, int facturaId, CancellationToken cancellationToken = default) =>
            Anotar(false, proyectoId, facturaId);

        private Task<bool> Anotar(bool esVenta, int proyectoId, int facturaId)
        {
            Pedidos.Add((esVenta, proyectoId, facturaId));
            return Task.FromResult(EstaActiva);
        }
    }
}
