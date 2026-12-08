using ClosedXML.Excel;
using EOP.Gestion.Core.CasosDeUso.Presupuestos;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Entidades.Usuarios;
using EOP.Gestion.Core.Interfaces.Cotizaciones;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;
using EOP.Gestion.Infrastructure.Excel;
using EOP.Gestion.Tests.Compartido;

namespace EOP.Gestion.Tests.Unitarias;

// S4-T10 (US-014, RF-37, RF-38): generación del Excel en memoria con el generador real de
// ClosedXML y una consulta falsa.
//
// Datos de base, con la cotización confirmada de 40 UYU/USD:
//   1 Material  Panel LED 40 W   10 x USD 50       = USD 500     (Proveedor A)
//   2 Material  Cable eléctrico  120,5 m x UYU 35,75 = UYU 4.307,875 (Proveedor B)
//   3 Material  Panel LED 40 W    2 x USD 50       = USD 100     (Proveedor A, mismo material)
//   4 Mano de obra                                    UYU 12.000
//   5 Alquiler                                        USD 150
//   6 Traslado                                        UYU 1.000
//   7 Costos indirectos                               UYU 4.000
//   8 Margen 15 % sobre Material y Mano de obra:
//       base = 600 x 40 + 4.307,875 + 12.000 = 40.307,875 → margen UYU 6.046,18125
//   Subtotal original USD 750 · UYU 27.354,05625
//   Total UYU = 27.354,05625 + 750 x 40 = 57.354,05625 → 57.354,06
//   Total USD = 750 + 27.354,05625 / 40 = 1.433,85140625 → 1.433,85
public class GenerarExcelPresupuestoTests
{
    private const int ResponsableId = 10;
    private static readonly DateTimeOffset Ahora = new(2026, 12, 8, 2, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaPublicacion = new(2026, 12, 4);

    // ----- Condiciones para generar -----

    [Fact]
    public async Task PresupuestoNuncaConfirmado_NoGeneraElArchivo()
    {
        var datos = CrearDatos(confirmar: false);

        var resultado = await GenerarAsync(datos);

        Assert.Equal(ResultadoGenerarExcel.SinDatosConfirmados, resultado.Estado);
        Assert.Equal(GenerarExcelPresupuesto.MensajeSinDatosConfirmados, resultado.MensajeError);
        Assert.Null(resultado.Archivo);
    }

    [Fact]
    public async Task ConfirmacionDesactualizada_NoGeneraElArchivo()
    {
        var datos = CrearDatos();
        datos.Presupuesto.MarcarConfirmacionDesactualizada();

        var resultado = await GenerarAsync(datos);

        Assert.Equal(ResultadoGenerarExcel.ConfirmacionDesactualizada, resultado.Estado);
        Assert.Equal(GenerarExcelPresupuesto.MensajeConfirmacionDesactualizada, resultado.MensajeError);
        Assert.Null(resultado.Archivo);
    }

    [Fact]
    public async Task UnaNuevaConfirmacion_VuelveAPermitirGenerar()
    {
        var datos = CrearDatos();
        datos.Presupuesto.MarcarConfirmacionDesactualizada();
        Assert.Equal(ResultadoGenerarExcel.ConfirmacionDesactualizada, (await GenerarAsync(datos)).Estado);

        Confirmar(datos.Presupuesto);

        var resultado = await GenerarAsync(datos);
        Assert.Equal(ResultadoGenerarExcel.Generado, resultado.Estado);
        Assert.NotEmpty(resultado.Archivo!);
    }

    [Fact]
    public async Task ConConfirmacionActualizada_SePuedeGenerarTodasLasVecesQueSeNecesite()
    {
        var datos = CrearDatos();

        var primero = await GenerarAsync(datos);
        var segundo = await GenerarAsync(datos);

        Assert.Equal(ResultadoGenerarExcel.Generado, primero.Estado);
        Assert.Equal(ResultadoGenerarExcel.Generado, segundo.Estado);
        Assert.False(datos.Presupuesto.ConfirmacionDesactualizada);
    }

    [Fact]
    public async Task PresupuestoInexistente_NoGeneraElArchivo()
    {
        var caso = new GenerarExcelPresupuesto(
            new ConsultaFalsa(null), new GeneradorExcelPresupuesto(), new RelojFijo(Ahora));

        var resultado = await caso.EjecutarAsync(99, CrearUsuario(RolUsuario.Supervisor, 20), CancellationToken.None);

        Assert.Equal(ResultadoGenerarExcel.PresupuestoNoEncontrado, resultado.Estado);
        Assert.Null(resultado.Archivo);
    }

    [Theory]
    [InlineData(RolUsuario.Operador, ResponsableId, true, true)]
    [InlineData(RolUsuario.Operador, 99, true, false)]
    [InlineData(RolUsuario.Supervisor, 20, true, true)]
    [InlineData(RolUsuario.Administrador, 30, true, true)]
    [InlineData(RolUsuario.Supervisor, 20, false, false)]
    public async Task RespetaLosPermisosDeConsultaDelPresupuesto(RolUsuario rol, int usuarioId, bool activo, bool puedeGenerar)
    {
        var usuario = CrearUsuario(rol, usuarioId);
        usuario.Activo = activo;

        var resultado = await GenerarAsync(CrearDatos(), usuario);

        if (puedeGenerar)
        {
            Assert.Equal(ResultadoGenerarExcel.Generado, resultado.Estado);
        }
        else
        {
            Assert.Equal(ResultadoGenerarExcel.AccesoNoPermitido, resultado.Estado);
            Assert.Null(resultado.Archivo);
        }
    }

    [Fact]
    public async Task LaVerificacionDeLaConfirmacionValeAunqueElUsuarioTengaPermiso()
    {
        var datos = CrearDatos(confirmar: false);

        var resultado = await GenerarAsync(datos, CrearUsuario(RolUsuario.Administrador, 30));

        Assert.Equal(ResultadoGenerarExcel.SinDatosConfirmados, resultado.Estado);
    }

    // RF-37: la generación nunca pide una cotización nueva; usa la conservada en la confirmación.
    [Fact]
    public void NoDependeDelServicioDeCotizaciones()
    {
        var parametros = typeof(GenerarExcelPresupuesto).GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parametro => parametro.ParameterType);

        Assert.DoesNotContain(typeof(IServicioCotizaciones), parametros);
        Assert.DoesNotContain(typeof(CalcularTotalesPresupuesto), parametros);
    }

    [Fact]
    public async Task NoModificaElPresupuestoNiSusConceptos()
    {
        var datos = CrearDatos();
        string antes = FotoDe(datos);

        await GenerarAsync(datos);

        Assert.Equal(antes, FotoDe(datos));
    }

    [Theory]
    [InlineData("PRES-20261207-OBRA A/B: C-0001", "Presupuesto PRES-20261207-OBRA A_B_ C-0001.xlsx")]
    [InlineData("PRES-20261207-ILUMINACION-0002", "Presupuesto PRES-20261207-ILUMINACION-0002.xlsx")]
    public void NombreDelArchivo_SaleDelCodigoSinCaracteresInvalidos(string codigo, string esperado)
    {
        Assert.Equal(esperado, GenerarExcelPresupuesto.ArmarNombreArchivo(codigo));
    }

    // ----- Estructura y contenido del archivo -----

    [Fact]
    public async Task ElArchivoSeAbreYTieneExactamenteLasCuatroHojasEnOrden()
    {
        using var libro = await GenerarLibroAsync(CrearDatos());

        Assert.Equal(
            ["Resumen", "Detalle económico", "Materiales y proveedores", "Margen y cotización"],
            libro.Worksheets.Select(hoja => hoja.Name));
    }

    [Fact]
    public async Task Resumen_MuestraDatosGeneralesYTotalesConfirmados()
    {
        using var libro = await GenerarLibroAsync(CrearDatos());
        var hoja = libro.Worksheet("Resumen");

        Assert.Equal("PRES-20261201-ILUMINACION-0001", Junto(hoja, "Código").GetString());
        Assert.Equal("Iluminación oficinas", Junto(hoja, "Proyecto").GetString());
        Assert.Equal("Cliente Ejemplo S.A.", Junto(hoja, "Cliente").GetString());
        Assert.Equal("Iluminación", Junto(hoja, "Tipo de proyecto").GetString());
        Assert.Equal("Ana Pérez", Junto(hoja, "Responsable").GetString());
        Assert.Equal("Para revisión interna", Junto(hoja, "Estado del presupuesto").GetString());
        Assert.Equal("30 días", Junto(hoja, "Plazo de vigencia comercial").GetString());

        // Fechas en hora de Uruguay: la creación fue el 01/12 a las 02:00 UTC = 30/11 a las 23:00.
        AssertFecha(new DateTime(2026, 11, 30), Junto(hoja, "Fecha de creación"));
        AssertFecha(new DateTime(2026, 12, 5), Junto(hoja, "Fecha de confirmación económica"));
        AssertFecha(new DateTime(2026, 12, 7), Junto(hoja, "Fecha de generación del Excel"));

        AssertImporte(1433.85, "USD", Debajo(hoja, "IMPORTE TOTAL DEL PRESUPUESTO EN USD"), decimales: 2);
        AssertImporte(57354.06, "UYU", Debajo(hoja, "IMPORTE TOTAL DEL PRESUPUESTO EN UYU"), decimales: 2);
        AssertImporte(51307.875, "UYU", Debajo(hoja, "COSTO ANTES DEL MARGEN (UYU)"));
        AssertPorcentaje(0.15, Debajo(hoja, "PORCENTAJE DE MARGEN APLICADO"));
        AssertImporte(6046.18125, "UYU", Debajo(hoja, "IMPORTE DEL MARGEN (UYU)"));

        var cotizacion = Junto(hoja, "Cotización aplicada");
        Assert.Equal(40, cotizacion.GetDouble());
        Assert.Contains("1 USD = ", cotizacion.Style.NumberFormat.Format);
        Assert.Contains(Textos(libro), texto => texto.Contains("no deben sumarse", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Resumen_ComposicionPorTipoConLosSeisTiposYBarrasDeDatos()
    {
        using var libro = await GenerarLibroAsync(CrearDatos());
        var hoja = libro.Worksheet("Resumen");
        var encabezado = Celda(hoja, "Subtotal USD original");
        int fila = encabezado.Address.RowNumber;

        Assert.Equal(
            ["Tipo de concepto", "Subtotal USD original", "Subtotal UYU original", "Equivalente UYU"],
            Enumerable.Range(1, 4).Select(columna => hoja.Cell(fila, columna).GetString()));

        var esperado = new (string Tipo, double USD, double UYU, double Equivalente)[]
        {
            ("Material", 600, 4307.875, 28307.875),
            ("Mano de obra", 0, 12000, 12000),
            ("Alquiler", 150, 0, 6000),
            ("Traslado", 0, 1000, 1000),
            ("Costos indirectos", 0, 4000, 4000),
            ("Margen", 0, 6046.18125, 6046.18125)
        };

        for (int indice = 0; indice < esperado.Length; indice++)
        {
            int filaTipo = fila + 1 + indice;
            Assert.Equal(esperado[indice].Tipo, hoja.Cell(filaTipo, 1).GetString());
            AssertImporte(esperado[indice].USD, "USD", hoja.Cell(filaTipo, 2));
            AssertImporte(esperado[indice].UYU, "UYU", hoja.Cell(filaTipo, 3));
            AssertImporte(esperado[indice].Equivalente, "UYU", hoja.Cell(filaTipo, 4));
        }

        Assert.Equal("Total", hoja.Cell(fila + 7, 1).GetString());
        AssertImporte(750, "USD", hoja.Cell(fila + 7, 2));
        AssertImporte(27354.05625, "UYU", hoja.Cell(fila + 7, 3));
        AssertImporte(57354.06, "UYU", hoja.Cell(fila + 7, 4), decimales: 2);

        // La representación visual en UYU usa barras de datos sobre el equivalente de cada tipo.
        var barras = Assert.Single(hoja.ConditionalFormats);
        Assert.Equal(XLConditionalFormatType.DataBar, barras.ConditionalFormatType);
        Assert.Equal(6, barras.Range.RowCount());
    }

    [Fact]
    public async Task Detalle_RespetaLasColumnasYSeparaLosSubtotalesPorMoneda()
    {
        using var libro = await GenerarLibroAsync(CrearDatos());
        var hoja = libro.Worksheet("Detalle económico");

        Assert.Equal(
            ["N.º", "Tipo", "Concepto detectado", "Concepto", "Proveedor", "Cantidad", "Unidad",
             "Precio unitario / importe", "Margen %", "Subtotal USD", "Subtotal UYU"],
            Enumerable.Range(1, 11).Select(columna => hoja.Cell(6, columna).GetString()));

        // Material en USD: subtotal solo en la columna USD; la de UYU queda vacía.
        Assert.Equal(1, hoja.Cell(7, 1).GetDouble());
        Assert.Equal("Material", hoja.Cell(7, 2).GetString());
        Assert.Equal("Luminarias", hoja.Cell(7, 3).GetString());
        Assert.Equal("Panel LED 40 W", hoja.Cell(7, 4).GetString());
        Assert.Equal("Proveedor A", hoja.Cell(7, 5).GetString());
        AssertCantidad(10, hoja.Cell(7, 6), "#,##0");
        Assert.Equal("unidad", hoja.Cell(7, 7).GetString());
        AssertImporte(50, "USD", hoja.Cell(7, 8));
        Assert.True(hoja.Cell(7, 9).IsEmpty());
        AssertImporte(500, "USD", hoja.Cell(7, 10));
        Assert.True(hoja.Cell(7, 11).IsEmpty());

        // Material en UYU con cantidad y precio con decimales: se conservan todos.
        AssertCantidad(120.5, hoja.Cell(8, 6), "#,##0.0");
        Assert.Equal("m", hoja.Cell(8, 7).GetString());
        AssertImporte(35.75, "UYU", hoja.Cell(8, 8));
        Assert.True(hoja.Cell(8, 10).IsEmpty());
        AssertImporte(4307.875, "UYU", hoja.Cell(8, 11));
        Assert.Equal("#,##0.000", FormatoNumerico(hoja.Cell(8, 11)));

        // Importe manual: sin proveedor, cantidad ni unidad.
        Assert.Equal("Mano de obra", hoja.Cell(10, 2).GetString());
        Assert.True(hoja.Cell(10, 3).IsEmpty());
        Assert.True(hoja.Cell(10, 5).IsEmpty());
        Assert.True(hoja.Cell(10, 6).IsEmpty());
        Assert.True(hoja.Cell(10, 7).IsEmpty());
        AssertImporte(12000, "UYU", hoja.Cell(10, 8));
        AssertImporte(12000, "UYU", hoja.Cell(10, 11));

        AssertImporte(150, "USD", hoja.Cell(11, 8));
        AssertImporte(150, "USD", hoja.Cell(11, 10));
        Assert.True(hoja.Cell(11, 11).IsEmpty());

        // Margen: porcentaje y subtotal en UYU.
        Assert.Equal("Margen", hoja.Cell(14, 2).GetString());
        Assert.True(hoja.Cell(14, 8).IsEmpty());
        AssertPorcentaje(0.15, hoja.Cell(14, 9));
        Assert.True(hoja.Cell(14, 10).IsEmpty());
        AssertImporte(6046.18125, "UYU", hoja.Cell(14, 11));
        Assert.True(hoja.Cell(15, 2).IsEmpty());

        AssertImporte(750, "USD", Junto(hoja, "Subtotal de conceptos registrados en dólares"));
        AssertImporte(27354.05625, "UYU",
            hoja.Cell(Celda(hoja, "Subtotal de conceptos registrados en pesos (incluye el margen)").Address.RowNumber, 11));
        Assert.Equal(40, Junto(hoja, "Cotización aplicada").GetDouble());
        AssertImporte(1433.85, "USD",
            hoja.Cell(Celda(hoja, "Importe total del presupuesto expresado en USD").Address.RowNumber, 10), decimales: 2);
        AssertImporte(57354.06, "UYU",
            hoja.Cell(Celda(hoja, "Importe total del presupuesto expresado en UYU").Address.RowNumber, 11), decimales: 2);
    }

    [Fact]
    public async Task Materiales_SoloIncluyeMaterialesYAgrupaPorProveedor()
    {
        using var libro = await GenerarLibroAsync(CrearDatos());
        var hoja = libro.Worksheet("Materiales y proveedores");

        Assert.Equal(
            ["Material", "Proveedor", "Cantidad", "Unidad", "Precio unitario histórico", "Subtotal USD", "Subtotal UYU"],
            Enumerable.Range(1, 7).Select(columna => hoja.Cell(7, columna).GetString()));

        Assert.Equal(["Panel LED 40 W", "Cable eléctrico", "Panel LED 40 W"],
            Enumerable.Range(8, 3).Select(fila => hoja.Cell(fila, 1).GetString()));
        Assert.True(hoja.Cell(11, 1).IsEmpty());
        AssertImporte(50, "USD", hoja.Cell(8, 5));
        AssertImporte(500, "USD", hoja.Cell(8, 6));
        Assert.True(hoja.Cell(8, 7).IsEmpty());
        AssertImporte(4307.875, "UYU", hoja.Cell(9, 7));
        Assert.True(hoja.Cell(9, 6).IsEmpty());

        AssertImporte(600, "USD", hoja.Cell(Celda(hoja, "Total de materiales registrados en USD").Address.RowNumber, 6));
        AssertImporte(4307.875, "UYU", hoja.Cell(Celda(hoja, "Total de materiales registrados en UYU").Address.RowNumber, 7));

        var encabezadoProveedores = Celda(hoja, "Materiales distintos");
        int fila = encabezadoProveedores.Address.RowNumber;
        Assert.Equal("Proveedor A", hoja.Cell(fila + 1, 1).GetString());
        Assert.Equal(1, hoja.Cell(fila + 1, 2).GetDouble());
        AssertImporte(600, "USD", hoja.Cell(fila + 1, 3));
        AssertImporte(0, "UYU", hoja.Cell(fila + 1, 4));
        Assert.Equal("Proveedor B", hoja.Cell(fila + 2, 1).GetString());
        Assert.Equal(1, hoja.Cell(fila + 2, 2).GetDouble());
        AssertImporte(0, "USD", hoja.Cell(fila + 2, 3));
        AssertImporte(4307.875, "UYU", hoja.Cell(fila + 2, 4));
    }

    [Fact]
    public async Task Margen_ExplicaLaBaseYLaCotizacionConfirmada()
    {
        using var libro = await GenerarLibroAsync(CrearDatos());
        var hoja = libro.Worksheet("Margen y cotización");

        Assert.Equal(
            ["Tipo de concepto", "Incluido en la base", "Subtotal USD original", "Subtotal UYU original",
             "Equivalente UYU", "Aporte a la base en UYU"],
            Enumerable.Range(1, 6).Select(columna => hoja.Cell(7, columna).GetString()));

        var filas = Enumerable.Range(8, 5).ToDictionary(fila => hoja.Cell(fila, 1).GetString());
        Assert.Equal(["Material", "Mano de obra", "Alquiler", "Traslado", "Costos indirectos"], filas.Keys);
        Assert.Equal("Sí", hoja.Cell(filas["Material"], 2).GetString());
        AssertImporte(28307.875, "UYU", hoja.Cell(filas["Material"], 6));
        Assert.Equal("Sí", hoja.Cell(filas["Mano de obra"], 2).GetString());
        AssertImporte(12000, "UYU", hoja.Cell(filas["Mano de obra"], 6));
        Assert.Equal("No", hoja.Cell(filas["Alquiler"], 2).GetString());
        AssertImporte(150, "USD", hoja.Cell(filas["Alquiler"], 3));
        AssertImporte(6000, "UYU", hoja.Cell(filas["Alquiler"], 5));
        AssertImporte(0, "UYU", hoja.Cell(filas["Alquiler"], 6));

        AssertImporte(40307.875, "UYU", Junto(hoja, "Base de cálculo seleccionada (UYU)"));
        AssertPorcentaje(0.15, Junto(hoja, "Porcentaje de margen aplicado"));
        AssertImporte(6046.18125, "UYU", Junto(hoja, "Importe del margen (UYU)"));

        Assert.Equal(GeneradorExcelPresupuesto.FuenteCotizacion, Junto(hoja, "Fuente de la cotización").GetString());
        var cotizacion = Junto(hoja, "Cotización aplicada (UYU por USD)");
        Assert.Equal(40, cotizacion.GetDouble());
        Assert.Contains("UYU/USD", cotizacion.Style.NumberFormat.Format);
        AssertFecha(FechaPublicacion.ToDateTime(TimeOnly.MinValue), Junto(hoja, "Fecha de publicación de la cotización"));
        AssertFecha(new DateTime(2026, 12, 5), Junto(hoja, "Fecha de confirmación económica"));
        AssertImporte(750, "USD", Junto(hoja, "Subtotal original USD"));
        AssertImporte(27354.05625, "UYU", Junto(hoja, "Subtotal original UYU"));
        AssertImporte(1433.85, "USD", Junto(hoja, "Importe total del presupuesto expresado en USD"), decimales: 2);
        AssertImporte(57354.06, "UYU", Junto(hoja, "Importe total del presupuesto expresado en UYU"), decimales: 2);
    }

    // RF-37: los totales y la cotización salen de la confirmación. Si el valor confirmado difiere
    // del que daría una cotización de hoy, igual se exporta el confirmado.
    [Fact]
    public async Task UsaLaCotizacionYLosTotalesConservadosEnLaConfirmacion()
    {
        var datos = CrearDatos();
        datos.Presupuesto.ConfirmarDatosEconomicos(57354.06m, 1433.85m, 40m, FechaPublicacion, new DateTime(2026, 12, 5, 15, 0, 0, DateTimeKind.Utc));

        using var libro = await GenerarLibroAsync(datos);

        Assert.Equal(40, Junto(libro.Worksheet("Margen y cotización"), "Cotización aplicada (UYU por USD)").GetDouble());
        Assert.Equal(1433.85, Junto(libro.Worksheet("Margen y cotización"), "Importe total del presupuesto expresado en USD").GetDouble());
    }

    [Fact]
    public async Task SinMargen_LoIndicaSinInventarValores()
    {
        var datos = CrearDatos(conMargen: false);

        using var libro = await GenerarLibroAsync(datos);

        var resumen = libro.Worksheet("Resumen");
        Assert.Equal("Sin margen", Debajo(resumen, "PORCENTAJE DE MARGEN APLICADO").GetString());
        Assert.Equal("Sin margen", Debajo(resumen, "IMPORTE DEL MARGEN (UYU)").GetString());

        var margen = libro.Worksheet("Margen y cotización");
        Assert.Equal("Sin margen", Junto(margen, "Base de cálculo seleccionada (UYU)").GetString());
        Assert.Equal("Sin margen", Junto(margen, "Porcentaje de margen aplicado").GetString());
        Assert.Equal("Sin margen", Junto(margen, "Importe del margen (UYU)").GetString());
        Assert.All(Enumerable.Range(8, 5), fila =>
        {
            Assert.Equal("No", margen.Cell(fila, 2).GetString());
            Assert.True(margen.Cell(fila, 6).IsEmpty());
        });
    }

    [Fact]
    public async Task NoIncluyeCamposDeEstadoDeConfirmacionNiTextosDeDemostracion()
    {
        using var libro = await GenerarLibroAsync(CrearDatos());
        var textos = Textos(libro).ToList();

        // Etiquetas del Excel de referencia V2 que se retiraron.
        Assert.DoesNotContain("Datos económicos", textos);
        Assert.DoesNotContain("Estado de confirmación", textos);

        string[] prohibidos =
        [
            "Estado de confirmación", "vigente", "Vigencia de la confirmación", "Confirmados ·",
            "desactualizad", "pendiente de confirm", "DEMONSTRACIÓN", "ficticio", "Total convertido"
        ];

        foreach (string prohibido in prohibidos)
        {
            Assert.DoesNotContain(textos, texto => texto.Contains(prohibido, StringComparison.OrdinalIgnoreCase));
        }

        // El plazo de vigencia comercial sí se conserva (no es la vigencia de la confirmación).
        Assert.Contains("Plazo de vigencia comercial", textos);
    }

    [Fact]
    public async Task TodasLasHojas_CumplenElDisenoComun()
    {
        using var libro = await GenerarLibroAsync(CrearDatos());

        foreach (var hoja in libro.Worksheets)
        {
            Assert.False(hoja.ShowGridLines);
            Assert.Equal(XLPageOrientation.Landscape, hoja.PageSetup.PageOrientation);
            Assert.Single(hoja.PageSetup.PrintAreas);

            foreach (var celda in hoja.CellsUsed())
            {
                if (celda.IsEmpty())
                {
                    continue;
                }

                Assert.Equal(XLAlignmentHorizontalValues.Center, celda.Style.Alignment.Horizontal);
                Assert.Equal(XLAlignmentVerticalValues.Center, celda.Style.Alignment.Vertical);
                Assert.False(celda.HasFormula, $"{hoja.Name}!{celda.Address} no debería tener fórmulas.");
            }

            // Título principal en azul oscuro con letra blanca.
            Assert.Equal(XLColor.FromHtml("#173B50"), hoja.Cell(1, 1).Style.Fill.BackgroundColor);
            Assert.Equal(XLColor.FromHtml("#FFFFFF"), hoja.Cell(1, 1).Style.Font.FontColor);
        }

        var detalle = libro.Worksheet("Detalle económico");
        Assert.Equal(6, detalle.SheetView.SplitRow);
        Assert.Equal("A6:K14", detalle.AutoFilter.Range.RangeAddress.ToString());
        Assert.Equal(XLColor.FromHtml("#176B75"), detalle.Cell(6, 1).Style.Fill.BackgroundColor);
        Assert.NotEqual(detalle.Cell(7, 2).Style.Fill.BackgroundColor, detalle.Cell(8, 2).Style.Fill.BackgroundColor);

        var materiales = libro.Worksheet("Materiales y proveedores");
        Assert.Equal(7, materiales.SheetView.SplitRow);
        Assert.Equal("A7:G10", materiales.AutoFilter.Range.RangeAddress.ToString());
    }

    [Fact]
    public async Task LasTablasSeAdaptanALaCantidadRealDeConceptos()
    {
        var datos = CrearDatos();
        for (int indice = 0; indice < 30; indice++)
        {
            datos.Conceptos.Insert(0, Material(100 + indice, 600 + indice, $"Material {indice}", "Proveedor C", 1m, UnidadMedida.Unidad, 1m, Moneda.UYU));
        }

        using var libro = await GenerarLibroAsync(datos);

        var detalle = libro.Worksheet("Detalle económico");
        Assert.Equal("A6:K44", detalle.AutoFilter.Range.RangeAddress.ToString());
        Assert.Equal(38, detalle.Cell(44, 1).GetDouble());

        var materiales = libro.Worksheet("Materiales y proveedores");
        Assert.Equal("A7:G40", materiales.AutoFilter.Range.RangeAddress.ToString());
        var proveedorC = Celda(materiales, "Proveedor C", desdeFila: 41);
        Assert.Equal(30, materiales.Cell(proveedorC.Address.RowNumber, 2).GetDouble());
    }

    // ----- S4-T12: consistencia del archivo generado -----

    // Cada importe que aparece en más de un lugar tiene que ser el mismo en las cuatro hojas, y las
    // sumas de las filas exportadas tienen que dar los subtotales exportados.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LasCuatroHojas_MuestranLosMismosImportesYSusFilasSuman(bool conMargen)
    {
        var datos = CrearDatos(conMargen: conMargen);

        using var libro = await GenerarLibroAsync(datos);
        var resumen = libro.Worksheet("Resumen");
        var detalle = libro.Worksheet("Detalle económico");
        var materiales = libro.Worksheet("Materiales y proveedores");
        var margen = libro.Worksheet("Margen y cotización");

        double Numero(IXLCell celda) => celda.IsEmpty() ? 0 : celda.GetDouble();
        double EnFilaDe(IXLWorksheet hoja, string etiqueta, int columna) =>
            Numero(hoja.Cell(Celda(hoja, etiqueta).Address.RowNumber, columna));
        void Iguales(double esperado, params double[] valores) =>
            Assert.All(valores, valor => Assert.Equal(esperado, valor, 8));

        int primerTipo = Celda(resumen, "Subtotal USD original").Address.RowNumber + 1;
        int filaTotal = primerTipo + 6;
        var filasDetalle = Enumerable.Range(7, datos.Conceptos.Count).ToList();
        var filasDeMaterial = filasDetalle.Where(fila => detalle.Cell(fila, 2).GetString() == "Material").ToList();

        // Totales y cotización confirmados.
        Iguales((double)datos.Presupuesto.TotalUSDConfirmado!.Value,
            Numero(Debajo(resumen, "IMPORTE TOTAL DEL PRESUPUESTO EN USD")),
            EnFilaDe(detalle, "Importe total del presupuesto expresado en USD", 10),
            Numero(Junto(margen, "Importe total del presupuesto expresado en USD")));
        Iguales((double)datos.Presupuesto.TotalUYUConfirmado!.Value,
            Numero(Debajo(resumen, "IMPORTE TOTAL DEL PRESUPUESTO EN UYU")),
            Numero(resumen.Cell(filaTotal, 4)),
            Numero(resumen.Cell(filaTotal, 7)),
            EnFilaDe(detalle, "Importe total del presupuesto expresado en UYU", 11),
            Numero(Junto(margen, "Importe total del presupuesto expresado en UYU")));
        Iguales((double)datos.Presupuesto.CotizacionConfirmada!.Value,
            Numero(Junto(resumen, "Cotización aplicada")),
            Numero(Junto(detalle, "Cotización aplicada")),
            Numero(Junto(margen, "Cotización aplicada (UYU por USD)")));

        // Subtotales en moneda original.
        Iguales(filasDetalle.Sum(fila => Numero(detalle.Cell(fila, 10))),
            Numero(resumen.Cell(filaTotal, 2)),
            Numero(Junto(detalle, "Subtotal de conceptos registrados en dólares")),
            Numero(Junto(margen, "Subtotal original USD")));
        Iguales(filasDetalle.Sum(fila => Numero(detalle.Cell(fila, 11))),
            Numero(resumen.Cell(filaTotal, 3)),
            EnFilaDe(detalle, "Subtotal de conceptos registrados en pesos (incluye el margen)", 11),
            Numero(Junto(margen, "Subtotal original UYU")));

        // Composición por tipo: sale de las filas del detalle y coincide con la hoja de margen.
        for (int fila = primerTipo; fila < filaTotal; fila++)
        {
            string tipo = resumen.Cell(fila, 1).GetString();
            var delTipo = filasDetalle.Where(f => detalle.Cell(f, 2).GetString() == tipo).ToList();
            Iguales(delTipo.Sum(f => Numero(detalle.Cell(f, 10))), Numero(resumen.Cell(fila, 2)));
            Iguales(delTipo.Sum(f => Numero(detalle.Cell(f, 11))), Numero(resumen.Cell(fila, 3)));
            Iguales(Numero(resumen.Cell(fila, 4)), Numero(resumen.Cell(fila, 7)));

            if (tipo != "Margen")
            {
                int filaMargen = Celda(margen, tipo).Address.RowNumber;
                Iguales(Numero(resumen.Cell(fila, 2)), Numero(margen.Cell(filaMargen, 3)));
                Iguales(Numero(resumen.Cell(fila, 3)), Numero(margen.Cell(filaMargen, 4)));
                Iguales(Numero(resumen.Cell(fila, 4)), Numero(margen.Cell(filaMargen, 5)));
            }
        }

        // Materiales: las mismas filas del detalle, y sus totales por moneda y por proveedor.
        for (int indice = 0; indice < filasDeMaterial.Count; indice++)
        {
            Assert.Equal(
                new[] { 4, 5, 6, 7, 8, 10, 11 }.Select(columna => detalle.Cell(filasDeMaterial[indice], columna).Value),
                Enumerable.Range(1, 7).Select(columna => materiales.Cell(8 + indice, columna).Value));
        }

        int primerProveedor = Celda(materiales, "Materiales distintos").Address.RowNumber + 1;
        var proveedores = Enumerable.Range(primerProveedor, 2).ToList();
        Iguales(filasDeMaterial.Sum(fila => Numero(detalle.Cell(fila, 10))),
            EnFilaDe(materiales, "Total de materiales registrados en USD", 6),
            proveedores.Sum(fila => Numero(materiales.Cell(fila, 3))),
            Numero(materiales.Cell(primerProveedor + 2, 3)));
        Iguales(filasDeMaterial.Sum(fila => Numero(detalle.Cell(fila, 11))),
            EnFilaDe(materiales, "Total de materiales registrados en UYU", 7),
            proveedores.Sum(fila => Numero(materiales.Cell(fila, 4))),
            Numero(materiales.Cell(primerProveedor + 2, 4)));

        // Costo + margen es el total confirmado en pesos (antes de redondear a dos decimales).
        double costo = Numero(Debajo(resumen, "COSTO ANTES DEL MARGEN (UYU)"));
        double importeMargen = 0;
        if (conMargen)
        {
            importeMargen = Numero(Debajo(resumen, "IMPORTE DEL MARGEN (UYU)"));
            Iguales(importeMargen,
                Numero(Junto(margen, "Importe del margen (UYU)")),
                filasDetalle.Where(f => detalle.Cell(f, 2).GetString() == "Margen").Sum(f => Numero(detalle.Cell(f, 11))));
        }

        Assert.Equal(
            datos.Presupuesto.TotalUYUConfirmado.Value,
            Math.Round((decimal)costo + (decimal)importeMargen, 2, MidpointRounding.AwayFromZero));
    }

    // ClosedXML toma el apóstrofo inicial como marca de texto y lo quita: lo exportado tiene que
    // ser exactamente lo guardado.
    [Theory]
    [InlineData("'Premium' 2x1")]
    [InlineData("''doble")]
    [InlineData("=1+1")]
    [InlineData("00123")]
    public async Task LosTextosGuardados_SeExportanSinAlterarse(string texto)
    {
        var original = CrearDatos();
        original.Presupuesto.NombreProyecto = texto;
        original.Conceptos[0] = Material(1, 501, texto, texto, 10m, UnidadMedida.Unidad, 50m, Moneda.USD, texto);
        var datos = new DatosExcelPresupuestoDto
        {
            Presupuesto = original.Presupuesto,
            NombreCliente = texto,
            NombreTipoProyecto = texto,
            NombreResponsable = texto,
            Conceptos = original.Conceptos,
            TiposConcepto = original.TiposConcepto
        };

        using var libro = await GenerarLibroAsync(datos);

        var resumen = libro.Worksheet("Resumen");
        Assert.All(["Proyecto", "Cliente", "Tipo de proyecto", "Responsable"],
            etiqueta => Assert.Equal(texto, Junto(resumen, etiqueta).GetString()));

        var detalle = libro.Worksheet("Detalle económico");
        Assert.All([3, 4, 5], columna => Assert.Equal(texto, detalle.Cell(7, columna).GetString()));

        var materiales = libro.Worksheet("Materiales y proveedores");
        Assert.All([1, 2], columna => Assert.Equal(texto, materiales.Cell(8, columna).GetString()));
        int primerProveedor = Celda(materiales, "Materiales distintos").Address.RowNumber + 1;
        Assert.Contains(texto, Enumerable.Range(primerProveedor, 2).Select(fila => materiales.Cell(fila, 1).GetString()));
    }

    // ----- Precisión numérica -----

    [Fact]
    public async Task UnPrecioConMasCifrasDeLasQueGuardaExcel_NoSeExportaAlterado()
    {
        var datos = CrearDatos();
        datos.Conceptos[0] = Material(1, 501, "Panel LED 40 W", "Proveedor A", 10m, UnidadMedida.Unidad, 50.0000000000000001m, Moneda.USD);

        var resultado = await GenerarAsync(datos);

        Assert.Equal(ResultadoGenerarExcel.DatosNoExportables, resultado.Estado);
        Assert.Equal(ArmadorContenidoExcelPresupuesto.MensajePrecisionExcel, resultado.MensajeError);
        Assert.Null(resultado.Archivo);
    }

    [Fact]
    public async Task ImportesCalculadosConMuchosDecimales_SeAclaranEnLaPlanilla()
    {
        var datos = CrearDatos();
        int indiceMargen = datos.Conceptos.FindIndex(fila => fila.TipoId == TipoConcepto.MargenId);
        datos.Conceptos[indiceMargen] = datos.Conceptos[indiceMargen] with { PorcentajeMargen = 12.3456789m };

        using var libro = await GenerarLibroAsync(datos);

        // El margen tiene más de 15 cifras: Excel guarda las primeras y la hoja lo avisa.
        Assert.Contains(Textos(libro), texto => texto.Contains("más de 15 cifras significativas"));
        AssertPorcentaje(0.123456789, libro.Worksheet("Detalle económico").Cell(14, 9));
    }

    [Fact]
    public async Task SinImportesExtremos_NoAgregaLaAclaracionDePrecision()
    {
        using var libro = await GenerarLibroAsync(CrearDatos());

        Assert.DoesNotContain(Textos(libro), texto => texto.Contains("15 cifras"));
    }

    // ----- Datos de prueba -----

    private static DatosExcelPresupuestoDto CrearDatos(bool confirmar = true, bool conMargen = true)
    {
        var presupuesto = new Presupuesto
        {
            Id = 1,
            Codigo = "PRES-20261201-ILUMINACION-0001",
            NombreProyecto = "Iluminación oficinas",
            ResponsableId = ResponsableId,
            PlazoVigenciaDias = 30,
            Estado = EstadoPresupuesto.ParaRevisionInterna,
            FechaCreacion = new DateTime(2026, 12, 1, 2, 0, 0, DateTimeKind.Utc)
        };

        var conceptos = new List<FilaConceptoDto>
        {
            Material(1, 501, "Panel LED 40 W", "Proveedor A", 10m, UnidadMedida.Unidad, 50m, Moneda.USD, "Luminarias"),
            Material(2, 502, "Cable eléctrico", "Proveedor B", 120.5m, UnidadMedida.Metro, 35.75m, Moneda.UYU),
            Material(3, 501, "Panel LED 40 W", "Proveedor A", 2m, UnidadMedida.Unidad, 50m, Moneda.USD),
            Importe(4, TipoConcepto.ManoDeObraId, "Mano de obra", "Instalación y montaje", 12000m, Moneda.UYU),
            Importe(5, TipoConcepto.AlquilerId, "Alquiler", "Plataforma elevadora", 150m, Moneda.USD),
            Importe(6, TipoConcepto.TrasladoId, "Traslado", "Transporte de equipos", 1000m, Moneda.UYU),
            Importe(7, TipoConcepto.CostosIndirectosId, "Costos indirectos", "Administración", 4000m, Moneda.UYU)
        };

        if (conMargen)
        {
            conceptos.Add(new FilaConceptoDto(8, TipoConcepto.MargenId, "Margen", null, "Margen comercial",
                null, null, null, null, null, null, null)
            {
                PorcentajeMargen = 15m,
                TiposBaseMargen = [TipoConcepto.MaterialId, TipoConcepto.ManoDeObraId]
            });
        }

        if (confirmar)
        {
            Confirmar(presupuesto, conMargen);
        }

        return new DatosExcelPresupuestoDto
        {
            Presupuesto = presupuesto,
            NombreCliente = "Cliente Ejemplo S.A.",
            NombreTipoProyecto = "Iluminación",
            NombreResponsable = "Ana Pérez",
            Conceptos = conceptos,
            TiposConcepto =
            [
                new(TipoConcepto.MaterialId, "Material"),
                new(TipoConcepto.ManoDeObraId, "Mano de obra"),
                new(TipoConcepto.AlquilerId, "Alquiler"),
                new(TipoConcepto.TrasladoId, "Traslado"),
                new(TipoConcepto.CostosIndirectosId, "Costos indirectos"),
                new(TipoConcepto.MargenId, "Margen")
            ]
        };
    }

    private static void Confirmar(Presupuesto presupuesto, bool conMargen = true)
    {
        // Sin margen: UYU 21.307,875 + 750 x 40 = 51.307,875 · USD 750 + 532,696875 = 1.282,696875.
        decimal totalUYU = conMargen ? 57354.06m : 51307.88m;
        decimal totalUSD = conMargen ? 1433.85m : 1282.70m;

        presupuesto.ConfirmarDatosEconomicos(
            totalUYU, totalUSD, 40m, FechaPublicacion, new DateTime(2026, 12, 5, 15, 0, 0, DateTimeKind.Utc));
    }

    private static FilaConceptoDto Material(int id, int materialId, string nombre, string proveedor, decimal cantidad,
        UnidadMedida unidad, decimal precio, Moneda moneda, string? detectado = null) =>
        new(id, TipoConcepto.MaterialId, "Material", detectado, nombre, materialId, id + 2000, proveedor,
            cantidad, unidad, precio, moneda);

    private static FilaConceptoDto Importe(int id, int tipoId, string tipo, string concepto, decimal importe, Moneda moneda) =>
        new(id, tipoId, tipo, null, concepto, null, null, null, null, null, importe, moneda);

    private static Usuario CrearUsuario(RolUsuario rol, int id) => new() { Id = id, Rol = rol, Activo = true };

    private static Task<ResultadoAccionGenerarExcel> GenerarAsync(DatosExcelPresupuestoDto datos, Usuario? usuario = null)
    {
        var caso = new GenerarExcelPresupuesto(
            new ConsultaFalsa(datos), new GeneradorExcelPresupuesto(), new RelojFijo(Ahora));

        return caso.EjecutarAsync(datos.Presupuesto.Id, usuario ?? CrearUsuario(RolUsuario.Operador, ResponsableId), CancellationToken.None);
    }

    private static async Task<XLWorkbook> GenerarLibroAsync(DatosExcelPresupuestoDto datos)
    {
        var resultado = await GenerarAsync(datos);
        Assert.Equal(ResultadoGenerarExcel.Generado, resultado.Estado);
        Assert.Equal("Presupuesto PRES-20261201-ILUMINACION-0001.xlsx", resultado.NombreArchivo);

        return new XLWorkbook(new MemoryStream(resultado.Archivo!));
    }

    private static string FotoDe(DatosExcelPresupuestoDto datos)
    {
        var p = datos.Presupuesto;
        return string.Join("|", p.Estado, p.TotalUYUConfirmado, p.TotalUSDConfirmado, p.CotizacionConfirmada,
            p.FechaCotizacionConfirmada, p.FechaConfirmacion, p.ConfirmacionDesactualizada,
            string.Join(";", datos.Conceptos.Select(c => $"{c.Id},{c.Cantidad},{c.PrecioUnitario},{c.Moneda},{c.SubtotalMargen}")));
    }

    // ----- Lectura del libro -----

    private static IEnumerable<string> Textos(XLWorkbook libro) =>
        libro.Worksheets.SelectMany(hoja => hoja.CellsUsed())
            .Where(celda => celda.DataType == XLDataType.Text)
            .Select(celda => celda.GetString());

    private static IXLCell Celda(IXLWorksheet hoja, string texto, int desdeFila = 1) =>
        hoja.CellsUsed().First(celda => celda.Address.RowNumber >= desdeFila
            && celda.DataType == XLDataType.Text && celda.GetString() == texto);

    // La celda de valor que está a la derecha de una etiqueta (saltea las celdas unidas a la etiqueta).
    private static IXLCell Junto(IXLWorksheet hoja, string etiqueta)
    {
        var celda = Celda(hoja, etiqueta);
        int columna = celda.IsMerged() ? celda.MergedRange().LastColumn().ColumnNumber() + 1 : celda.Address.ColumnNumber + 1;

        return hoja.Cell(celda.Address.RowNumber, columna);
    }

    private static IXLCell Debajo(IXLWorksheet hoja, string titulo)
    {
        var celda = Celda(hoja, titulo);
        return hoja.Cell(celda.Address.RowNumber + 1, celda.Address.ColumnNumber);
    }

    private static string FormatoNumerico(IXLCell celda)
    {
        string formato = celda.Style.NumberFormat.Format;
        int fin = formato.LastIndexOf('"');
        return formato[(fin + 1)..];
    }

    private static void AssertImporte(double esperado, string moneda, IXLCell celda, int? decimales = null)
    {
        Assert.Equal(XLDataType.Number, celda.DataType);
        Assert.Equal(esperado, celda.GetDouble(), 10);
        Assert.StartsWith($"\"{moneda} \"", celda.Style.NumberFormat.Format);

        if (decimales.HasValue)
        {
            Assert.EndsWith("#,##0." + new string('0', decimales.Value), celda.Style.NumberFormat.Format);
        }
    }

    private static void AssertCantidad(double esperado, IXLCell celda, string formato)
    {
        Assert.Equal(XLDataType.Number, celda.DataType);
        Assert.Equal(esperado, celda.GetDouble());
        Assert.Equal(formato, celda.Style.NumberFormat.Format);
    }

    private static void AssertPorcentaje(double esperado, IXLCell celda)
    {
        Assert.Equal(XLDataType.Number, celda.DataType);
        Assert.Equal(esperado, celda.GetDouble(), 12);
        Assert.EndsWith("%", celda.Style.NumberFormat.Format);
    }

    private static void AssertFecha(DateTime esperada, IXLCell celda)
    {
        Assert.Equal(XLDataType.DateTime, celda.DataType);
        Assert.Equal(esperada, celda.GetDateTime());
        Assert.Equal("dd/mm/yyyy", celda.Style.NumberFormat.Format);
    }

    private sealed class ConsultaFalsa(DatosExcelPresupuestoDto? datos) : IConsultaDatosExcelPresupuesto
    {
        public Task<DatosExcelPresupuestoDto?> ObtenerAsync(int presupuestoId, CancellationToken cancellationToken) =>
            Task.FromResult(datos);
    }
}
