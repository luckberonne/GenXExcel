using Irony.Parsing;
using XLParser;

namespace GenXExcel.Shared.FormulaEngine;

/// <summary>Recorre el árbol de una fórmula sin evaluarla, solo para listar qué celdas
/// referencia (usado por el formula-extractor para detectar dependencias por columna).</summary>
public static class FormulaReferences
{
    public static IReadOnlyList<string> ExtractCellReferences(string formula)
    {
        var tree = ExcelFormulaParser.Parse(formula);
        var refs = new List<string>();
        if (tree is not null) Walk(tree, refs);
        return refs;
    }

    private static void Walk(ParseTreeNode node, List<string> refs)
    {
        if (node.Term.Name == "CellToken")
        {
            refs.Add(node.FindTokenAndGetText());
            return;
        }

        foreach (var child in node.ChildNodes)
            Walk(child, refs);
    }
}
