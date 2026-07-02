namespace GenXExcel.Shared.Definition;

public enum ColumnType
{
    Text,
    Number,
    Date,
    Boolean,
    Currency,
    Percentage
}

public sealed record ColumnDefinition(string Name, ColumnType Type);

public sealed record TableDefinition(string Name, IReadOnlyList<ColumnDefinition> Columns);

public sealed record AppDefinition(
    int SchemaVersion,
    string Name,
    IReadOnlyList<TableDefinition> Tables)
{
    public const int CurrentSchemaVersion = 1;
}
