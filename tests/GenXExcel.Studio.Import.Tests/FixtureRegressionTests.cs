using GenXExcel.Shared.Definition;
using Xunit;

namespace GenXExcel.Studio.Import.Tests;

/// <summary>
/// Regresión contra los .xlsx reales en /fixtures (no generados en memoria): si el
/// reader o el inferidor de tipos cambian de comportamiento, esto se rompe acá antes
/// de llegar a un Excel de un configurador real.
/// </summary>
public class FixtureRegressionTests
{
    private static readonly string FixturesDir = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..", "fixtures"));

    [Fact]
    public void Clientes_InfersExpectedColumnTypes()
    {
        var sheet = ExcelSheetReader.ReadFirstVisibleSheet(Path.Combine(FixturesDir, "Clientes.xlsx"));
        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal("Clientes", table.Name);
        Assert.Equal(3, sheet.Rows.Count);
        AssertColumn(table, "Nombre", ColumnType.Text);
        AssertColumn(table, "Email", ColumnType.Text);
        AssertColumn(table, "SaldoPendiente", ColumnType.Currency);
        AssertColumn(table, "Activo", ColumnType.Boolean);
        AssertColumn(table, "FechaAlta", ColumnType.Date);
    }

    [Fact]
    public void Inventario_InfersExpectedColumnTypes()
    {
        var sheet = ExcelSheetReader.ReadFirstVisibleSheet(Path.Combine(FixturesDir, "Inventario.xlsx"));
        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal("Inventario", table.Name);
        Assert.Equal(3, sheet.Rows.Count);
        AssertColumn(table, "Producto", ColumnType.Text);
        AssertColumn(table, "Categoria", ColumnType.Text);
        AssertColumn(table, "Cantidad", ColumnType.Number);
        AssertColumn(table, "PrecioUnitario", ColumnType.Currency);
    }

    [Fact]
    public void ClientesPedidos_DetectsRelationAcrossBothSheets()
    {
        var sheets = ExcelSheetReader.ReadAllVisibleSheets(Path.Combine(FixturesDir, "ClientesPedidos.xlsx"));
        var tables = sheets.Select(ColumnTypeInferrer.Infer).ToList();

        Assert.Equal(2, tables.Count);
        AssertColumn(tables[0], "SaldoPendiente", ColumnType.Currency);
        AssertColumn(tables[1], "ClienteId", ColumnType.Number);

        var relations = RelationDetector.Detect(tables);
        var relation = Assert.Single(relations);
        Assert.Equal("Pedidos", relation.FromTable);
        Assert.Equal("ClienteId", relation.FromColumn);
        Assert.Equal("Clientes", relation.ToTable);
    }

    private static void AssertColumn(TableDefinition table, string name, ColumnType expected)
    {
        var column = Assert.Single(table.Columns, c => c.Name == name);
        Assert.Equal(expected, column.Type);
    }
}
