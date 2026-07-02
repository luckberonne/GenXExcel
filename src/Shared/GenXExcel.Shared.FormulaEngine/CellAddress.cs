using System.Text.RegularExpressions;

namespace GenXExcel.Shared.FormulaEngine;

/// <summary>Dirección de celda tipo "B2" descompuesta en columna (1-based, A=1) y fila.</summary>
public readonly record struct CellAddress(int Column, int Row)
{
    private static readonly Regex Pattern = new(@"^\$?(?<col>[A-Za-z]+)\$?(?<row>\d+)$", RegexOptions.Compiled);

    public static CellAddress Parse(string reference)
    {
        var match = Pattern.Match(reference);
        if (!match.Success)
            throw new UnsupportedFormulaException($"Referencia de celda no reconocida: '{reference}'.");

        return new CellAddress(ColumnLetterToIndex(match.Groups["col"].Value), int.Parse(match.Groups["row"].Value));
    }

    public static string ToReference(int column, int row) => $"{IndexToColumnLetter(column)}{row}";

    private static int ColumnLetterToIndex(string letters)
    {
        var index = 0;
        foreach (var c in letters.ToUpperInvariant())
            index = index * 26 + (c - 'A' + 1);
        return index;
    }

    private static string IndexToColumnLetter(int index)
    {
        var letters = "";
        while (index > 0)
        {
            var remainder = (index - 1) % 26;
            letters = (char)('A' + remainder) + letters;
            index = (index - 1) / 26;
        }
        return letters;
    }
}
