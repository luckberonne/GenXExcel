using ClosedXML.Excel;
using Xunit;

namespace GenXExcel.Studio.Import.Tests;

public class FormulaExtractorTests : IDisposable
{
    private readonly string _tempFile = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.xlsx");

    [Fact]
    public void Extract_ColumnaCalculada_ProduceRegla()
    {
        using (var wb = new XLWorkbook())
        {
            var sheet = wb.Worksheets.Add("Pedidos");
            sheet.Cell(1, 1).Value = "Cantidad";
            sheet.Cell(1, 2).Value = "PrecioUnitario";
            sheet.Cell(1, 3).Value = "Total";

            sheet.Cell(2, 1).Value = 5;
            sheet.Cell(2, 2).Value = 10.0;
            sheet.Cell(2, 3).FormulaA1 = "=A2*B2";

            sheet.Cell(3, 1).Value = 2;
            sheet.Cell(3, 2).Value = 3.0;
            sheet.Cell(3, 3).FormulaA1 = "=A3*B3";

            wb.SaveAs(_tempFile);
        }

        var sheetData = ExcelSheetReader.ReadFirstVisibleSheet(_tempFile);
        var rules = FormulaExtractor.Extract(sheetData);

        var rule = Assert.Single(rules);
        Assert.Equal("Pedidos", rule.TableName);
        Assert.Equal("Total", rule.ColumnName);
        Assert.Equal("=A2*B2", rule.FormulaTemplate);
        Assert.Equal(["Cantidad", "PrecioUnitario"], rule.ReferencedColumns);
    }

    [Fact]
    public void Extract_ColumnaSinFormula_NoProduceRegla()
    {
        using (var wb = new XLWorkbook())
        {
            var sheet = wb.Worksheets.Add("Clientes");
            sheet.Cell(1, 1).Value = "Nombre";
            sheet.Cell(2, 1).Value = "Ana";
            sheet.Cell(3, 1).Value = "Beto";
            wb.SaveAs(_tempFile);
        }

        var sheetData = ExcelSheetReader.ReadFirstVisibleSheet(_tempFile);
        var rules = FormulaExtractor.Extract(sheetData);

        Assert.Empty(rules);
    }

    [Fact]
    public void Extract_FormulaInconsistenteEntreFilas_NoProduceRegla()
    {
        using (var wb = new XLWorkbook())
        {
            var sheet = wb.Worksheets.Add("Pedidos");
            sheet.Cell(1, 1).Value = "Cantidad";
            sheet.Cell(1, 2).Value = "PrecioUnitario";
            sheet.Cell(1, 3).Value = "Total";

            sheet.Cell(2, 1).Value = 5;
            sheet.Cell(2, 2).Value = 10.0;
            sheet.Cell(2, 3).FormulaA1 = "=A2*B2";

            sheet.Cell(3, 1).Value = 2;
            sheet.Cell(3, 2).Value = 3.0;
            sheet.Cell(3, 3).FormulaA1 = "=A3+B3"; // operación distinta a la fila anterior

            wb.SaveAs(_tempFile);
        }

        var sheetData = ExcelSheetReader.ReadFirstVisibleSheet(_tempFile);
        var rules = FormulaExtractor.Extract(sheetData);

        Assert.Empty(rules);
    }

    [Fact]
    public void Extract_FormulaQueReferenciaOtraFila_NoProduceRegla()
    {
        using (var wb = new XLWorkbook())
        {
            var sheet = wb.Worksheets.Add("Pedidos");
            sheet.Cell(1, 1).Value = "Cantidad";
            sheet.Cell(1, 2).Value = "Acumulado";

            sheet.Cell(2, 1).Value = 5;
            sheet.Cell(2, 2).FormulaA1 = "=A2";

            sheet.Cell(3, 1).Value = 2;
            sheet.Cell(3, 2).FormulaA1 = "=A2+A3"; // referencia cruzada de fila

            wb.SaveAs(_tempFile);
        }

        var sheetData = ExcelSheetReader.ReadFirstVisibleSheet(_tempFile);
        var rules = FormulaExtractor.Extract(sheetData);

        Assert.Empty(rules);
    }

    [Fact]
    public void Extract_MultipleColumnasCalculadas_ProduceUnaReglaPorColumna()
    {
        using (var wb = new XLWorkbook())
        {
            var sheet = wb.Worksheets.Add("Pedidos");
            sheet.Cell(1, 1).Value = "Cantidad";
            sheet.Cell(1, 2).Value = "PrecioUnitario";
            sheet.Cell(1, 3).Value = "Total";
            sheet.Cell(1, 4).Value = "Iva";

            sheet.Cell(2, 1).Value = 5;
            sheet.Cell(2, 2).Value = 10.0;
            sheet.Cell(2, 3).FormulaA1 = "=A2*B2";
            sheet.Cell(2, 4).FormulaA1 = "=C2*0.21";

            sheet.Cell(3, 1).Value = 2;
            sheet.Cell(3, 2).Value = 3.0;
            sheet.Cell(3, 3).FormulaA1 = "=A3*B3";
            sheet.Cell(3, 4).FormulaA1 = "=C3*0.21";

            wb.SaveAs(_tempFile);
        }

        var sheetData = ExcelSheetReader.ReadFirstVisibleSheet(_tempFile);
        var rules = FormulaExtractor.Extract(sheetData);

        Assert.Equal(2, rules.Count);
        Assert.Contains(rules, r => r.ColumnName == "Total" && r.ReferencedColumns.SequenceEqual(["Cantidad", "PrecioUnitario"]));
        Assert.Contains(rules, r => r.ColumnName == "Iva" && r.ReferencedColumns.SequenceEqual(["Total"]));
    }

    public void Dispose()
    {
        if (File.Exists(_tempFile)) File.Delete(_tempFile);
    }
}
