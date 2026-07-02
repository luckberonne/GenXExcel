using GenXExcel.Shared.Definition;
using Xunit;

namespace GenXExcel.Studio.Import.Tests;

public class ColumnTypeInferrerTests
{
    [Fact]
    public void Infer_AllText_YieldsTextColumn()
    {
        var sheet = SingleColumnSheet("Nombre", numberFormat: null, "Ana", "Beto", "Cami");

        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal(ColumnType.Text, table.Columns[0].Type);
    }

    [Fact]
    public void Infer_AllNumbersNoFormat_YieldsNumberColumn()
    {
        var sheet = SingleColumnSheet("Cantidad", numberFormat: null, 1.0, 2.0, 3.0);

        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal(ColumnType.Number, table.Columns[0].Type);
    }

    [Fact]
    public void Infer_NumbersWithPercentFormat_YieldsPercentageColumn()
    {
        var sheet = SingleColumnSheet("Descuento", numberFormat: "0.00%", 0.1, 0.2);

        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal(ColumnType.Percentage, table.Columns[0].Type);
    }

    [Fact]
    public void Infer_NumbersWithCurrencyFormat_YieldsCurrencyColumn()
    {
        var sheet = SingleColumnSheet("Precio", numberFormat: "$#,##0.00", 10.5, 20.0);

        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal(ColumnType.Currency, table.Columns[0].Type);
    }

    [Fact]
    public void Infer_AllBooleans_YieldsBooleanColumn()
    {
        var sheet = SingleColumnSheet("Activo", numberFormat: null, true, false, true);

        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal(ColumnType.Boolean, table.Columns[0].Type);
    }

    [Fact]
    public void Infer_AllDates_YieldsDateColumn()
    {
        var sheet = SingleColumnSheet("FechaAlta", numberFormat: null,
            new DateTime(2026, 1, 1), new DateTime(2026, 2, 1));

        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal(ColumnType.Date, table.Columns[0].Type);
    }

    [Fact]
    public void Infer_MostlyNumberWithFewOutliers_StillYieldsNumberColumn()
    {
        // 9 de 10 valores no vacíos son número (90% exacto, cumple el umbral).
        object?[] values = [1.0, 2.0, 3.0, 4.0, 5.0, 6.0, 7.0, 8.0, 9.0, "n/a"];
        var sheet = SingleColumnSheet("Cantidad", numberFormat: null, values);

        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal(ColumnType.Number, table.Columns[0].Type);
    }

    [Fact]
    public void Infer_EvenlyMixedTypes_FallsBackToText()
    {
        object?[] values = [1.0, "texto", 2.0, "otro texto"];
        var sheet = SingleColumnSheet("Columna", numberFormat: null, values);

        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal(ColumnType.Text, table.Columns[0].Type);
    }

    [Fact]
    public void Infer_AllValuesEmpty_FallsBackToText()
    {
        var sheet = SingleColumnSheet("Columna", numberFormat: null, null, null);

        var table = ColumnTypeInferrer.Infer(sheet);

        Assert.Equal(ColumnType.Text, table.Columns[0].Type);
    }

    private static ImportedSheet SingleColumnSheet(string header, string? numberFormat, params object?[] values)
    {
        var rows = values.Select(v => (IReadOnlyList<object?>)new List<object?> { v }).ToList();
        var formulas = values.Select(_ => (IReadOnlyList<string?>)new List<string?> { null }).ToList();
        return new ImportedSheet("Hoja1", [header], rows, [numberFormat], formulas);
    }
}
