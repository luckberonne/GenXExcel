using GenXExcel.Shared.Definition;

namespace GenXExcel.Studio.Generation;

public sealed record GeneratedColumn(
    string PropertyName,
    string ColumnName,
    string ClrType,
    string SqliteType,
    string? ReferencedClassName = null,
    string? ReferencedTableName = null,
    string? ReferencedDisplayProperty = null)
{
    public bool IsForeignKey => ReferencedTableName is not null;
}

/// <summary>Otra tabla que tiene una FK apuntando a esta (para el guard de borrado).</summary>
public sealed record GeneratedRelation(string FromClassName, string FromTableName, string FromColumnName);

public sealed record GeneratedTable(
    string ClassName,
    string TableName,
    IReadOnlyList<GeneratedColumn> Columns,
    IReadOnlyList<GeneratedRelation> IncomingRelations)
{
    /// <summary>Columna que se muestra en los dropdowns de RelationSelect de otras tablas.</summary>
    public string DisplayProperty => Columns.FirstOrDefault(c => c.ClrType == "string")?.PropertyName ?? "Id";

    public static IReadOnlyList<GeneratedTable> FromAppDefinition(
        IReadOnlyList<TableDefinition> tables, IReadOnlyList<RelationDefinition> relations)
    {
        var sanitized = tables.ToDictionary(
            t => t.Name,
            t => (ClassName: Identifiers.ToPascalCaseIdentifier(t.Name), TableName: Identifiers.ToSqlIdentifier(t.Name)));

        var displayPropertyByTable = tables.ToDictionary(
            t => t.Name,
            t => t.Columns.FirstOrDefault(c => c.Type == ColumnType.Text) is { } displayColumn
                ? Identifiers.ToPascalCaseIdentifier(displayColumn.Name)
                : "Id");

        var result = new List<GeneratedTable>();

        foreach (var table in tables)
        {
            var columns = table.Columns.Select(col => BuildColumn(table, col, relations, sanitized, displayPropertyByTable)).ToList();

            ThrowIfDuplicates(columns.Select(c => c.PropertyName), table.Name, "propiedad C#");
            ThrowIfDuplicates(columns.Select(c => c.ColumnName), table.Name, "columna SQL");

            var incoming = relations
                .Where(r => r.ToTable == table.Name)
                .Select(r => new GeneratedRelation(
                    sanitized[r.FromTable].ClassName,
                    sanitized[r.FromTable].TableName,
                    Identifiers.ToSqlIdentifier(r.FromColumn)))
                .ToList();

            var (className, tableName) = sanitized[table.Name];
            result.Add(new GeneratedTable(className, tableName, columns, incoming));
        }

        return result;
    }

    private static GeneratedColumn BuildColumn(
        TableDefinition table,
        ColumnDefinition col,
        IReadOnlyList<RelationDefinition> relations,
        Dictionary<string, (string ClassName, string TableName)> sanitized,
        Dictionary<string, string> displayPropertyByTable)
    {
        var propertyName = Identifiers.ToPascalCaseIdentifier(col.Name);
        var columnName = Identifiers.ToSqlIdentifier(col.Name);
        var clrType = ClrTypeFor(col.Type);
        var sqliteType = SqliteTypeFor(col.Type);

        var relation = relations.FirstOrDefault(r => r.FromTable == table.Name && r.FromColumn == col.Name);
        if (relation is null || !sanitized.TryGetValue(relation.ToTable, out var target))
            return new GeneratedColumn(propertyName, columnName, clrType, sqliteType);

        return new GeneratedColumn(
            propertyName, columnName, clrType, sqliteType,
            target.ClassName, target.TableName, displayPropertyByTable[relation.ToTable]);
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
