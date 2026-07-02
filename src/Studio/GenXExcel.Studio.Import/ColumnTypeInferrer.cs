using GenXExcel.Shared.Definition;

namespace GenXExcel.Studio.Import;

public static class ColumnTypeInferrer
{
    private const int MaxSampleRows = 500;
    private const double DominantTypeThreshold = 0.9;

    public static TableDefinition Infer(ImportedSheet sheet)
    {
        var sample = sheet.Rows.Take(MaxSampleRows).ToList();

        var columns = sheet.Headers
            .Select((header, columnIndex) => new ColumnDefinition(
                header,
                InferColumnType(sample, columnIndex, sheet.ColumnNumberFormats[columnIndex])))
            .ToList();

        return new TableDefinition(sheet.Name, columns);
    }

    private static ColumnType InferColumnType(
        IReadOnlyList<IReadOnlyList<object?>> sample, int columnIndex, string? numberFormat)
    {
        var values = sample
            .Select(row => row[columnIndex])
            .Where(value => value is not null)
            .ToList();

        // columna vacía en la muestra: no hay evidencia, no se adivina en silencio.
        if (values.Count == 0) return ColumnType.Text;

        var counts = new Dictionary<ColumnType, int>();
        foreach (var value in values)
        {
            var type = ClassifyValue(value!, numberFormat);
            counts[type] = counts.GetValueOrDefault(type) + 1;
        }

        var dominant = counts.MaxBy(kvp => kvp.Value);
        var ratio = (double)dominant.Value / values.Count;

        return ratio >= DominantTypeThreshold ? dominant.Key : ColumnType.Text;
    }

    private static ColumnType ClassifyValue(object value, string? numberFormat) => value switch
    {
        bool => ColumnType.Boolean,
        DateTime => ColumnType.Date,
        double => ClassifyNumericFormat(numberFormat),
        _ => ColumnType.Text,
    };

    // ponytail: heurística de moneda/porcentaje por símbolo/'%' en el formato de la celda,
    // sin tabla de códigos de moneda por locale. Subir de nivel si aparecen formatos
    // reales fuera de '$'/'€'/'£'/'%' en los fixtures.
    private static ColumnType ClassifyNumericFormat(string? numberFormat)
    {
        if (string.IsNullOrEmpty(numberFormat)) return ColumnType.Number;
        if (numberFormat.Contains('%')) return ColumnType.Percentage;
        if (numberFormat.IndexOfAny(['$', '€', '£']) >= 0) return ColumnType.Currency;
        return ColumnType.Number;
    }
}
