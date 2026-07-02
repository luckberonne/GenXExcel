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

/// <summary>
/// Relación de clave foránea: la columna <see cref="FromColumn"/> de <see cref="FromTable"/>
/// referencia el Id de <see cref="ToTable"/>. Nombres de hoja/columna originales del Excel,
/// no sanitizados todavía (eso lo hace la capa de generación).
/// </summary>
public sealed record RelationDefinition(string FromTable, string FromColumn, string ToTable);

/// <summary>
/// Columna calculada detectada en una hoja: la misma fórmula (en forma relativa) se repite
/// en todas las filas de datos de <see cref="ColumnName"/>. <see cref="FormulaTemplate"/> es
/// la fórmula tal cual aparece en la primera fila de datos (p. ej. "=C2*D2"); el motor de
/// fórmulas solo necesita la columna que ocupa cada referencia, no la fila (el modelo de
/// evaluación es "misma fila" siempre, ver GenXExcel.Shared.FormulaEngine).
/// </summary>
public sealed record FormulaRule(
    string TableName,
    string ColumnName,
    string FormulaTemplate,
    IReadOnlyList<string> ReferencedColumns);

public sealed record AppDefinition(
    int SchemaVersion,
    string Name,
    IReadOnlyList<TableDefinition> Tables,
    IReadOnlyList<RelationDefinition> Relations,
    IReadOnlyList<FormulaRule> FormulaRules)
{
    public const int CurrentSchemaVersion = 1;
}
