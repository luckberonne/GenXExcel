using ClosedXML.Excel;
using GenXExcel.Studio.App.ViewModels;
using Xunit;

namespace GenXExcel.Studio.App.Tests;

/// <summary>
/// Cubre el flujo mínimo de las Iteraciones 3-4 a nivel de ViewModel: elegir un .xlsx de
/// dos hojas relacionadas con una columna calculada (acá, LoadExcel directo con una
/// fixture real) -> preview de tablas + relación + fórmula detectadas -> confirmar ->
/// Generar -> compilar. El picker de archivo (código-behind, requiere una ventana real)
/// queda fuera: no hay tooling de UI-automation en este entorno todavía.
/// </summary>
public class MainWindowViewModelTests : IDisposable
{
    private readonly string _excelPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.xlsx");
    private readonly string _outputDir = Path.Combine(Path.GetTempPath(), $"genxexcel-studio-e2e-{Guid.NewGuid()}");

    [Fact]
    public async Task LoadExcelThenGenerate_RelatedSheetsWithFormula_ProducesBuiltRunnableApp()
    {
        using (var workbook = new XLWorkbook())
        {
            var clientes = workbook.Worksheets.Add("Clientes");
            clientes.Cell(1, 1).Value = "Nombre";
            clientes.Cell(1, 2).Value = "SaldoPendiente";
            clientes.Cell(2, 1).Value = "Ana";
            clientes.Cell(2, 2).Value = 150.5;

            // total = cantidad * precio: el ejemplo de aceptación del plan para esta iteración.
            var pedidos = workbook.Worksheets.Add("Pedidos");
            pedidos.Cell(1, 1).Value = "ClienteId";
            pedidos.Cell(1, 2).Value = "Cantidad";
            pedidos.Cell(1, 3).Value = "PrecioUnitario";
            pedidos.Cell(1, 4).Value = "Total";
            pedidos.Cell(2, 1).Value = 1;
            pedidos.Cell(2, 2).Value = 5;
            pedidos.Cell(2, 3).Value = 10.0;
            pedidos.Cell(2, 4).FormulaA1 = "=B2*C2";

            workbook.SaveAs(_excelPath);
        }

        var vm = new MainWindowViewModel();
        vm.LoadExcel(_excelPath);

        Assert.True(vm.CanGenerate);
        Assert.Equal(2, vm.Tables.Count);
        Assert.Contains(vm.Tables, t => t.Name == "Clientes");
        Assert.Contains(vm.Tables, t => t.Name == "Pedidos");
        Assert.Contains("1 fórmula(s) migrada(s)", vm.StatusMessage);

        var relation = Assert.Single(vm.RelationProposals);
        Assert.Equal("Pedidos", relation.FromTable);
        Assert.Equal("ClienteId", relation.FromColumn);
        Assert.Equal("Clientes", relation.ToTable);
        Assert.True(relation.IsAccepted); // confirmación manual: default aceptado, el configurador puede desmarcar

        await vm.GenerateAsync(_outputDir);

        Assert.StartsWith("Listo:", vm.StatusMessage);
        var exe = Directory.GetFiles(_outputDir, "GeneratedApp.exe", SearchOption.AllDirectories)
            .FirstOrDefault(p => p.Contains(Path.Combine("bin", "Release")));
        Assert.NotNull(exe);

        // La fórmula migrada realmente generó recálculo en el Repository, no solo se detectó.
        var repositorySource = File.ReadAllText(Path.Combine(_outputDir, "Infrastructure", "PedidosRepository.cs"));
        Assert.Contains("Recalculate(item);", repositorySource);
        Assert.Contains("item.Total = (double)FormulaEvaluator.Evaluate(", repositorySource);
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
