using ClosedXML.Excel;
using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.Entidades.Catalogo;
using EOP.Gestion.Core.Entidades.Presupuestos;
using EOP.Gestion.Core.ServiciosDominio.Presupuestos;

namespace EOP.Gestion.Infrastructure.Excel;

// S4-T10: colores, formatos y piezas visuales que comparten las cuatro hojas del Excel.
//
// Los tenemos todos juntos para que la planilla se vea igual en todas las hojas (mismos
// encabezados, mismas filas alternadas, mismos totales). Los colores son los acordados para la
// planilla: azul oscuro #173B50 para los encabezados principales y verde azulado #176B75 para los
// encabezados de las tablas.
internal static class EstilosExcelPresupuesto
{
    public const string Fuente = "Calibri";
    public const double TamanoFuente = 11;

    public static readonly XLColor AzulOscuro = XLColor.FromHtml("#173B50");
    public static readonly XLColor VerdeAzulado = XLColor.FromHtml("#176B75");
    public static readonly XLColor Blanco = XLColor.FromHtml("#FFFFFF");
    public static readonly XLColor GrisFilaAlterna = XLColor.FromHtml("#F3F6F8");
    public static readonly XLColor FondoSuave = XLColor.FromHtml("#E8F2F5");
    public static readonly XLColor FondoTotalDestacado = XLColor.FromHtml("#DDEEE5");
    public static readonly XLColor TextoPrincipal = XLColor.FromHtml("#203A49");
    public static readonly XLColor TextoSecundario = XLColor.FromHtml("#546B78");
    public static readonly XLColor BordeSuave = XLColor.FromHtml("#D5DEE3");

    // Ancho máximo de una columna. Un texto más largo se ajusta en varias líneas en vez de
    // estirar la columna sin límite.
    private const double AnchoMaximoColumna = 55;

    // ----- Piezas de las hojas -----

    // Título grande (dos filas), subtítulo y una línea de identificación. Igual en las cuatro hojas.
    public static void EscribirTituloDeHoja(IXLWorksheet hoja, int ultimaColumna, string titulo, string subtitulo, string identificacion)
    {
        IXLRange rangoTitulo = hoja.Range(1, 1, 2, ultimaColumna);
        rangoTitulo.Merge();
        rangoTitulo.FirstCell().Value = titulo;
        rangoTitulo.Style.Fill.BackgroundColor = AzulOscuro;
        rangoTitulo.Style.Font.FontColor = Blanco;
        rangoTitulo.Style.Font.Bold = true;
        rangoTitulo.Style.Font.FontSize = 20;
        hoja.Row(1).Height = 22;
        hoja.Row(2).Height = 22;

        IXLRange rangoSubtitulo = hoja.Range(3, 1, 3, ultimaColumna);
        rangoSubtitulo.Merge();
        rangoSubtitulo.FirstCell().Value = subtitulo;
        rangoSubtitulo.Style.Fill.BackgroundColor = FondoSuave;
        rangoSubtitulo.Style.Font.FontColor = TextoSecundario;
        hoja.Row(3).Height = 25;

        IXLRange rangoIdentificacion = hoja.Range(4, 1, 4, ultimaColumna);
        rangoIdentificacion.Merge();
        rangoIdentificacion.FirstCell().Value = identificacion;
        rangoIdentificacion.Style.Font.FontColor = VerdeAzulado;
        rangoIdentificacion.Style.Font.Bold = true;
        rangoIdentificacion.Style.Font.FontSize = 10;
        hoja.Row(4).Height = 23;
    }

    // Encabezado azul oscuro que separa una sección de la hoja.
    public static void EscribirEncabezadoDeSeccion(IXLWorksheet hoja, int fila, int primeraColumna, int ultimaColumna, string texto)
    {
        IXLRange rango = hoja.Range(fila, primeraColumna, fila, ultimaColumna);
        rango.Merge();
        rango.FirstCell().Value = texto;
        rango.Style.Fill.BackgroundColor = AzulOscuro;
        rango.Style.Font.FontColor = Blanco;
        rango.Style.Font.Bold = true;
        rango.Style.Font.FontSize = 12;
        hoja.Row(fila).Height = 25;
    }

    // Fila de títulos de columnas de una tabla, en verde azulado.
    public static void EscribirEncabezadosDeTabla(IXLWorksheet hoja, int fila, int primeraColumna, string[] titulos)
    {
        for (int indice = 0; indice < titulos.Length; indice++)
        {
            hoja.Cell(fila, primeraColumna + indice).Value = titulos[indice];
        }

        IXLRange rango = hoja.Range(fila, primeraColumna, fila, primeraColumna + titulos.Length - 1);
        rango.Style.Fill.BackgroundColor = VerdeAzulado;
        rango.Style.Font.FontColor = Blanco;
        rango.Style.Font.Bold = true;
        rango.Style.Alignment.WrapText = true;
        rango.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.OutsideBorderColor = VerdeAzulado;
        hoja.Row(fila).Height = 30;
    }

    // Filas alternadas en blanco y gris claro, con bordes suaves.
    public static void AplicarEstiloFilaDeDatos(IXLRange rango, int numeroDeFila)
    {
        if (numeroDeFila % 2 == 0)
        {
            rango.Style.Fill.BackgroundColor = GrisFilaAlterna;
        }
        else
        {
            rango.Style.Fill.BackgroundColor = Blanco;
        }

        rango.Style.Font.FontColor = TextoPrincipal;
        rango.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.BottomBorderColor = BordeSuave;
        rango.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.InsideBorderColor = BordeSuave;
        rango.Style.Border.LeftBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.LeftBorderColor = BordeSuave;
        rango.Style.Border.RightBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.RightBorderColor = BordeSuave;
        rango.Worksheet.Row(rango.FirstRow().RowNumber()).Height = 24;
    }

    // Totales: fondo suave y negrita.
    public static void AplicarEstiloTotal(IXLRange rango)
    {
        rango.Style.Fill.BackgroundColor = FondoSuave;
        rango.Style.Font.FontColor = AzulOscuro;
        rango.Style.Font.Bold = true;
        rango.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.OutsideBorderColor = BordeSuave;
        rango.Worksheet.Row(rango.FirstRow().RowNumber()).Height = 26;
    }

    // Una fila «etiqueta → valor»: la etiqueta ocupa las columnas indicadas (unidas) y el valor
    // va en su celda o grupo de celdas. Devuelve la celda donde hay que escribir el valor.
    public static IXLCell EscribirEtiquetaYValor(
        IXLWorksheet hoja,
        int fila,
        int primeraColumnaEtiqueta,
        int ultimaColumnaEtiqueta,
        int primeraColumnaValor,
        int ultimaColumnaValor,
        string etiqueta,
        int numeroDeFila)
    {
        IXLRange rangoEtiqueta = hoja.Range(fila, primeraColumnaEtiqueta, fila, ultimaColumnaEtiqueta);
        if (ultimaColumnaEtiqueta > primeraColumnaEtiqueta)
        {
            rangoEtiqueta.Merge();
        }

        rangoEtiqueta.FirstCell().Value = etiqueta;
        rangoEtiqueta.Style.Font.Bold = true;

        IXLRange rangoValor = hoja.Range(fila, primeraColumnaValor, fila, ultimaColumnaValor);
        if (ultimaColumnaValor > primeraColumnaValor)
        {
            rangoValor.Merge();
        }

        AplicarEstiloFilaDeDatos(hoja.Range(fila, primeraColumnaEtiqueta, fila, ultimaColumnaValor), numeroDeFila);
        rangoEtiqueta.Style.Font.FontColor = AzulOscuro;

        return rangoValor.FirstCell();
    }

    // Una nota aclaratoria en letra chica, ocupando todo el ancho de la hoja.
    public static void EscribirNota(IXLWorksheet hoja, int fila, int ultimaColumna, string texto)
    {
        IXLRange rango = hoja.Range(fila, 1, fila, ultimaColumna);
        rango.Merge();
        rango.FirstCell().Value = texto;
        rango.Style.Font.FontColor = TextoSecundario;
        rango.Style.Font.FontSize = 10;
        rango.Style.Alignment.WrapText = true;
        hoja.Row(fila).Height = 22;
    }

    // ----- Valores numéricos -----
    //
    // Los importes se escriben como números de verdad (no como texto) y la moneda se muestra con un
    // formato personalizado de Excel: «"USD "#,##0.00». En esos formatos el punto y la coma son
    // posiciones, no caracteres: Excel los muestra con los separadores de la configuración regional,
    // así que en Uruguay se ve USD 1.234,50.

    // Importe en una moneda, con los decimales que realmente tiene (mínimo dos).
    public static void EscribirImporte(IXLCell celda, decimal importe, Moneda moneda)
    {
        celda.Value = (double)importe;
        celda.Style.NumberFormat.Format = FormatoMoneda(moneda, DecimalesParaMostrar(importe, 2));
    }

    // Importe final del presupuesto: siempre con dos decimales (RF-29).
    public static void EscribirTotalFinal(IXLCell celda, decimal importe, Moneda moneda)
    {
        celda.Value = (double)importe;
        celda.Style.NumberFormat.Format = FormatoMoneda(moneda, 2);
    }

    // Cantidad: un entero se ve sin decimales; si tiene decimales, se ven todos.
    public static void EscribirCantidad(IXLCell celda, decimal cantidad)
    {
        celda.Value = (double)cantidad;
        celda.Style.NumberFormat.Format = FormatoConDecimales("#,##0", DecimalesParaMostrar(cantidad, 0));
    }

    // Porcentaje: se guarda como fracción (15 % es 0,15) para que Excel lo trate como porcentaje.
    public static void EscribirPorcentaje(IXLCell celda, decimal porcentaje)
    {
        celda.Value = (double)(porcentaje / 100m);
        celda.Style.NumberFormat.Format = FormatoConDecimales("0", PrecisionNumericaExcel.ContarDecimales(porcentaje)) + "%";
    }

    // Cotización con todos sus decimales publicados, aclarando la unidad UYU por USD.
    public static void EscribirCotizacion(IXLCell celda, decimal cotizacion, string prefijo, string sufijo)
    {
        celda.Value = (double)cotizacion;
        string formato = FormatoConDecimales("#,##0", DecimalesParaMostrar(cotizacion, 2));

        celda.Style.NumberFormat.Format = "\"" + prefijo + "\"" + formato + "\"" + sufijo + "\"";
    }

    public static void EscribirFecha(IXLCell celda, DateTime fecha)
    {
        celda.Value = fecha.Date;
        celda.Style.NumberFormat.Format = "dd/mm/yyyy";
    }

    public static void EscribirFecha(IXLCell celda, DateOnly fecha)
    {
        EscribirFecha(celda, fecha.ToDateTime(TimeOnly.MinValue));
    }

    public static void EscribirEntero(IXLCell celda, int valor)
    {
        celda.Value = valor;
        celda.Style.NumberFormat.Format = "0";
    }

    public static string FormatoMoneda(Moneda moneda, int decimales)
    {
        return "\"" + moneda.ToString() + " \"" + FormatoConDecimales("#,##0", decimales);
    }

    private static string FormatoConDecimales(string parteEntera, int decimales)
    {
        if (decimales <= 0)
        {
            return parteEntera;
        }

        return parteEntera + "." + new string('0', decimales);
    }

    // Cuántos decimales mostrar: todos los que tiene el valor, con un mínimo. Si el valor tiene más
    // cifras de las 15 que guarda Excel, se muestran solo las que Excel conserva (la planilla lo
    // avisa con una nota; ver ArmadorContenidoExcelPresupuesto).
    private static int DecimalesParaMostrar(decimal valor, int minimo)
    {
        int decimales = PrecisionNumericaExcel.ContarDecimales(valor);
        int cifras = PrecisionNumericaExcel.ContarCifrasSignificativas(valor);

        if (cifras > PrecisionNumericaExcel.CifrasSignificativasDeExcel)
        {
            decimales = decimales - (cifras - PrecisionNumericaExcel.CifrasSignificativasDeExcel);
        }

        if (decimales < minimo)
        {
            decimales = minimo;
        }

        return decimales;
    }

    // ----- Textos -----

    // S4-T12: escribe un texto guardado en el sistema (nombres, descripciones) tal cual está.
    // Hace falta por una particularidad de ClosedXML: igual que cuando se tipea en Excel, toma el
    // apóstrofo inicial como la marca de «esto es texto» y lo saca. Un concepto guardado como
    // 'Premium' saldría como Premium'. Si agregamos un apóstrofo más, se come el nuestro y el texto
    // queda igual al guardado.
    public static void EscribirTexto(IXLCell celda, string texto)
    {
        if (texto.StartsWith('\''))
        {
            celda.Value = "'" + texto;
        }
        else
        {
            celda.Value = texto;
        }
    }

    // Los mismos nombres de estado que se muestran en la aplicación (RF-02).
    public static string NombreEstado(EstadoPresupuesto estado)
    {
        switch (estado)
        {
            case EstadoPresupuesto.Borrador:
                return "Borrador";
            case EstadoPresupuesto.ParaRevisionInterna:
                return "Para revisión interna";
            case EstadoPresupuesto.EnviadoPendienteDeRespuestaDelCliente:
                return "Enviado / pendiente de respuesta del cliente";
            case EstadoPresupuesto.Aprobado:
                return "Aprobado";
            case EstadoPresupuesto.Rechazado:
                return "Rechazado";
            case EstadoPresupuesto.SolicitudDeModificacionDelCliente:
                return "Solicitud de modificación del cliente";
            case EstadoPresupuesto.Vencido:
                return "Vencido";
            case EstadoPresupuesto.Cancelado:
                return "Cancelado";
            default:
                return estado.ToString();
        }
    }

    // Las mismas abreviaturas que usa el catálogo de materiales.
    public static string NombreUnidad(UnidadMedida unidad)
    {
        switch (unidad)
        {
            case UnidadMedida.Milimetro:
                return "mm";
            case UnidadMedida.Centimetro:
                return "cm";
            case UnidadMedida.Metro:
                return "m";
            case UnidadMedida.Kilometro:
                return "km";
            case UnidadMedida.CentimetroCuadrado:
                return "cm²";
            case UnidadMedida.MetroCuadrado:
                return "m²";
            case UnidadMedida.CentimetroCubico:
                return "cm³";
            case UnidadMedida.MetroCubico:
                return "m³";
            case UnidadMedida.Mililitro:
                return "ml";
            case UnidadMedida.Litro:
                return "litro";
            case UnidadMedida.Gramo:
                return "g";
            case UnidadMedida.Kilogramo:
                return "kg";
            case UnidadMedida.Tonelada:
                return "t";
            case UnidadMedida.Unidad:
                return "unidad";
            default:
                return unidad.ToString();
        }
    }

    // ----- Terminaciones comunes de cada hoja -----

    // Lo que tienen que cumplir todas las hojas al final: todo centrado, sin cuadrícula, columnas
    // y filas con lugar suficiente y configuración de impresión horizontal.
    public static void TerminarHoja(IXLWorksheet hoja, double[] anchosMinimos, bool entraEnUnaPagina)
    {
        hoja.ShowGridLines = false;

        IXLRange? rangoUsado = hoja.RangeUsed();
        if (rangoUsado == null)
        {
            return;
        }

        // Todo el contenido centrado horizontal y verticalmente, sin excepciones.
        rangoUsado.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        rangoUsado.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        // Los textos largos se parten en varias líneas en lugar de invadir la celda de al lado.
        foreach (IXLCell celda in rangoUsado.CellsUsed())
        {
            if (celda.DataType == XLDataType.Text)
            {
                celda.Style.Alignment.WrapText = true;
            }
        }

        AjustarAnchosDeColumnas(hoja, anchosMinimos);
        AjustarAltosDeFilas(hoja);

        hoja.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        hoja.PageSetup.PaperSize = XLPaperSize.A4Paper;
        // Las hojas de largo fijo (Resumen, Margen) se imprimen en una sola página. Las tablas de
        // detalle crecen con los conceptos: se ajustan al ancho y siguen en las páginas que hagan falta.
        if (entraEnUnaPagina)
        {
            hoja.PageSetup.FitToPages(1, 1);
        }
        else
        {
            hoja.PageSetup.FitToPages(1, 0);
        }
        hoja.PageSetup.CenterHorizontally = true;
        hoja.PageSetup.Margins.Left = 0.4;
        hoja.PageSetup.Margins.Right = 0.4;
        hoja.PageSetup.Margins.Top = 0.5;
        hoja.PageSetup.Margins.Bottom = 0.5;
        hoja.PageSetup.PrintAreas.Clear();
        hoja.PageSetup.PrintAreas.Add(rangoUsado.RangeAddress.ToString());
    }

    // Cada columna toma el ancho de su contenido más largo (sin contar las celdas unidas, que
    // ocupan varias columnas), entre el mínimo de la hoja y un máximo razonable.
    private static void AjustarAnchosDeColumnas(IXLWorksheet hoja, double[] anchosMinimos)
    {
        for (int columna = 1; columna <= anchosMinimos.Length; columna++)
        {
            double ancho = anchosMinimos[columna - 1];

            foreach (IXLCell celda in hoja.Column(columna).CellsUsed())
            {
                if (celda.IsMerged())
                {
                    continue;
                }

                double necesario = EstimarAnchoDelTexto(celda) + 3;
                if (necesario > ancho)
                {
                    ancho = necesario;
                }
            }

            if (ancho > AnchoMaximoColumna)
            {
                ancho = AnchoMaximoColumna;
            }

            hoja.Column(columna).Width = ancho;
        }
    }

    // Si un texto no entra en una línea, se ajusta en varias y la fila crece lo necesario.
    // Así ningún texto queda cortado ni se superpone con la celda de al lado.
    private static void AjustarAltosDeFilas(IXLWorksheet hoja)
    {
        foreach (IXLRow fila in hoja.RowsUsed())
        {
            double altoNecesario = 0;

            foreach (IXLCell celda in fila.CellsUsed())
            {
                if (celda.DataType != XLDataType.Text)
                {
                    continue;
                }

                double anchoDisponible = hoja.Column(celda.Address.ColumnNumber).Width;
                if (celda.IsMerged())
                {
                    IXLRange rangoUnido = celda.MergedRange();
                    anchoDisponible = 0;

                    int primeraColumna = rangoUnido.FirstColumn().ColumnNumber();
                    int ultimaColumna = rangoUnido.LastColumn().ColumnNumber();

                    for (int columna = primeraColumna; columna <= ultimaColumna; columna++)
                    {
                        anchoDisponible = anchoDisponible + hoja.Column(columna).Width;
                    }

                    // Solo miramos la primera fila de un rango unido de varias filas (el título).
                    if (rangoUnido.RowCount() > 1)
                    {
                        continue;
                    }
                }

                double largo = EstimarAnchoDelTexto(celda);
                int lineas = (int)Math.Ceiling(largo / Math.Max(1, anchoDisponible - 2));
                if (lineas < 1)
                {
                    lineas = 1;
                }

                double altoPorLinea = 15 * celda.Style.Font.FontSize / TamanoFuente;
                double alto = lineas * altoPorLinea + 8;

                if (alto > altoNecesario)
                {
                    altoNecesario = alto;
                }
            }

            if (altoNecesario > fila.Height)
            {
                fila.Height = altoNecesario;
            }
        }
    }

    // Aproximamos el ancho en «caracteres» de Excel: el texto que se ve, un poco más ancho si está
    // en negrita o con letra más grande. No hace falta precisión exacta, solo que sobre lugar.
    private static double EstimarAnchoDelTexto(IXLCell celda)
    {
        string texto = celda.GetFormattedString();
        double factor = celda.Style.Font.FontSize / TamanoFuente;

        if (celda.Style.Font.Bold)
        {
            factor = factor * 1.1;
        }

        return texto.Length * factor;
    }
}
