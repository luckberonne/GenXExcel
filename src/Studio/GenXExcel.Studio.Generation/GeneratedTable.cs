using GenXExcel.Shared.Definition;

namespace GenXExcel.Studio.Generation;

public sealed record GeneratedColumn(
    string PropertyName,
    string ColumnName,
    string ClrType,
    string SqliteType);

public sealed record GeneratedTable(
    string ClassName,
    string TableName,
    IReadOnlyList<GeneratedColumn> Columns)
{
    public static GeneratedTable FromTableDefinition(TableDefinition table)
    {
        var columns = table.Columns
            .Select(c => new GeneratedColumn(
                Identifiers.ToPascalCaseIdentifier(c.Name),
                Identifiers.ToSqlIdentifier(c.Name),
                ClrTypeFor(c.Type),
                SqliteTypeFor(c.Type)))
            .ToList();

        ThrowIfDuplicates(columns.Select(c => c.PropertyName), table.Name, "propiedad C#");
        ThrowIfDuplicates(columns.Select(c => c.ColumnName), table.Name, "columna SQL");

        return new GeneratedTable(
            Identifiers.ToPascalCaseIdentifier(table.Name),
            Identifiers.ToSqlIdentifier(table.Name),
            columns);
    }

    private static void ThrowIfDuplicates(IEnumerable<string> names, string tableName, string kind)
    {
        var duplicate = names.GroupBy(n => n).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
            throw new InvalidOperationException(
                $"La hoja '{tableName}' tiene dos columnas que generan el mismo nombre de {kind} " +
                $"('{duplicate.Key}'). Renombrá una de las columnas en el Excel para que no colisionen.");
    }

    private static string ClrTypeFor(ColumnType type) => type switch
    {
        ColumnType.Text => "string",
        ColumnType.Number => "double",
        ColumnType.Date => "DateTime",
        ColumnType.Boolean => "bool",
        // ponytail: moneda/porcentaje como double en v1, sin tipo decimal dedicado.
        // Subir a decimal/value object cuando la precisión de dinero importe de verdad.
        ColumnType.Currency => "double",
        ColumnType.Percentage => "double",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Tipo de columna desconocido."),
    };

    private static string SqliteTypeFor(ColumnType type) => type switch
    {
        ColumnType.Text => "TEXT",
        ColumnType.Number => "REAL",
        ColumnType.Date => "TEXT",
        ColumnType.Boolean => "INTEGER",
        ColumnType.Currency => "REAL",
        ColumnType.Percentage => "REAL",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Tipo de columna desconocido."),
    };
}
