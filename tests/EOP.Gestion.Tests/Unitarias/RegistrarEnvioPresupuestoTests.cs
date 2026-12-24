using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.DTOs.Almacenamiento;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Almacenamiento;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T17 (US-018, RF-33, RF-34, RF-73):
// Comprobamos los permisos, las condiciones de acceso,
// el enlace de WhatsApp y la recuperación privada del PDF.
public class RegistrarEnvioPresupuestoTests
{
    private static Presupuesto CrearPresupuesto(
        EstadoPresupuesto estado = EstadoPresupuesto.ParaRevisionInterna)
    {
        var presupuesto = new Presupuesto
        {
            Id = 1,
            NombreProyecto = "Instalación eléctrica",
            ResponsableId = 10,
            Estado = estado
        };

        var fecha = new DateTime(
            2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

        presupuesto.ConfirmarDatosEconomicos(
            4000m, 100m, 40m,
            new DateOnly(2026, 12, 11),
            fecha);

        presupuesto.AsociarPdfComercial(
            "propuestas-comerciales/uno.pdf",
            "Propuesta comercial.pdf",
            fecha.AddMinutes(30));

        return presupuesto;
    }

    private static Usuario CrearUsuario(
        RolUsuario rol, bool activo = true)
    {
        return new Usuario
        {
            Id = 10,
            Rol = rol,
            Activo = activo
        };
    }

    // ----- Permisos -----

    [Theory]
    [InlineData(RolUsuario.Administrador, true, true)]
    [InlineData(RolUsuario.Supervisor, true, true)]
    [InlineData(RolUsuario.Operador, true, false)]
    [InlineData(RolUsuario.Administrador, false, false)]
    [InlineData(RolUsuario.Supervisor, false, false)]
    [InlineData(RolUsuario.Operador, false, false)]
    public void Permisos_SoloUsuariosAutorizados(
        RolUsuario rol, bool activo, bool esperado)
    {
        Usuario usuario = CrearUsuario(rol, activo);

        Assert.Equal(
            esperado,
            PermisosConceptosPresupuesto.PuedeRegistrarEnvio(usuario));
    }

    // ----- Estados del presupuesto -----

    [Theory]
    [InlineData(EstadoPresupuesto.Borrador, false)]
    [InlineData(EstadoPresupuesto.ParaRevisionInterna, true)]
    [InlineData(EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente, false)]
    [InlineData(EstadoPresupuesto.Aprobado, false)]
    [InlineData(EstadoPresupuesto.Rechazado, false)]
    [InlineData(EstadoPresupuesto.SolicitudDeModificacionDelCliente, false)]
    [InlineData(EstadoPresupuesto.Vencido, false)]
    [InlineData(EstadoPresupuesto.Cancelado, false)]
    public void Estado_SoloPermiteRevisionInterna(
        EstadoPresupuesto estado, bool permitido)
    {
        Presupuesto presupuesto = CrearPresupuesto(estado);

        string? motivo =
            ReglasEnvioPresupuesto.ObtenerMotivoDeRechazo(presupuesto);

        Assert.Equal(permitido, motivo == null);
    }

    [Fact]
    public void SinPdfComercial_NoPermiteAcceso()
    {
        var presupuesto = new Presupuesto
        {
            Estado = EstadoPresupuesto.ParaRevisionInterna
        };

        Assert.NotNull(
            ReglasEnvioPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    [Fact]
    public void PdfDesactualizado_NoPermiteAcceso()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.MarcarPdfComercialDesactualizado();

        Assert.NotNull(
            ReglasEnvioPresupuesto.ObtenerMotivoDeRechazo(presupuesto));
    }

    // ----- WhatsApp Click to Chat -----

    [Fact]
    public void WhatsApp_NumeroValido_GeneraEnlaceConMensaje()
    {
        string? enlace =
            GeneradorEnlaceWhatsAppPresupuesto.Generar(
                "+59899123456",
                "Instalación eléctrica");

        string mensaje =
            "Hola, te enviamos la propuesta comercial del proyecto Instalación eléctrica. Quedamos a disposición.";

        string esperado =
            "https://wa.me/59899123456?text="
            + Uri.EscapeDataString(mensaje);

        Assert.Equal(esperado, enlace);
    }

    [Fact]
    public void WhatsApp_NumeroConSeparadores_SeNormaliza()
    {
        string? enlace =
            GeneradorEnlaceWhatsAppPresupuesto.Generar(
                "+598 99 123 456",
                "Proyecto");

        Assert.NotNull(enlace);
        Assert.StartsWith(
            "https://wa.me/59899123456?text=",
            enlace);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("099123456")]
    [InlineData("numero invalido")]
    public void WhatsApp_NumeroInvalido_NoGeneraEnlace(
        string? numero)
    {
        Assert.Null(
            GeneradorEnlaceWhatsAppPresupuesto.Generar(
                numero, "Proyecto"));
    }

    // ----- Consulta privada del PDF -----

    [Theory]
    [InlineData(RolUsuario.Administrador)]
    [InlineData(RolUsuario.Supervisor)]
    public async Task Pdf_UsuarioAutorizado_PuedeRecuperarlo(
        RolUsuario rol)
    {
        Presupuesto presupuesto = CrearPresupuesto();

        var almacenamiento = new AlmacenamientoFalso();

        var casoDeUso = new ConsultarPdfComercialPresupuesto(
            new RepositorioFalso(presupuesto),
            () => almacenamiento);

        ResultadoConsultarPdfComercial resultado =
            await casoDeUso.EjecutarAsync(
                presupuesto.Id,
                CrearUsuario(rol));

        Assert.Equal(
            EstadoConsultarPdfComercial.Disponible,
            resultado.Estado);

        Assert.NotNull(resultado.Archivo);

        using Stream contenido = resultado.Archivo!.Contenido;

        Assert.Equal(
            "Propuesta comercial.pdf",
            resultado.NombreArchivo);

        Assert.Equal(
            presupuesto.ReferenciaPdfComercial,
            almacenamiento.ReferenciaConsultada);

        Assert.Equal(1, almacenamiento.Llamadas);

        // Consultar el PDF no debe confirmar el envío
        // ni modificar el estado del presupuesto.
        Assert.Equal(
            EstadoPresupuesto.ParaRevisionInterna,
            presupuesto.Estado);
    }

    [Fact]
    public async Task Pdf_OperadorResponsable_NoPuedeRecuperarlo()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        var almacenamiento = new AlmacenamientoFalso();

        var casoDeUso = new ConsultarPdfComercialPresupuesto(
            new RepositorioFalso(presupuesto),
            () => almacenamiento);

        ResultadoConsultarPdfComercial resultado =
            await casoDeUso.EjecutarAsync(
                presupuesto.Id,
                CrearUsuario(RolUsuario.Operador));

        Assert.Equal(
            EstadoConsultarPdfComercial.AccesoNoPermitido,
            resultado.Estado);

        Assert.Equal(0, almacenamiento.Llamadas);
    }

    [Fact]
    public async Task PdfDesactualizado_NoConsultaAlmacenamiento()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        presupuesto.MarcarPdfComercialDesactualizado();

        var almacenamiento = new AlmacenamientoFalso();

        var casoDeUso = new ConsultarPdfComercialPresupuesto(
            new RepositorioFalso(presupuesto),
            () => almacenamiento);

        ResultadoConsultarPdfComercial resultado =
            await casoDeUso.EjecutarAsync(
                presupuesto.Id,
                CrearUsuario(RolUsuario.Supervisor));

        Assert.Equal(
            EstadoConsultarPdfComercial.CondicionesNoCumplidas,
            resultado.Estado);

        Assert.Equal(0, almacenamiento.Llamadas);
    }

    [Fact]
    public async Task PresupuestoInexistente_NoConsultaAlmacenamiento()
    {
        var almacenamiento = new AlmacenamientoFalso();

        var casoDeUso = new ConsultarPdfComercialPresupuesto(
            new RepositorioFalso(null),
            () => almacenamiento);

        ResultadoConsultarPdfComercial resultado =
            await casoDeUso.EjecutarAsync(
                999,
                CrearUsuario(RolUsuario.Administrador));

        Assert.Equal(
            EstadoConsultarPdfComercial.PresupuestoNoEncontrado,
            resultado.Estado);

        Assert.Equal(0, almacenamiento.Llamadas);
    }

    [Fact]
    public async Task ArchivoInexistente_InformaElProblema()
    {
        Presupuesto presupuesto = CrearPresupuesto();

        var almacenamiento = new AlmacenamientoFalso
        {
            ExisteArchivo = false
        };

        var casoDeUso = new ConsultarPdfComercialPresupuesto(
            new RepositorioFalso(presupuesto),
            () => almacenamiento);

        ResultadoConsultarPdfComercial resultado =
            await casoDeUso.EjecutarAsync(
                presupuesto.Id,
                CrearUsuario(RolUsuario.Administrador));

        Assert.Equal(
            EstadoConsultarPdfComercial.ArchivoNoEncontrado,
            resultado.Estado);

        Assert.NotNull(resultado.MensajeError);
    }

    // ----- Almacenamiento falso -----

    private sealed class AlmacenamientoFalso
        : IServicioAlmacenamiento
    {
        public int Llamadas { get; private set; }

        public string? ReferenciaConsultada { get; private set; }

        public bool ExisteArchivo { get; set; } = true;

        public Task<ArchivoDescargado?> ObtenerAsync(
            string referencia,
            CancellationToken cancellationToken = default)
        {
            Llamadas++;

            ReferenciaConsultada = referencia;

            if (!ExisteArchivo)
            {
                return Task.FromResult<ArchivoDescargado?>(null);
            }

            var contenido = new MemoryStream(
                new byte[] { 1, 2, 3 });

            var archivo = new ArchivoDescargado(
                contenido,
                "application/pdf");

            return Task.FromResult<ArchivoDescargado?>(archivo);
        }

        public Task<string> GuardarAsync(
            ArchivoParaGuardar archivo,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task EliminarNoRegistradoAsync(string referencia, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    // ----- Repositorio falso -----

    private sealed class RepositorioFalso(
        Presupuesto? presupuesto)
        : IRepositorioConceptosPresupuesto
    {
        public Task<Presupuesto?> ObtenerPresupuestoAsync(
            int presupuestoId,
            CancellationToken cancellationToken)
            => Task.FromResult(presupuesto);

        public Task<bool> PuedeEditarEnBaseAsync(
            int presupuestoId,
            Usuario usuario,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<BorradorPresupuestoDto?> ObtenerBorradorBaseAsync(
            int presupuestoId,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<string?> ObtenerHuellaPersistidaAsync(
            int presupuestoId,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ReferenciaCatalogoPresupuestoDto?> ObtenerReferenciaCatalogoAsync(
            int referenciaId,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<string?> ObtenerNombreTipoConceptoAsync(
            int tipoId,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ResultadoPersistenciaBorrador> GuardarBorradorSiPuedeEditarAsync(
            BorradorPresupuestoDto borrador,
            Usuario usuario,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ResultadoPersistenciaBorrador> ConfirmarDatosSiPuedeEditarAsync(
            BorradorPresupuestoDto borrador,
            DatosConfirmacionPresupuesto datosConfirmacion,
            Usuario usuario,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }
}