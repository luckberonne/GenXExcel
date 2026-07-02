using System.Text.RegularExpressions;
using GenXExcel.Shared.Definition;

namespace GenXExcel.Studio.Import;

/// <summary>
/// Propone relaciones entre hojas por nombre de columna (ClienteId / IdCliente -> hoja
/// "Cliente"/"Clientes"). Son solo propuestas: el wizard exige confirmación manual antes
/// de generar (una columna que "parece" FK puede no serlo).
/// </summary>
public static class RelationDetector
{
    public static IReadOnlyList<RelationDefinition> Detect(IReadOnlyList<TableDefinition> tables)
    {
        var relations = new List<RelationDefinition>();

        foreach (var table in tables)
        {
            foreach (var column in table.Columns)
            {
                var candidateName = ExtractReferencedName(column.Name);
                if (candidateName is null) continue;

                var match = tables.FirstOrDefault(t => t != table && NamesMatch(t.Name, candidateName));
                if (match is not null)
                    relations.Add(new RelationDefinition(table.Name, column.Name, match.Name));
            }
        }

        return relations;
    }

    private static string? ExtractReferencedName(string columnName)
    {
        var suffixMatch = Regex.Match(columnName, @"^(?<name>.+?)[_\s]?[Ii][Dd]$");
        if (suffixMatch.Success)
            return suffixMatch.Groups["name"].Value;

        var prefixMatch = Regex.Match(columnName, @"^[Ii][Dd][_\s]?(?<name>.+)$");
        if (prefixMatch.Success)
            return prefixMatch.Groups["name"].Value;

        return null;
    }

    // ponytail: heurística de singular/plural con 's'/'es', no una librería de
    // pluralización real. Sube de nivel si aparecen plurales irregulares en fixtures reales.
    private static bool NamesMatch(string tableName, string candidate)
    {
        var a = Normalize(tableName);
        var b = Normalize(candidate);
        return a == b || a == b + "s" || a == b + "es" || b == a + "s" || b == a + "es";
    }

    private static string Normalize(string name) =>
        name.Replace(" ", "").Replace("_", "").ToLowerInvariant();
}
