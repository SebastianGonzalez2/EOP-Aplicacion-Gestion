using ClosedXML.Excel;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.Interfaces.Presupuestos;
using static EOP.Gestion.Infrastructure.Excel.EstilosExcelPresupuesto;

namespace EOP.Gestion.Infrastructure.Excel;

// S4-T10 (US-014, RF-37, RF-38): arma la planilla económica del presupuesto con ClosedXML.
//
// Recibe el contenido ya calculado por Core (ArmadorContenidoExcelPresupuesto) y solo lo acomoda
// en cuatro hojas: Resumen, Detalle económico, Materiales y proveedores, y Margen y cotización.
// No hace cuentas económicas ni escribe fórmulas de Excel: cada importe es el valor que calculó o
// conservó el sistema, escrito como número.
//
// Todo pasa en memoria: el archivo se devuelve como bytes y no se guarda en disco, en la base ni
// en Blob Storage. Tampoco necesita Microsoft Excel instalado.
public class GeneradorExcelPresupuesto : IGeneradorExcelPresupuesto
{
    public const string HojaResumen = "Resumen";
    public const string HojaDetalle = "Detalle económico";
    public const string HojaMateriales = "Materiales y proveedores";
    public const string HojaMargen = "Margen y cotización";

    public const string FuenteCotizacion = "BCU — datos de datosUruguay.com";

    private const string NotaMonedas =
        "Los importes totales en USD y en UYU representan el mismo presupuesto expresado en monedas diferentes. No deben sumarse entre sí.";

    public byte[] Generar(ContenidoExcelPresupuesto contenido)
    {
        using var libro = new XLWorkbook();

        libro.Style.Font.FontName = Fuente;
        libro.Style.Font.FontSize = TamanoFuente;
        libro.Style.Font.FontColor = TextoPrincipal;

        // Datos del archivo sin identificadores técnicos: solo un título descriptivo.
        libro.Properties.Title = "Presupuesto económico " + contenido.Codigo;
        libro.Properties.Author = "EOP — Sistema de Gestión";

        ArmarHojaResumen(libro.Worksheets.Add(HojaResumen), contenido);
        ArmarHojaDetalle(libro.Worksheets.Add(HojaDetalle), contenido);
        ArmarHojaMateriales(libro.Worksheets.Add(HojaMateriales), contenido);
        ArmarHojaMargen(libro.Worksheets.Add(HojaMargen), contenido);

        libro.Worksheet(HojaResumen).SetTabActive();

        using var memoria = new MemoryStream();
        libro.SaveAs(memoria);

        return memoria.ToArray();
    }

    // ===================== Hoja 1 — Resumen =====================

    private static void ArmarHojaResumen(IXLWorksheet hoja, ContenidoExcelPresupuesto contenido)
    {
        const int ultimaColumna = 8;

        EscribirTituloDeHoja(
            hoja,
            ultimaColumna,
            "EOP  |  Presupuesto económico",
            "01 / Resumen general · " + contenido.NombreProyecto,
            "Informe interno · " + contenido.Codigo);

        // ----- Identificación (columnas A a D) y resultados económicos (columnas F a H) -----
        EscribirEncabezadoDeSeccion(hoja, 6, 1, 4, "IDENTIFICACIÓN DEL PRESUPUESTO");
        EscribirEncabezadoDeSeccion(hoja, 6, 6, ultimaColumna, "RESULTADOS ECONÓMICOS");

        int fila = 7;
        EscribirDatoGeneral(hoja, fila, "Código", 1).Value = contenido.Codigo;
        fila++;
        EscribirTexto(EscribirDatoGeneral(hoja, fila, "Proyecto", 2), contenido.NombreProyecto);
        fila++;
        EscribirTexto(EscribirDatoGeneral(hoja, fila, "Cliente", 3), contenido.NombreCliente);
        fila++;
        EscribirTexto(EscribirDatoGeneral(hoja, fila, "Tipo de proyecto", 4), contenido.NombreTipoProyecto);
        fila++;
        EscribirTexto(EscribirDatoGeneral(hoja, fila, "Responsable", 5), contenido.NombreResponsable);
        fila++;
        EscribirDatoGeneral(hoja, fila, "Estado del presupuesto", 6).Value = NombreEstado(contenido.Estado);
        fila++;
        EscribirFecha(EscribirDatoGeneral(hoja, fila, "Fecha de creación", 7), contenido.FechaCreacion);
        fila++;
        EscribirDatoGeneral(hoja, fila, "Plazo de vigencia comercial", 8).Value =
            contenido.PlazoVigenciaDias + " días";
        fila++;
        EscribirFecha(EscribirDatoGeneral(hoja, fila, "Fecha de confirmación económica", 9), contenido.FechaConfirmacion);
        fila++;
        EscribirFecha(EscribirDatoGeneral(hoja, fila, "Fecha de generación del Excel", 10), contenido.FechaGeneracion);

        // Bloques destacados: cada uno ocupa dos filas (título chico y valor grande).
        EscribirTotalFinal(
            EscribirBloqueDestacado(hoja, 7, "IMPORTE TOTAL DEL PRESUPUESTO EN USD", true),
            contenido.TotalUSDConfirmado,
            Moneda.USD);

        EscribirTotalFinal(
            EscribirBloqueDestacado(hoja, 9, "IMPORTE TOTAL DEL PRESUPUESTO EN UYU", true),
            contenido.TotalUYUConfirmado,
            Moneda.UYU);

        EscribirImporte(
            EscribirBloqueDestacado(hoja, 11, "COSTO ANTES DEL MARGEN (UYU)", false),
            contenido.CostoAntesDelMargenUYU,
            Moneda.UYU);

        IXLCell celdaPorcentaje = EscribirBloqueDestacado(hoja, 13, "PORCENTAJE DE MARGEN APLICADO", false);
        IXLCell celdaMargen = EscribirBloqueDestacado(hoja, 15, "IMPORTE DEL MARGEN (UYU)", false);

        if (contenido.TieneMargen)
        {
            EscribirPorcentaje(celdaPorcentaje, contenido.PorcentajeMargen!.Value);
            EscribirImporte(celdaMargen, contenido.ImporteMargenUYU!.Value, Moneda.UYU);
        }
        else
        {
            // Sin margen no hay porcentaje ni importe: lo decimos en lugar de poner un cero.
            celdaPorcentaje.Value = "Sin margen";
            celdaMargen.Value = "Sin margen";
        }

        // ----- Composición por tipo de concepto -----
        int filaSeccion = 18;
        EscribirEncabezadoDeSeccion(hoja, filaSeccion, 1, 4, "COMPOSICIÓN POR TIPO DE CONCEPTO");
        EscribirEncabezadoDeSeccion(hoja, filaSeccion, 6, ultimaColumna, "COMPOSICIÓN ECONÓMICA EN UYU");

        int filaEncabezados = filaSeccion + 1;
        EscribirEncabezadosDeTabla(hoja, filaEncabezados, 1, new[]
        {
            "Tipo de concepto",
            "Subtotal USD original",
            "Subtotal UYU original",
            "Equivalente UYU"
        });
        EscribirEncabezadosDeTabla(hoja, filaEncabezados, 6, new[]
        {
            "Tipo de concepto",
            "Equivalente UYU",
            "Participación en el total"
        });

        int primeraFilaDatos = filaEncabezados + 1;
        int filaActual = primeraFilaDatos;
        int numeroDeFila = 1;

        foreach (SubtotalTipoExcel tipo in contenido.SubtotalesPorTipo)
        {
            hoja.Cell(filaActual, 1).Value = tipo.Nombre;
            EscribirImporte(hoja.Cell(filaActual, 2), tipo.SubtotalUSD, Moneda.USD);
            EscribirImporte(hoja.Cell(filaActual, 3), tipo.SubtotalUYU, Moneda.UYU);
            EscribirImporte(hoja.Cell(filaActual, 4), tipo.EquivalenteUYU, Moneda.UYU);
            AplicarEstiloFilaDeDatos(hoja.Range(filaActual, 1, filaActual, 4), numeroDeFila);

            // Representación visual: ClosedXML no arma gráficos, así que usamos barras de datos
            // dentro de las celdas (formato condicional de Excel), que muestran lo mismo.
            hoja.Cell(filaActual, 6).Value = tipo.Nombre;
            EscribirImporte(hoja.Cell(filaActual, 7), tipo.EquivalenteUYU, Moneda.UYU);
            EscribirParticipacion(hoja.Cell(filaActual, 8), tipo.EquivalenteUYU, contenido.TotalUYUConfirmado);
            AplicarEstiloFilaDeDatos(hoja.Range(filaActual, 6, filaActual, 8), numeroDeFila);

            filaActual++;
            numeroDeFila++;
        }

        int ultimaFilaDatos = filaActual - 1;

        if (ultimaFilaDatos >= primeraFilaDatos)
        {
            hoja.Range(primeraFilaDatos, 7, ultimaFilaDatos, 7)
                .AddConditionalFormat()
                .DataBar(VerdeAzulado)
                .Minimum(XLCFContentType.Number, 0)
                .HighestValue();
        }

        // Fila de totales: originales de cada moneda por separado y el total confirmado en pesos.
        hoja.Cell(filaActual, 1).Value = "Total";
        EscribirImporte(hoja.Cell(filaActual, 2), contenido.SubtotalOriginalUSD, Moneda.USD);
        EscribirImporte(hoja.Cell(filaActual, 3), contenido.SubtotalOriginalUYU, Moneda.UYU);
        EscribirTotalFinal(hoja.Cell(filaActual, 4), contenido.TotalUYUConfirmado, Moneda.UYU);
        AplicarEstiloTotal(hoja.Range(filaActual, 1, filaActual, 4));

        hoja.Cell(filaActual, 6).Value = "Total";
        EscribirTotalFinal(hoja.Cell(filaActual, 7), contenido.TotalUYUConfirmado, Moneda.UYU);
        hoja.Cell(filaActual, 8).Value = 1;
        hoja.Cell(filaActual, 8).Style.NumberFormat.Format = "0%";
        AplicarEstiloTotal(hoja.Range(filaActual, 6, filaActual, 8));

        // ----- Cotización y aclaraciones -----
        filaActual = filaActual + 2;
        IXLCell celdaCotizacion = EscribirEtiquetaYValor(hoja, filaActual, 1, 2, 3, 4, "Cotización aplicada", 1);
        EscribirCotizacion(celdaCotizacion, contenido.CotizacionConfirmada, "1 USD = ", " UYU");
        AplicarEstiloTotal(hoja.Range(filaActual, 1, filaActual, 4));
        hoja.Range(filaActual, 1, filaActual, 4).Style.Font.FontColor = VerdeAzulado;

        filaActual = filaActual + 2;
        EscribirNota(hoja, filaActual, ultimaColumna, NotaMonedas);
        filaActual++;
        EscribirNota(hoja, filaActual, ultimaColumna,
            "Informe interno de solo lectura, generado con los datos económicos confirmados del presupuesto. No es una propuesta comercial.");

        TerminarHoja(hoja, new double[] { 30, 20, 20, 20, 3, 22, 22, 16 }, entraEnUnaPagina: true);
    }

    // Una fila de la identificación: etiqueta en A y valor en B:D.
    private static IXLCell EscribirDatoGeneral(IXLWorksheet hoja, int fila, string etiqueta, int numeroDeFila)
    {
        return EscribirEtiquetaYValor(hoja, fila, 1, 1, 2, 4, etiqueta, numeroDeFila);
    }

    // Un bloque destacado de la columna de resultados (F:H): título en una fila y valor grande
    // en la siguiente. Los dos importes totales llevan un fondo más marcado.
    private static IXLCell EscribirBloqueDestacado(IXLWorksheet hoja, int fila, string titulo, bool esTotalDelPresupuesto)
    {
        IXLRange rangoTitulo = hoja.Range(fila, 6, fila, 8);
        rangoTitulo.Merge();
        rangoTitulo.FirstCell().Value = titulo;
        rangoTitulo.Style.Fill.BackgroundColor = FondoSuave;
        rangoTitulo.Style.Font.FontColor = TextoSecundario;
        rangoTitulo.Style.Font.FontSize = 10;
        rangoTitulo.Style.Font.Bold = true;

        IXLRange rangoValor = hoja.Range(fila + 1, 6, fila + 1, 8);
        rangoValor.Merge();
        rangoValor.Style.Font.FontColor = AzulOscuro;
        rangoValor.Style.Font.FontSize = 18;
        rangoValor.Style.Font.Bold = true;

        if (esTotalDelPresupuesto)
        {
            rangoValor.Style.Fill.BackgroundColor = FondoTotalDestacado;
        }
        else
        {
            rangoValor.Style.Fill.BackgroundColor = FondoSuave;
        }

        IXLRange bloque = hoja.Range(fila, 6, fila + 1, 8);
        bloque.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        bloque.Style.Border.OutsideBorderColor = BordeSuave;

        hoja.Row(fila + 1).Height = 32;

        return rangoValor.FirstCell();
    }

    // Qué parte del total en pesos representa cada tipo. Es solo para la lectura visual.
    private static void EscribirParticipacion(IXLCell celda, decimal equivalenteUYU, decimal totalUYU)
    {
        if (totalUYU == 0)
        {
            return;
        }

        celda.Value = (double)(equivalenteUYU / totalUYU);
        celda.Style.NumberFormat.Format = "0.0%";
    }

    // ===================== Hoja 2 — Detalle económico =====================

    private static void ArmarHojaDetalle(IXLWorksheet hoja, ContenidoExcelPresupuesto contenido)
    {
        const int ultimaColumna = 11;

        EscribirTituloDeHoja(
            hoja,
            ultimaColumna,
            "EOP  |  Detalle económico",
            "02 / Conceptos registrados · Importes en moneda original",
            "Informe interno · " + contenido.Codigo);

        int filaEncabezados = 6;
        EscribirEncabezadosDeTabla(hoja, filaEncabezados, 1, new[]
        {
            "N.º",
            "Tipo",
            "Concepto detectado",
            "Concepto",
            "Proveedor",
            "Cantidad",
            "Unidad",
            "Precio unitario / importe",
            "Margen %",
            "Subtotal USD",
            "Subtotal UYU"
        });

        int filaActual = filaEncabezados + 1;

        foreach (FilaExcelConcepto concepto in contenido.Conceptos)
        {
            EscribirEntero(hoja.Cell(filaActual, 1), concepto.Numero);
            hoja.Cell(filaActual, 2).Value = concepto.Tipo;
            EscribirTextoSiHay(hoja.Cell(filaActual, 3), concepto.ConceptoDetectado);
            EscribirTextoSiHay(hoja.Cell(filaActual, 4), concepto.Concepto);
            EscribirTextoSiHay(hoja.Cell(filaActual, 5), concepto.Proveedor);

            if (concepto.Cantidad.HasValue)
            {
                EscribirCantidad(hoja.Cell(filaActual, 6), concepto.Cantidad.Value);
            }

            if (concepto.Unidad.HasValue)
            {
                hoja.Cell(filaActual, 7).Value = NombreUnidad(concepto.Unidad.Value);
            }

            // El precio o importe muestra su moneda en el mismo formato (no hay columna de moneda).
            if (concepto.PrecioUnitario.HasValue && concepto.Moneda.HasValue)
            {
                EscribirImporte(hoja.Cell(filaActual, 8), concepto.PrecioUnitario.Value, concepto.Moneda.Value);
            }

            if (concepto.PorcentajeMargen.HasValue)
            {
                EscribirPorcentaje(hoja.Cell(filaActual, 9), concepto.PorcentajeMargen.Value);
            }

            // Cada subtotal solo en la columna de su moneda original; la otra queda vacía.
            if (concepto.SubtotalUSD.HasValue)
            {
                EscribirImporte(hoja.Cell(filaActual, 10), concepto.SubtotalUSD.Value, Moneda.USD);
            }

            if (concepto.SubtotalUYU.HasValue)
            {
                EscribirImporte(hoja.Cell(filaActual, 11), concepto.SubtotalUYU.Value, Moneda.UYU);
            }

            AplicarEstiloFilaDeDatos(hoja.Range(filaActual, 1, filaActual, ultimaColumna), concepto.Numero);
            filaActual++;
        }

        int ultimaFilaTabla = filaActual - 1;

        if (ultimaFilaTabla > filaEncabezados)
        {
            hoja.Range(filaEncabezados, 1, ultimaFilaTabla, ultimaColumna).SetAutoFilter();
        }
        else
        {
            EscribirFilaSinDatos(hoja, filaActual, 1, ultimaColumna, "El presupuesto no tiene conceptos registrados.");
            filaActual++;
        }

        hoja.SheetView.FreezeRows(filaEncabezados);

        // ----- Importes en moneda original y totales -----
        filaActual = filaActual + 2;
        EscribirEncabezadoDeSeccion(hoja, filaActual, 1, ultimaColumna, "IMPORTES EN MONEDA ORIGINAL");

        filaActual++;
        IXLCell celdaDolares = EscribirEtiquetaYValor(hoja, filaActual, 1, 9, 10, 10,
            "Subtotal de conceptos registrados en dólares", 1);
        EscribirImporte(celdaDolares, contenido.SubtotalOriginalUSD, Moneda.USD);
        AplicarEstiloFilaDeDatos(hoja.Range(filaActual, 11, filaActual, 11), 1);

        filaActual++;
        EscribirEtiquetaYValor(hoja, filaActual, 1, 9, 10, 10,
            "Subtotal de conceptos registrados en pesos (incluye el margen)", 2);
        EscribirImporte(hoja.Cell(filaActual, 11), contenido.SubtotalOriginalUYU, Moneda.UYU);
        AplicarEstiloFilaDeDatos(hoja.Range(filaActual, 11, filaActual, 11), 2);

        filaActual++;
        IXLCell celdaCotizacion = EscribirEtiquetaYValor(hoja, filaActual, 1, 9, 10, 11, "Cotización aplicada", 1);
        EscribirCotizacion(celdaCotizacion, contenido.CotizacionConfirmada, "1 USD = ", " UYU");

        filaActual = filaActual + 2;
        EscribirEncabezadoDeSeccion(hoja, filaActual, 1, ultimaColumna, "IMPORTE TOTAL DEL PRESUPUESTO");

        filaActual++;
        hoja.Range(filaActual, 1, filaActual, 9).Merge().FirstCell().Value =
            "Importe total del presupuesto expresado en USD";
        EscribirTotalFinal(hoja.Cell(filaActual, 10), contenido.TotalUSDConfirmado, Moneda.USD);
        AplicarEstiloTotal(hoja.Range(filaActual, 1, filaActual, ultimaColumna));

        filaActual++;
        hoja.Range(filaActual, 1, filaActual, 9).Merge().FirstCell().Value =
            "Importe total del presupuesto expresado en UYU";
        EscribirTotalFinal(hoja.Cell(filaActual, 11), contenido.TotalUYUConfirmado, Moneda.UYU);
        AplicarEstiloTotal(hoja.Range(filaActual, 1, filaActual, ultimaColumna));

        filaActual = filaActual + 2;
        EscribirNota(hoja, filaActual, ultimaColumna,
            "Los subtotales están en la moneda original de cada concepto. " + NotaMonedas);

        if (contenido.HayImportesConMasCifrasQueExcel)
        {
            filaActual++;
            EscribirNota(hoja, filaActual, ultimaColumna,
                "Algunos subtotales calculados tienen más de 15 cifras significativas: Excel conserva las primeras 15. Los importes totales no se ven afectados.");
        }

        TerminarHoja(hoja, new double[] { 7, 18, 22, 30, 22, 12, 11, 22, 11, 18, 18 }, entraEnUnaPagina: false);
    }

    // ===================== Hoja 3 — Materiales y proveedores =====================

    private static void ArmarHojaMateriales(IXLWorksheet hoja, ContenidoExcelPresupuesto contenido)
    {
        const int ultimaColumna = 7;

        EscribirTituloDeHoja(
            hoja,
            ultimaColumna,
            "EOP  |  Materiales y proveedores",
            "03 / Referencias seleccionadas · Precios históricos del presupuesto",
            "Informe interno · " + contenido.Codigo);

        EscribirEncabezadoDeSeccion(hoja, 6, 1, ultimaColumna, "MATERIALES DEL PRESUPUESTO");

        int filaEncabezados = 7;
        EscribirEncabezadosDeTabla(hoja, filaEncabezados, 1, new[]
        {
            "Material",
            "Proveedor",
            "Cantidad",
            "Unidad",
            "Precio unitario histórico",
            "Subtotal USD",
            "Subtotal UYU"
        });

        int filaActual = filaEncabezados + 1;
        int numeroDeFila = 1;

        foreach (FilaExcelConcepto concepto in contenido.Conceptos)
        {
            if (concepto.TipoId != TipoConcepto.MaterialId)
            {
                continue;
            }

            EscribirTextoSiHay(hoja.Cell(filaActual, 1), concepto.Concepto);
            EscribirTextoSiHay(hoja.Cell(filaActual, 2), concepto.Proveedor);

            if (concepto.Cantidad.HasValue)
            {
                EscribirCantidad(hoja.Cell(filaActual, 3), concepto.Cantidad.Value);
            }

            if (concepto.Unidad.HasValue)
            {
                hoja.Cell(filaActual, 4).Value = NombreUnidad(concepto.Unidad.Value);
            }

            if (concepto.PrecioUnitario.HasValue && concepto.Moneda.HasValue)
            {
                EscribirImporte(hoja.Cell(filaActual, 5), concepto.PrecioUnitario.Value, concepto.Moneda.Value);
            }

            if (concepto.SubtotalUSD.HasValue)
            {
                EscribirImporte(hoja.Cell(filaActual, 6), concepto.SubtotalUSD.Value, Moneda.USD);
            }

            if (concepto.SubtotalUYU.HasValue)
            {
                EscribirImporte(hoja.Cell(filaActual, 7), concepto.SubtotalUYU.Value, Moneda.UYU);
            }

            AplicarEstiloFilaDeDatos(hoja.Range(filaActual, 1, filaActual, ultimaColumna), numeroDeFila);
            filaActual++;
            numeroDeFila++;
        }

        int ultimaFilaTabla = filaActual - 1;

        if (ultimaFilaTabla > filaEncabezados)
        {
            hoja.Range(filaEncabezados, 1, ultimaFilaTabla, ultimaColumna).SetAutoFilter();
        }
        else
        {
            EscribirFilaSinDatos(hoja, filaActual, 1, ultimaColumna, "El presupuesto no tiene materiales registrados.");
            filaActual++;
        }

        hoja.SheetView.FreezeRows(filaEncabezados);

        // Totales de materiales: uno por moneda, sin convertir.
        SubtotalTipoExcel? totalMateriales = contenido.SubtotalesPorTipo.Find(tipo => tipo.TipoId == TipoConcepto.MaterialId);
        decimal totalMaterialesUSD = 0;
        decimal totalMaterialesUYU = 0;

        if (totalMateriales != null)
        {
            totalMaterialesUSD = totalMateriales.SubtotalUSD;
            totalMaterialesUYU = totalMateriales.SubtotalUYU;
        }

        filaActual++;
        hoja.Range(filaActual, 1, filaActual, 5).Merge().FirstCell().Value = "Total de materiales registrados en USD";
        EscribirImporte(hoja.Cell(filaActual, 6), totalMaterialesUSD, Moneda.USD);
        AplicarEstiloTotal(hoja.Range(filaActual, 1, filaActual, ultimaColumna));

        filaActual++;
        hoja.Range(filaActual, 1, filaActual, 5).Merge().FirstCell().Value = "Total de materiales registrados en UYU";
        EscribirImporte(hoja.Cell(filaActual, 7), totalMaterialesUYU, Moneda.UYU);
        AplicarEstiloTotal(hoja.Range(filaActual, 1, filaActual, ultimaColumna));

        // ----- Resumen por proveedor -----
        filaActual = filaActual + 3;
        EscribirEncabezadoDeSeccion(hoja, filaActual, 1, ultimaColumna, "RESUMEN POR PROVEEDOR");

        filaActual++;
        EscribirEncabezadosDeTabla(hoja, filaActual, 1, new[]
        {
            "Proveedor",
            "Materiales distintos",
            "Total USD",
            "Total UYU"
        });

        filaActual++;
        numeroDeFila = 1;

        foreach (ResumenProveedorExcel proveedor in contenido.Proveedores)
        {
            EscribirTexto(hoja.Cell(filaActual, 1), proveedor.Proveedor);
            EscribirEntero(hoja.Cell(filaActual, 2), proveedor.CantidadMaterialesDistintos);
            EscribirImporte(hoja.Cell(filaActual, 3), proveedor.TotalUSD, Moneda.USD);
            EscribirImporte(hoja.Cell(filaActual, 4), proveedor.TotalUYU, Moneda.UYU);
            AplicarEstiloFilaDeDatos(hoja.Range(filaActual, 1, filaActual, 4), numeroDeFila);

            filaActual++;
            numeroDeFila++;
        }

        if (contenido.Proveedores.Count == 0)
        {
            EscribirFilaSinDatos(hoja, filaActual, 1, 4, "No hay proveedores asociados a materiales.");
            filaActual++;
        }
        else
        {
            hoja.Cell(filaActual, 1).Value = "Total";
            EscribirImporte(hoja.Cell(filaActual, 3), totalMaterialesUSD, Moneda.USD);
            EscribirImporte(hoja.Cell(filaActual, 4), totalMaterialesUYU, Moneda.UYU);
            AplicarEstiloTotal(hoja.Range(filaActual, 1, filaActual, 4));
            filaActual++;
        }

        filaActual = filaActual + 2;
        EscribirNota(hoja, filaActual, ultimaColumna,
            "Se muestran el nombre, la unidad, el precio unitario y la moneda históricos conservados en el presupuesto; el proveedor se identifica por la referencia elegida. No se usan los precios actuales del catálogo.");

        TerminarHoja(hoja, new double[] { 30, 26, 12, 12, 24, 18, 18 }, entraEnUnaPagina: false);
    }

    // ===================== Hoja 4 — Margen y cotización =====================

    private static void ArmarHojaMargen(IXLWorksheet hoja, ContenidoExcelPresupuesto contenido)
    {
        const int ultimaColumna = 6;

        EscribirTituloDeHoja(
            hoja,
            ultimaColumna,
            "EOP  |  Margen y cotización",
            "04 / Trazabilidad económica · Base de cálculo y conversión",
            "Informe interno · " + contenido.Codigo);

        EscribirEncabezadoDeSeccion(hoja, 6, 1, ultimaColumna, "BASE DE CÁLCULO DEL MARGEN");

        EscribirEncabezadosDeTabla(hoja, 7, 1, new[]
        {
            "Tipo de concepto",
            "Incluido en la base",
            "Subtotal USD original",
            "Subtotal UYU original",
            "Equivalente UYU",
            "Aporte a la base en UYU"
        });

        int filaActual = 8;
        int numeroDeFila = 1;

        foreach (SubtotalTipoExcel tipo in contenido.SubtotalesPorTipo)
        {
            // El margen nunca forma parte de su propia base, así que no va en esta tabla.
            if (tipo.TipoId == TipoConcepto.MargenId)
            {
                continue;
            }

            hoja.Cell(filaActual, 1).Value = tipo.Nombre;

            if (tipo.IncluidoEnBaseMargen)
            {
                hoja.Cell(filaActual, 2).Value = "Sí";
            }
            else
            {
                hoja.Cell(filaActual, 2).Value = "No";
            }

            EscribirImporte(hoja.Cell(filaActual, 3), tipo.SubtotalUSD, Moneda.USD);
            EscribirImporte(hoja.Cell(filaActual, 4), tipo.SubtotalUYU, Moneda.UYU);
            EscribirImporte(hoja.Cell(filaActual, 5), tipo.EquivalenteUYU, Moneda.UYU);

            // Sin margen no hay base: dejamos el aporte vacío en lugar de inventar un valor.
            if (contenido.TieneMargen)
            {
                EscribirImporte(hoja.Cell(filaActual, 6), tipo.AporteBaseMargenUYU, Moneda.UYU);
            }

            AplicarEstiloFilaDeDatos(hoja.Range(filaActual, 1, filaActual, ultimaColumna), numeroDeFila);
            filaActual++;
            numeroDeFila++;
        }

        filaActual++;
        IXLCell celdaBase = EscribirFilaResultadoMargen(hoja, filaActual, "Base de cálculo seleccionada (UYU)");
        filaActual++;
        IXLCell celdaPorcentaje = EscribirFilaResultadoMargen(hoja, filaActual, "Porcentaje de margen aplicado");
        filaActual++;
        IXLCell celdaImporte = EscribirFilaResultadoMargen(hoja, filaActual, "Importe del margen (UYU)");

        if (contenido.TieneMargen)
        {
            EscribirImporte(celdaBase, contenido.BaseMargenUYU!.Value, Moneda.UYU);
            EscribirPorcentaje(celdaPorcentaje, contenido.PorcentajeMargen!.Value);
            EscribirImporte(celdaImporte, contenido.ImporteMargenUYU!.Value, Moneda.UYU);
        }
        else
        {
            celdaBase.Value = "Sin margen";
            celdaPorcentaje.Value = "Sin margen";
            celdaImporte.Value = "Sin margen";

            filaActual++;
            EscribirNota(hoja, filaActual, ultimaColumna, "El presupuesto no tiene un concepto de margen registrado.");
        }

        // ----- Cotización y totales -----
        filaActual = filaActual + 3;
        EscribirEncabezadoDeSeccion(hoja, filaActual, 1, ultimaColumna, "COTIZACIÓN Y TOTALES CONFIRMADOS");

        filaActual++;
        EscribirDatoDeCotizacion(hoja, filaActual, "Fuente de la cotización", 1).Value = FuenteCotizacion;
        filaActual++;
        EscribirCotizacion(
            EscribirDatoDeCotizacion(hoja, filaActual, "Cotización aplicada (UYU por USD)", 2),
            contenido.CotizacionConfirmada,
            string.Empty,
            " UYU/USD");
        filaActual++;
        EscribirFecha(
            EscribirDatoDeCotizacion(hoja, filaActual, "Fecha de publicación de la cotización", 3),
            contenido.FechaPublicacionCotizacion);
        filaActual++;
        EscribirFecha(
            EscribirDatoDeCotizacion(hoja, filaActual, "Fecha de confirmación económica", 4),
            contenido.FechaConfirmacion);
        filaActual++;
        EscribirImporte(
            EscribirDatoDeCotizacion(hoja, filaActual, "Subtotal original USD", 5),
            contenido.SubtotalOriginalUSD,
            Moneda.USD);
        filaActual++;
        EscribirImporte(
            EscribirDatoDeCotizacion(hoja, filaActual, "Subtotal original UYU", 6),
            contenido.SubtotalOriginalUYU,
            Moneda.UYU);

        filaActual++;
        EscribirTotalFinal(
            EscribirDatoDeCotizacion(hoja, filaActual, "Importe total del presupuesto expresado en USD", 7),
            contenido.TotalUSDConfirmado,
            Moneda.USD);
        AplicarEstiloTotal(hoja.Range(filaActual, 1, filaActual, ultimaColumna));

        filaActual++;
        EscribirTotalFinal(
            EscribirDatoDeCotizacion(hoja, filaActual, "Importe total del presupuesto expresado en UYU", 8),
            contenido.TotalUYUConfirmado,
            Moneda.UYU);
        AplicarEstiloTotal(hoja.Range(filaActual, 1, filaActual, ultimaColumna));

        filaActual = filaActual + 2;
        EscribirNota(hoja, filaActual, ultimaColumna,
            "Los importes totales y la cotización son los conservados al confirmar los datos económicos del presupuesto.");
        filaActual++;
        EscribirNota(hoja, filaActual, ultimaColumna, NotaMonedas);

        TerminarHoja(hoja, new double[] { 28, 18, 20, 20, 20, 22 }, entraEnUnaPagina: true);
    }

    // Base, porcentaje e importe del margen: etiqueta en A:E y valor en F.
    private static IXLCell EscribirFilaResultadoMargen(IXLWorksheet hoja, int fila, string etiqueta)
    {
        IXLCell celdaValor = EscribirEtiquetaYValor(hoja, fila, 1, 5, 6, 6, etiqueta, 1);
        AplicarEstiloTotal(hoja.Range(fila, 1, fila, 6));

        return celdaValor;
    }

    // Una fila de la sección de cotización: etiqueta en A:C y valor en D:F.
    private static IXLCell EscribirDatoDeCotizacion(IXLWorksheet hoja, int fila, string etiqueta, int numeroDeFila)
    {
        return EscribirEtiquetaYValor(hoja, fila, 1, 3, 4, 6, etiqueta, numeroDeFila);
    }

    // ===================== Comunes =====================

    private static void EscribirTextoSiHay(IXLCell celda, string? texto)
    {
        if (!string.IsNullOrWhiteSpace(texto))
        {
            EscribirTexto(celda, texto);
        }
    }

    private static void EscribirFilaSinDatos(IXLWorksheet hoja, int fila, int primeraColumna, int ultimaColumna, string texto)
    {
        IXLRange rango = hoja.Range(fila, primeraColumna, fila, ultimaColumna);
        rango.Merge();
        rango.FirstCell().Value = texto;
        AplicarEstiloFilaDeDatos(rango, 1);
        rango.Style.Font.Italic = true;
        rango.Style.Font.FontColor = TextoSecundario;
    }
}
