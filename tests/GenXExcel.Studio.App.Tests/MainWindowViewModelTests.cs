using ClosedXML.Excel;
using GenXExcel.Studio.App.ViewModels;
using Xunit;

namespace GenXExcel.Studio.App.Tests;

/// <summary>
/// Cubre el "flujo mínimo" de la Iteración 1 a nivel de ViewModel: elegir .xlsx (acá,
/// LoadExcel directo con una fixture real) -> preview de columnas/tipos -> Generar ->
/// compilar. El picker de archivo (código-behind, requiere una ventana real) queda
/// fuera: no hay tooling de UI-automation en este entorno todavía.
/// </summary>
public class MainWindowViewModelTests : IDisposable
{
    private readonly string _excelPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.xlsx");
    private readonly string _outputDir = Path.Combine(Path.GetTempPath(), $"genxexcel-studio-e2e-{Guid.NewGuid()}");

    [Fact]
    public async Task LoadExcelThenGenerate_ProducesBuiltRunnableApp()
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
            workbook.SaveAs(_excelPath);
        }

        var vm = new MainWindowViewModel();
        vm.LoadExcel(_excelPath);

        Assert.True(vm.CanGenerate);
        Assert.Equal(2, vm.Columns.Count);
        Assert.Contains(vm.Columns, c => c.Name == "Nombre" && c.Type == "Text");
        Assert.Contains(vm.Columns, c => c.Name == "SaldoPendiente" && c.Type == "Number");

        await vm.GenerateAsync(_outputDir);

        Assert.StartsWith("Listo:", vm.StatusMessage);
        var exe = Directory.GetFiles(_outputDir, "GeneratedApp.exe", SearchOption.AllDirectories)
            .FirstOrDefault(p => p.Contains(Path.Combine("bin", "Release")));
        Assert.NotNull(exe);
    }

    public void Dispose()
    {
        foreach (var process in System.Diagnostics.Process.GetProcessesByName("GeneratedApp"))
        {
            try { process.Kill(entireProcessTree: true); } catch { /* ya pudo haber salido */ }
        }

        if (File.Exists(_excelPath)) File.Delete(_excelPath);
        if (Directory.Exists(_outputDir))
        {
            try { Directory.Delete(_outputDir, recursive: true); } catch { /* build/app pueden tardar en soltar locks */ }
        }
    }
}
