using ClosedXML.Excel;

namespace GeneratedApp.Infrastructure;

/// <summary>Exporta cualquier lista de entidades generadas a un .xlsx, una fila por
/// registro. Genérico por reflection (no templado): todas las tablas comparten Id/Deleted,
/// que no interesan en el export, así que se excluyen siempre por nombre.</summary>
public static class ExcelExportService
{
    public static void Export(string filePath, string sheetName, IReadOnlyList<object> items)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SanitizeSheetName(sheetName));

        if (items.Count == 0)
        {
            workbook.SaveAs(filePath);
            return;
        }

        var properties = items[0].GetType().GetProperties()
            .Where(p => p.Name is not ("Id" or "Deleted"))
            .ToList();

        for (var col = 0; col < properties.Count; col++)
            sheet.Cell(1, col + 1).Value = properties[col].Name;

        for (var row = 0; row < items.Count; row++)
        {
            for (var col = 0; col < properties.Count; col++)
                SetCellValue(sheet.Cell(row + 2, col + 1), properties[col].GetValue(items[row]));
        }

        sheet.Columns().AdjustToContents();
        workbook.SaveAs(filePath);
    }

    private static void SetCellValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null: break;
            case double d: cell.Value = d; break;
            case bool b: cell.Value = b; break;
            case DateTime dt: cell.Value = dt; break;
            case string s: cell.Value = s; break;
            default: cell.Value = value.ToString(); break;
        }
    }

    // Excel no acepta nombres de hoja de más de 31 caracteres.
    private static string SanitizeSheetName(string name) => name.Length > 31 ? name[..31] : name;
}
