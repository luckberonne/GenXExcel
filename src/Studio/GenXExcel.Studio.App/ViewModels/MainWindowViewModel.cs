using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GenXExcel.Shared.Definition;
using GenXExcel.Studio.Generation;
using GenXExcel.Studio.Import;

namespace GenXExcel.Studio.App.ViewModels;

public sealed record ColumnPreview(string Name, string Type);

public partial class MainWindowViewModel : ViewModelBase
{
    [ObservableProperty]
    private string? _excelFilePath;

    [ObservableProperty]
    private string _statusMessage = "Elegí un Excel para empezar.";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _canGenerate;

    public ObservableCollection<ColumnPreview> Columns { get; } = new();

    private TableDefinition? _tableDefinition;

    public void LoadExcel(string filePath)
    {
        try
        {
            IsBusy = true;
            ExcelFilePath = filePath;

            var sheet = ExcelSheetReader.ReadFirstVisibleSheet(filePath);
            _tableDefinition = ColumnTypeInferrer.Infer(sheet);

            Columns.Clear();
            foreach (var column in _tableDefinition.Columns)
                Columns.Add(new ColumnPreview(column.Name, column.Type.ToString()));

            CanGenerate = Columns.Count > 0;
            StatusMessage = $"Hoja '{_tableDefinition.Name}': {Columns.Count} columnas detectadas.";
        }
        catch (Exception ex)
        {
            _tableDefinition = null;
            CanGenerate = false;
            StatusMessage = $"No se pudo leer el Excel: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task GenerateAsync() => GenerateAsync(outputDirectory: null);

    // outputDirectory explícito para tests de integración: evita depender de la
    // resolución relativa-al-repo (ResolveOutputDirectory), que asume la profundidad
    // de carpeta del Studio.App y se rompe si se llama desde otro host (p. ej. tests).
    internal async Task GenerateAsync(string? outputDirectory)
    {
        if (_tableDefinition is null) return;

        IsBusy = true;
        try
        {
            StatusMessage = "Generando el proyecto...";
            var table = GeneratedTable.FromTableDefinition(_tableDefinition);
            var files = ProjectGenerator.Render(table);
            var (formatted, errors) = RoslynValidator.ValidateAndFormat(files);
            if (errors.Count > 0)
            {
                StatusMessage = $"Error de generación: {errors[0].Message}";
                return;
            }

            var outputDir = outputDirectory ?? ResolveOutputDirectory(table.ClassName);
            ProjectWriter.WriteToDisk(formatted, outputDir);

            StatusMessage = "Compilando (dotnet build)...";
            await RunDotnetBuildAsync(outputDir);

            StatusMessage = "Iniciando la app generada...";
            LaunchGeneratedApp(outputDir);

            StatusMessage = $"Listo: {outputDir}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Falló la generación: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ponytail: resuelve generated-output/ subiendo desde bin/<Config>/net8.0 hasta la
    // raíz del repo -- válido mientras el Studio corre desde el código fuente (dev/test).
    // Cuando el Studio se empaquete e instale (Iteración 6), esto pasa a ser un directorio
    // de trabajo configurable, no una ruta relativa al repo.
    private static string ResolveOutputDirectory(string className)
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", ".."));
        return Path.Combine(repoRoot, "generated-output", $"{className}-{DateTime.Now:yyyyMMdd-HHmmss}");
    }

    private static async Task RunDotnetBuildAsync(string projectDir)
    {
        var psi = new ProcessStartInfo("dotnet", "build -c Release")
        {
            WorkingDirectory = projectDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        using var process = Process.Start(psi)!;
        var stdout = await process.StandardOutput.ReadToEndAsync();
        var stderr = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"dotnet build falló (exit {process.ExitCode}):\n{stdout}\n{stderr}");
    }

    private static void LaunchGeneratedApp(string projectDir)
    {
        var exePath = Directory.GetFiles(projectDir, "GeneratedApp.exe", SearchOption.AllDirectories)
            .FirstOrDefault(p => p.Contains(Path.Combine("bin", "Release")));

        if (exePath is null) return;

        Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = Path.GetDirectoryName(exePath) });
    }
}
