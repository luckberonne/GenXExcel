using ClosedXML.Excel;

namespace GenXExcel.Studio.Import;

public sealed record ImportedSheet(
    string Name,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<object?>> Rows,
    IReadOnlyList<string?> ColumnNumberFormats,
    IReadOnlyList<IReadOnlyList<string?>> Formulas);

public static class ExcelSheetReader
{
    public static ImportedSheet ReadFirstVisibleSheet(string filePath)
    {
        using var workbook = new XLWorkbook(filePath);
        var sheet = workbook.Worksheets.FirstOrDefault(IsCandidateSheet)
            ?? throw new InvalidOperationException("El archivo no tiene ninguna hoja visible para importar.");

        return ReadSheet(sheet);
    }

    public static IReadOnlyList<ImportedSheet> ReadAllVisibleSheets(string filePath)
    {
        using var workbook = new XLWorkbook(filePath);
        var sheets = workbook.Worksheets.Where(IsCandidateSheet).Select(ReadSheet).ToList();

        if (sheets.Count == 0)
            throw new InvalidOperationException("El archivo no tiene ninguna hoja visible para importar.");

        return sheets;
    }

    private static bool IsCandidateSheet(IXLWorksheet sheet) =>
        sheet.Visibility == XLWorksheetVisibility.Visible && !sheet.Name.StartsWith('_');

    private static ImportedSheet ReadSheet(IXLWorksheet sheet)
    {
        var usedRange = sheet.RangeUsed();
        if (usedRange is null)
            return new ImportedSheet(sheet.Name, [], [], [], []);

        var rows = usedRange.RowsUsed().ToList();
        var headers = rows[0].Cells()
            .Select(cell => cell.GetString().Trim())
            .ToList();

        var dataRowCells = rows.Skip(1)
            .Select(row => headers.Select((_, i) => row.Cell(i + 1)).ToList())
            .ToList();

        var dataRows = dataRowCells
            .Select(cells => (IReadOnlyList<object?>)cells.Select(ReadCellValue).ToList())
            .ToList();

        // ponytail: one format hint per column (first numeric cell found), not per-cell voting.
        // Good enough while a column's format is consistent top-to-bottom; revisit if real
        // fixtures show mixed currency/percentage/plain-number formatting within one column.
        var columnNumberFormats = headers
            .Select((_, columnIndex) => dataRowCells
                .Select(cells => cells[columnIndex])
                .FirstOrDefault(cell => cell.Value.IsNumber)
                ?.Style.NumberFormat.Format)
            .ToList();

        var formulas = dataRowCells
            .Select(cells => (IReadOnlyList<string?>)cells
                .Select(cell => cell.HasFormula ? cell.FormulaA1 : null)
                .ToList())
            .ToList();

        return new ImportedSheet(sheet.Name, headers, dataRows, columnNumberFormats, formulas);
    }

    private static object? ReadCellValue(IXLCell cell)
    {
        var value = cell.Value;
        if (value.IsBlank) return null;
        if (value.IsBoolean) return value.GetBoolean();
        if (value.IsDateTime) return value.GetDateTime();
        if (value.IsNumber) return value.GetNumber();
        if (value.IsText) return value.GetText();
        return cell.GetString();
    }
}
