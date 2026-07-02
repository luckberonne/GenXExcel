using GenXExcel.Shared.Definition;
using Xunit;

namespace GenXExcel.Studio.Import.Tests;

public class RelationDetectorTests
{
    [Fact]
    public void Detect_SuffixIdColumn_MatchesPluralTableName()
    {
        var tables = new List<TableDefinition>
        {
            new("Clientes", [new("Nombre", ColumnType.Text)]),
            new("Pedidos", [new("ClienteId", ColumnType.Number), new("Total", ColumnType.Currency)]),
        };

        var relations = RelationDetector.Detect(tables);

        var relation = Assert.Single(relations);
        Assert.Equal("Pedidos", relation.FromTable);
        Assert.Equal("ClienteId", relation.FromColumn);
        Assert.Equal("Clientes", relation.ToTable);
    }

    [Fact]
    public void Detect_PrefixIdColumn_AlsoMatches()
    {
        var tables = new List<TableDefinition>
        {
            new("Cliente", [new("Nombre", ColumnType.Text)]),
            new("Pedido", [new("IdCliente", ColumnType.Number)]),
        };

        var relations = RelationDetector.Detect(tables);

        var relation = Assert.Single(relations);
        Assert.Equal("Pedido", relation.FromTable);
        Assert.Equal("IdCliente", relation.FromColumn);
        Assert.Equal("Cliente", relation.ToTable);
    }

    [Fact]
    public void Detect_IdColumnWithoutMatchingTable_IsIgnored()
    {
        var tables = new List<TableDefinition>
        {
            new("Pedidos", [new("ProductoId", ColumnType.Number)]),
        };

        var relations = RelationDetector.Detect(tables);

        Assert.Empty(relations);
    }

    [Fact]
    public void Detect_PlainIdColumn_DoesNotSelfReference()
    {
        var tables = new List<TableDefinition>
        {
            new("Clientes", [new("Id", ColumnType.Number), new("Nombre", ColumnType.Text)]),
        };

        var relations = RelationDetector.Detect(tables);

        Assert.Empty(relations);
    }

    [Fact]
    public void Detect_MultipleTables_FindsAllRelations()
    {
        var tables = new List<TableDefinition>
        {
            new("Clientes", [new("Nombre", ColumnType.Text)]),
            new("Productos", [new("Nombre", ColumnType.Text)]),
            new("Pedidos",
            [
                new("ClienteId", ColumnType.Number),
                new("ProductoId", ColumnType.Number),
                new("Cantidad", ColumnType.Number),
            ]),
        };

        var relations = RelationDetector.Detect(tables);

        Assert.Equal(2, relations.Count);
        Assert.Contains(relations, r => r is { FromColumn: "ClienteId", ToTable: "Clientes" });
        Assert.Contains(relations, r => r is { FromColumn: "ProductoId", ToTable: "Productos" });
    }
}
