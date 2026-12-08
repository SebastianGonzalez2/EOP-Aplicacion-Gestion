using EOP.Gestion.Core.Comun;
using EOP.Gestion.Core.DTOs.Presupuestos;
using EOP.Gestion.Core.Entidades.Presupuestos;

namespace EOP.Gestion.Core.ServiciosDominio.Presupuestos;

// S4-T10 (US-014, RF-37): prepara todos los números de la planilla Excel a partir de los datos
// guardados del presupuesto y de su confirmación económica.
//
// No es un segundo motor de cálculo: reutiliza los mismos servicios de dominio que la elaboración,
// el resumen y la confirmación (subtotales, agrupación por tipo, margen y suma por moneda). La única
// diferencia es la cotización: acá se usa siempre la que quedó guardada al confirmar, nunca la del
// día. Como la confirmación está actualizada, los conceptos guardados son los mismos que se
// confirmaron, así que los resultados coinciden con los totales confirmados.
//
// Las cuentas se hacen con ImporteExacto (sin redondeos intermedios, RF-29) y recién al final se
// pasan a decimal para el Excel.
public static class ArmadorContenidoExcelPresupuesto
{
    public const string MensajeSinConfirmacion =
        "El presupuesto no tiene datos económicos confirmados completos, así que no se puede generar el Excel.";

    public const string MensajeImportesNoCalculables =
        "No se pudieron calcular los importes del presupuesto con la cotización confirmada. Revisá los conceptos y confirmá nuevamente los datos.";

    public const string MensajePrecisionExcel =
        "Algunos importes del presupuesto tienen más cifras de las que Excel puede guardar (15 cifras significativas), así que el Excel no se generó para no mostrar valores alterados.";

    // Devuelve el contenido listo para el generador, o un mensaje de error si algo no se puede
    // exportar sin alterar los valores.
    public static (ContenidoExcelPresupuesto? Contenido, string? MensajeError) Armar(
        DatosExcelPresupuestoDto datos,
        DateTime fechaGeneracionUtc)
    {
        Presupuesto presupuesto = datos.Presupuesto;

        // El caso de uso ya lo comprueba antes, pero sin estos valores no hay nada que exportar.
        if (!presupuesto.TieneDatosConfirmados
            || !presupuesto.TotalUSDConfirmado.HasValue
            || !presupuesto.TotalUYUConfirmado.HasValue
            || !presupuesto.CotizacionConfirmada.HasValue
            || !presupuesto.FechaCotizacionConfirmada.HasValue
            || !presupuesto.FechaConfirmacion.HasValue)
        {
            return (null, MensajeSinConfirmacion);
        }

        ImporteExacto cotizacion = presupuesto.CotizacionConfirmada.Value;

        // Trabajamos sobre una copia, porque al calcular el margen se reemplaza su fila.
        var filas = new List<FilaConceptoDto>(datos.Conceptos);

        // ----- 1. Margen, con la cotización confirmada -----
        FilaConceptoDto? margen = null;
        int indiceMargen = filas.FindIndex(fila => fila.TipoId == TipoConcepto.MargenId);

        if (indiceMargen >= 0)
        {
            margen = filas[indiceMargen];

            if (!margen.PorcentajeMargen.HasValue)
            {
                return (null, MensajeImportesNoCalculables);
            }

            List<TipoBaseMargenDto> subtotalesParaMargen = AgrupadorSubtotalesPorTipo.Agrupar(filas);

            ImporteExacto? importeMargen = CalculadorMargen.CalcularExacto(
                subtotalesParaMargen,
                margen.TiposBaseMargen,
                margen.PorcentajeMargen.Value,
                cotizacion);

            if (importeMargen == null)
            {
                return (null, MensajeImportesNoCalculables);
            }

            // Igual que en CalcularMargenPresupuesto: el margen siempre se expresa en pesos.
            margen = margen with
            {
                SubtotalMargen = importeMargen,
                Moneda = Moneda.UYU
            };

            filas[indiceMargen] = margen;
        }

        // ----- 2. Subtotales originales por moneda (incluyen el margen, que está en UYU) -----
        (decimal UYU, decimal USD)? sumasPorMoneda = CalculadorTotales.SumarPorMoneda(filas);

        if (!sumasPorMoneda.HasValue)
        {
            return (null, MensajeImportesNoCalculables);
        }

        // ----- 3. Composición por tipo de concepto -----
        List<TipoBaseMargenDto> agrupados = AgrupadorSubtotalesPorTipo.Agrupar(filas);

        var subtotalesPorTipo = new List<SubtotalTipoExcel>();
        ImporteExacto baseMargen = ImporteExacto.Cero;
        ImporteExacto costoAntesDelMargen = ImporteExacto.Cero;

        foreach (TipoConceptoOpcionDto tipo in datos.TiposConcepto.OrderBy(tipo => tipo.Id))
        {
            ImporteExacto subtotalUSD = ImporteExacto.Cero;
            ImporteExacto subtotalUYU = ImporteExacto.Cero;

            if (tipo.Id == TipoConcepto.MargenId)
            {
                // El margen no está en la agrupación (nunca es parte de su propia base).
                if (margen != null && margen.SubtotalMargen != null)
                {
                    subtotalUYU = margen.SubtotalMargen;
                }
            }
            else
            {
                TipoBaseMargenDto? agrupado = agrupados.Find(resumen => resumen.TipoId == tipo.Id);

                if (agrupado != null)
                {
                    if (agrupado.FueraDeRango)
                    {
                        return (null, MensajeImportesNoCalculables);
                    }

                    subtotalUSD = agrupado.SubtotalUSD;
                    subtotalUYU = agrupado.SubtotalUYU;
                }
            }

            // El equivalente expresa todo el tipo en pesos con la cotización confirmada.
            ImporteExacto equivalenteUYU = subtotalUYU + (subtotalUSD * cotizacion);

            bool incluidoEnBase = margen != null
                && tipo.Id != TipoConcepto.MargenId
                && margen.TiposBaseMargen.Contains(tipo.Id);

            ImporteExacto aporteBase = ImporteExacto.Cero;
            if (incluidoEnBase)
            {
                aporteBase = equivalenteUYU;
                baseMargen = baseMargen + equivalenteUYU;
            }

            if (tipo.Id != TipoConcepto.MargenId)
            {
                costoAntesDelMargen = costoAntesDelMargen + equivalenteUYU;
            }

            decimal? subtotalUSDDecimal = subtotalUSD.ADecimal();
            decimal? subtotalUYUDecimal = subtotalUYU.ADecimal();
            decimal? equivalenteDecimal = equivalenteUYU.ADecimal();
            decimal? aporteDecimal = aporteBase.ADecimal();

            if (!subtotalUSDDecimal.HasValue
                || !subtotalUYUDecimal.HasValue
                || !equivalenteDecimal.HasValue
                || !aporteDecimal.HasValue)
            {
                return (null, MensajeImportesNoCalculables);
            }

            subtotalesPorTipo.Add(new SubtotalTipoExcel
            {
                TipoId = tipo.Id,
                Nombre = tipo.Nombre,
                SubtotalUSD = subtotalUSDDecimal.Value,
                SubtotalUYU = subtotalUYUDecimal.Value,
                EquivalenteUYU = equivalenteDecimal.Value,
                IncluidoEnBaseMargen = incluidoEnBase,
                AporteBaseMargenUYU = aporteDecimal.Value
            });
        }

        decimal? costoAntesDelMargenDecimal = costoAntesDelMargen.ADecimal();
        if (!costoAntesDelMargenDecimal.HasValue)
        {
            return (null, MensajeImportesNoCalculables);
        }

        // ----- 4. Datos del margen (solo si el presupuesto lo tiene) -----
        decimal? porcentajeMargen = null;
        decimal? baseMargenDecimal = null;
        decimal? importeMargenDecimal = null;

        if (margen != null)
        {
            porcentajeMargen = margen.PorcentajeMargen;
            baseMargenDecimal = baseMargen.ADecimal();
            importeMargenDecimal = margen.Subtotal;

            if (!baseMargenDecimal.HasValue || !importeMargenDecimal.HasValue)
            {
                return (null, MensajeImportesNoCalculables);
            }
        }

        // ----- 5. Filas del detalle y resumen por proveedor -----
        List<FilaExcelConcepto> filasExcel = ArmarFilas(filas);
        List<ResumenProveedorExcel>? proveedores = ArmarResumenProveedores(filas);

        if (proveedores == null)
        {
            return (null, MensajeImportesNoCalculables);
        }

        var contenido = new ContenidoExcelPresupuesto
        {
            Codigo = presupuesto.Codigo,
            NombreProyecto = presupuesto.NombreProyecto,
            NombreCliente = datos.NombreCliente,
            NombreTipoProyecto = datos.NombreTipoProyecto,
            NombreResponsable = datos.NombreResponsable,
            Estado = presupuesto.Estado,
            PlazoVigenciaDias = presupuesto.PlazoVigenciaDias,

            // Las fechas se guardan en UTC; en la planilla se muestran en hora de Uruguay.
            FechaCreacion = ZonaHorariaUruguay.ConvertirUtcALocal(presupuesto.FechaCreacion),
            FechaConfirmacion = ZonaHorariaUruguay.ConvertirUtcALocal(presupuesto.FechaConfirmacion.Value),
            FechaGeneracion = ZonaHorariaUruguay.ConvertirUtcALocal(fechaGeneracionUtc),

            // Los totales y la cotización salen de la confirmación, no se recalculan.
            TotalUSDConfirmado = presupuesto.TotalUSDConfirmado.Value,
            TotalUYUConfirmado = presupuesto.TotalUYUConfirmado.Value,
            CotizacionConfirmada = presupuesto.CotizacionConfirmada.Value,
            FechaPublicacionCotizacion = presupuesto.FechaCotizacionConfirmada.Value,

            SubtotalOriginalUSD = sumasPorMoneda.Value.USD,
            SubtotalOriginalUYU = sumasPorMoneda.Value.UYU,
            CostoAntesDelMargenUYU = costoAntesDelMargenDecimal.Value,
            TieneMargen = margen != null,
            PorcentajeMargen = porcentajeMargen,
            BaseMargenUYU = baseMargenDecimal,
            ImporteMargenUYU = importeMargenDecimal,
            Conceptos = filasExcel,
            SubtotalesPorTipo = subtotalesPorTipo,
            Proveedores = proveedores
        };

        // ----- 6. Comprobar que todo entre en Excel sin alterarse -----
        (bool sePuedeExportar, bool hayImportesRecortados) = RevisarPrecision(contenido);

        if (!sePuedeExportar)
        {
            return (null, MensajePrecisionExcel);
        }

        contenido.HayImportesConMasCifrasQueExcel = hayImportesRecortados;

        return (contenido, null);
    }

    // Arma una fila por concepto, en el mismo orden de la tabla del presupuesto. Solo se completa
    // lo que corresponde a cada tipo; el resto queda vacío.
    private static List<FilaExcelConcepto> ArmarFilas(List<FilaConceptoDto> filas)
    {
        var filasExcel = new List<FilaExcelConcepto>();
        int numero = 1;

        foreach (FilaConceptoDto fila in filas)
        {
            decimal? subtotal = fila.Subtotal;
            decimal? subtotalUSD = null;
            decimal? subtotalUYU = null;

            // Cada subtotal va solo en la columna de su moneda original, sin convertirlo.
            if (fila.Moneda == Moneda.USD)
            {
                subtotalUSD = subtotal;
            }
            else if (fila.Moneda == Moneda.UYU)
            {
                subtotalUYU = subtotal;
            }

            FilaExcelConcepto filaExcel;

            if (fila.TipoId == TipoConcepto.MaterialId)
            {
                filaExcel = new FilaExcelConcepto
                {
                    Numero = numero,
                    TipoId = fila.TipoId,
                    Tipo = fila.Tipo,
                    ConceptoDetectado = fila.ConceptoDetectado,
                    Concepto = fila.Concepto,
                    Proveedor = fila.Proveedor,
                    Cantidad = fila.Cantidad,
                    Unidad = fila.Unidad,
                    PrecioUnitario = fila.PrecioUnitario,
                    Moneda = fila.Moneda,
                    SubtotalUSD = subtotalUSD,
                    SubtotalUYU = subtotalUYU
                };
            }
            else if (fila.TipoId == TipoConcepto.MargenId)
            {
                filaExcel = new FilaExcelConcepto
                {
                    Numero = numero,
                    TipoId = fila.TipoId,
                    Tipo = fila.Tipo,
                    ConceptoDetectado = fila.ConceptoDetectado,
                    Concepto = fila.Concepto,
                    PorcentajeMargen = fila.PorcentajeMargen,
                    SubtotalUYU = subtotalUYU
                };
            }
            else
            {
                // Mano de obra, alquiler, traslado y costos indirectos: el importe registrado
                // ya es el subtotal del concepto.
                filaExcel = new FilaExcelConcepto
                {
                    Numero = numero,
                    TipoId = fila.TipoId,
                    Tipo = fila.Tipo,
                    ConceptoDetectado = fila.ConceptoDetectado,
                    Concepto = fila.Concepto,
                    PrecioUnitario = fila.PrecioUnitario,
                    Moneda = fila.Moneda,
                    SubtotalUSD = subtotalUSD,
                    SubtotalUYU = subtotalUYU
                };
            }

            filasExcel.Add(filaExcel);
            numero = numero + 1;
        }

        return filasExcel;
    }

    // Agrupa los materiales por proveedor. Cuenta los materiales distintos de cada uno y suma sus
    // subtotales por separado en cada moneda (nunca mezcla USD con UYU).
    // Devuelve null si alguna suma no entra en un decimal.
    private static List<ResumenProveedorExcel>? ArmarResumenProveedores(List<FilaConceptoDto> filas)
    {
        var nombresEnOrden = new List<string>();
        var materialesPorProveedor = new Dictionary<string, HashSet<string>>();
        var totalUSDPorProveedor = new Dictionary<string, ImporteExacto>();
        var totalUYUPorProveedor = new Dictionary<string, ImporteExacto>();

        foreach (FilaConceptoDto fila in filas)
        {
            if (fila.TipoId != TipoConcepto.MaterialId)
            {
                continue;
            }

            // El proveedor sale de la referencia elegida. Un material confirmado siempre la tiene,
            // pero si faltara lo mostramos aparte en lugar de inventar un proveedor.
            string proveedor = "Sin proveedor asignado";
            if (!string.IsNullOrWhiteSpace(fila.Proveedor))
            {
                proveedor = fila.Proveedor;
            }

            if (!materialesPorProveedor.ContainsKey(proveedor))
            {
                nombresEnOrden.Add(proveedor);
                materialesPorProveedor[proveedor] = new HashSet<string>();
                totalUSDPorProveedor[proveedor] = ImporteExacto.Cero;
                totalUYUPorProveedor[proveedor] = ImporteExacto.Cero;
            }

            // Dos filas con el mismo material del mismo proveedor cuentan como un solo material.
            string claveMaterial = "concepto:" + fila.Concepto;
            if (fila.MaterialId.HasValue)
            {
                claveMaterial = "material:" + fila.MaterialId.Value;
            }

            materialesPorProveedor[proveedor].Add(claveMaterial);

            ImporteExacto? subtotal = fila.SubtotalExacto;
            if (subtotal == null)
            {
                continue;
            }

            if (fila.Moneda == Moneda.USD)
            {
                totalUSDPorProveedor[proveedor] = totalUSDPorProveedor[proveedor] + subtotal;
            }
            else if (fila.Moneda == Moneda.UYU)
            {
                totalUYUPorProveedor[proveedor] = totalUYUPorProveedor[proveedor] + subtotal;
            }
        }

        nombresEnOrden.Sort(StringComparer.CurrentCultureIgnoreCase);

        var resumen = new List<ResumenProveedorExcel>();

        foreach (string proveedor in nombresEnOrden)
        {
            decimal? totalUSD = totalUSDPorProveedor[proveedor].ADecimal();
            decimal? totalUYU = totalUYUPorProveedor[proveedor].ADecimal();

            if (!totalUSD.HasValue || !totalUYU.HasValue)
            {
                return null;
            }

            resumen.Add(new ResumenProveedorExcel
            {
                Proveedor = proveedor,
                CantidadMaterialesDistintos = materialesPorProveedor[proveedor].Count,
                TotalUSD = totalUSD.Value,
                TotalUYU = totalUYU.Value
            });
        }

        return resumen;
    }

    // Revisa todos los números que van a la planilla.
    // - Los datos ingresados o conservados (cantidades, precios, porcentajes, cotización y totales
    //   confirmados) tienen que entrar enteros: si Excel los redondeara, la planilla mostraría
    //   otro valor y no se genera.
    // - Los importes calculados tienen que entrar al menos hasta el centésimo. Si además tienen
    //   más cifras, Excel guarda las primeras 15 y la planilla lo aclara con una nota.
    private static (bool SePuedeExportar, bool HayImportesRecortados) RevisarPrecision(
        ContenidoExcelPresupuesto contenido)
    {
        var valoresExactos = new List<decimal>
        {
            contenido.TotalUSDConfirmado,
            contenido.TotalUYUConfirmado,
            contenido.CotizacionConfirmada
        };

        var importesCalculados = new List<decimal>
        {
            contenido.SubtotalOriginalUSD,
            contenido.SubtotalOriginalUYU,
            contenido.CostoAntesDelMargenUYU
        };

        if (contenido.PorcentajeMargen.HasValue)
        {
            valoresExactos.Add(contenido.PorcentajeMargen.Value);
        }

        if (contenido.BaseMargenUYU.HasValue)
        {
            importesCalculados.Add(contenido.BaseMargenUYU.Value);
        }

        if (contenido.ImporteMargenUYU.HasValue)
        {
            importesCalculados.Add(contenido.ImporteMargenUYU.Value);
        }

        foreach (FilaExcelConcepto fila in contenido.Conceptos)
        {
            AgregarSiTieneValor(valoresExactos, fila.Cantidad);
            AgregarSiTieneValor(valoresExactos, fila.PrecioUnitario);
            AgregarSiTieneValor(valoresExactos, fila.PorcentajeMargen);
            AgregarSiTieneValor(importesCalculados, fila.SubtotalUSD);
            AgregarSiTieneValor(importesCalculados, fila.SubtotalUYU);
        }

        foreach (SubtotalTipoExcel tipo in contenido.SubtotalesPorTipo)
        {
            importesCalculados.Add(tipo.SubtotalUSD);
            importesCalculados.Add(tipo.SubtotalUYU);
            importesCalculados.Add(tipo.EquivalenteUYU);
            importesCalculados.Add(tipo.AporteBaseMargenUYU);
        }

        foreach (ResumenProveedorExcel proveedor in contenido.Proveedores)
        {
            importesCalculados.Add(proveedor.TotalUSD);
            importesCalculados.Add(proveedor.TotalUYU);
        }

        foreach (decimal valor in valoresExactos)
        {
            if (!PrecisionNumericaExcel.EntraExacto(valor))
            {
                return (false, false);
            }
        }

        bool hayImportesRecortados = false;

        foreach (decimal importe in importesCalculados)
        {
            if (!PrecisionNumericaExcel.EntraHastaElCentesimo(importe))
            {
                return (false, false);
            }

            if (!PrecisionNumericaExcel.EntraExacto(importe))
            {
                hayImportesRecortados = true;
            }
        }

        return (true, hayImportesRecortados);
    }

    private static void AgregarSiTieneValor(List<decimal> valores, decimal? valor)
    {
        if (valor.HasValue)
        {
            valores.Add(valor.Value);
        }
    }
}
