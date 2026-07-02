using ClosedXML.Excel;
using GenXExcel.Studio.Import;
using Xunit;

namespace GenXExcel.Studio.Import.Tests;

public class ExcelSheetReaderTests : IDisposable
{
    private readonly string _tempFile = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.xlsx");

    [Fact]
    public void ReadFirstVisibleSheet_ReturnsHeadersAndRows()
    {
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.Worksheets.Add("Clientes");
            sheet.Cell(1, 1).Value = "Nombre";
            sheet.Cell(1, 2).Value = "SaldoPendiente";
            sheet.Cell(2, 1).Value = "Ana";
            sheet.Cell(2, 2).Value = 150.5;
            sheet.Cell(3, 1).Value = "Beto";
            sheet.Cell(3, 2).Value = 0;
            workbook.SaveAs(_tempFile);
        }

        var result = ExcelSheetReader.ReadFirstVisibleSheet(_tempFile);

        Assert.Equal("Clientes", result.Name);
        Assert.Equal(["Nombre", "SaldoPendiente"], result.Headers);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("Ana", result.Rows[0][0]);
        Assert.Equal(150.5, result.Rows[0][1]);
    }

    [Fact]
    public void ReadFirstVisibleSheet_SkipsHiddenAndUnderscorePrefixedSheets()
    {
        using (var workbook = new XLWorkbook())
        {
            var hidden = workbook.Worksheets.Add("Oculta");
            hidden.Cell(1, 1).Value = "X";
            hidden.Visibility = XLWorksheetVisibility.Hidden;

            var systemSheet = workbook.Worksheets.Add("_Config");
            systemSheet.Cell(1, 1).Value = "Y";

            var visible = workbook.Worksheets.Add("Productos");
            visible.Cell(1, 1).Value = "Nombre";
            visible.Cell(2, 1).Value = "Tornillo";

            workbook.SaveAs(_tempFile);
        }

        var result = ExcelSheetReader.ReadFirstVisibleSheet(_tempFile);

        Assert.Equal("Productos", result.Name);
    }

    [Fact]
    public void ReadFirstVisibleSheet_TreatsBlankCellAsNull()
    {
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.Worksheets.Add("Pedidos");
            sheet.Cell(1, 1).Value = "Nota";
            sheet.Cell(1, 2).Value = "Cantidad";
            sheet.Cell(2, 1).Value = Blank.Value;
            sheet.Cell(2, 2).Value = 3;
            workbook.SaveAs(_tempFile);
        }

        var result = ExcelSheetReader.ReadFirstVisibleSheet(_tempFile);

        Assert.Null(result.Rows[0][0]);
        Assert.Equal(3.0, result.Rows[0][1]);
    }

    [Fact]
    public void ReadAllVisibleSheets_ReturnsEachVisibleSheetSkippingHiddenAndSystem()
    {
        using (var workbook = new XLWorkbook())
        {
            var clientes = workbook.Worksheets.Add("Clientes");
            clientes.Cell(1, 1).Value = "Nombre";
            clientes.Cell(2, 1).Value = "Ana";

            var pedidos = workbook.Worksheets.Add("Pedidos");
            pedidos.Cell(1, 1).Value = "ClienteId";
            pedidos.Cell(2, 1).Value = 1;

            var hidden = workbook.Worksheets.Add("Oculta");
            hidden.Cell(1, 1).Value = "X";
            hidden.Visibility = XLWorksheetVisibility.Hidden;

            var systemSheet = workbook.Worksheets.Add("_Config");
            systemSheet.Cell(1, 1).Value = "Y";

            workbook.SaveAs(_tempFile);
        }

        var result = ExcelSheetReader.ReadAllVisibleSheets(_tempFile);

        Assert.Equal(2, result.Count);
        Assert.Equal("Clientes", result[0].Name);
        Assert.Equal("Pedidos", result[1].Name);
    }

    public void Dispose()
    {
        if (File.Exists(_tempFile))
            File.Delete(_tempFile);
    }
}
