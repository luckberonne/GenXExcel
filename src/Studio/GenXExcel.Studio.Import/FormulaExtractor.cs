using System.Text.RegularExpressions;
using GenXExcel.Shared.Definition;
using GenXExcel.Shared.FormulaEngine;

namespace GenXExcel.Studio.Import;

/// <summary>
/// Detecta columnas calculadas: la misma fórmula (misma "forma" ignorando el número de
/// fila) repetida en todas las filas de datos de una columna. Solo produce una
/// <see cref="FormulaRule"/> cuando la fórmula únicamente referencia columnas de su
/// propia fila -- cualquier otro caso (fórmula parcial, referencia a otra fila, sintaxis
/// no reconocida) se descarta en silencio acá: no es un error, es "esta columna no es
/// una fórmula que sepamos manejar", y el configurador la ve como dato importado normal.
/// </summary>
public static class FormulaExtractor
{
    private const int TemplateRow = 2; // fila 1 = headers, primera fila de datos = 2

    public static IReadOnlyList<FormulaRule> Extract(ImportedSheet sheet)
    {
        var rules = new List<FormulaRule>();

        for (var columnIndex = 0; columnIndex < sheet.Headers.Count; columnIndex++)
        {
            var columnFormulas = sheet.Formulas.Select(row => row[columnIndex]).ToList();
            if (columnFormulas.Count == 0 || columnFormulas.Any(string.IsNullOrEmpty))
                continue;

            if (!HaveSameShape(columnFormulas!))
                continue;

            var rule = TryBuildRule(sheet, columnIndex, columnFormulas[0]!);
            if (rule is not null)
                rules.Add(rule);
        }

        return rules;
    }

    private static bool HaveSameShape(IReadOnlyList<string> formulas) =>
        formulas.Select(StripRowNumbers).Distinct().Count() == 1;

    private static string StripRowNumbers(string formula) =>
        Regex.Replace(formula, @"(?<=[A-Za-z])\d+", "");

    private static FormulaRule? TryBuildRule(ImportedSheet sheet, int columnIndex, string templateFormula)
    {
        var normalized = templateFormula.StartsWith('=') ? templateFormula : "=" + templateFormula;

        IReadOnlyList<string> cellRefs;
        try
        {
            cellRefs = FormulaReferences.ExtractCellReferences(normalized);
        }
        catch
        {
            return null;
        }

        var referencedColumns = new List<string>();
        foreach (var cellRef in cellRefs)
        {
            CellAddress address;
            try
            {
                address = CellAddress.Parse(cellRef);
            }
            catch (UnsupportedFormulaException)
            {
                return null;
            }

            if (address.Row != TemplateRow) return null;
            if (address.Column < 1 || address.Column > sheet.Headers.Count) return null;

            referencedColumns.Add(sheet.Headers[address.Column - 1]);
        }

        if (referencedColumns.Count == 0)
            return null;

        return new FormulaRule(sheet.Name, sheet.Headers[columnIndex], normalized, referencedColumns.Distinct().ToList());
    }
}
