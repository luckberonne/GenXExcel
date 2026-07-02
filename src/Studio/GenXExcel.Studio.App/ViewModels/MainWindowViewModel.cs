using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GenXExcel.Shared.Definition;
using GenXExcel.Studio.Generation;
using GenXExcel.Studio.Import;

namespace GenXExcel.Studio.App.ViewModels;

public sealed record ColumnPreview(string Name, string Type);

public sealed record TablePreview(string Name, IReadOnlyList<ColumnPreview> Columns);

/// <summary>Una relación propuesta por el detector, pendiente de confirmación manual
/// del configurador antes de generar (nunca se aplica una relación sin revisar).</summary>
public sealed partial class RelationProposal : ObservableObject
{
    public string FromTable { get; }
    public string FromColumn { get; }
    public string ToTable { get; }

    public string Description => $"{FromTable}.{FromColumn} → {ToTable}";

    [ObservableProperty]
    private bool _isAccepted = true;

    public RelationProposal(RelationDefinition definition)
    {
        FromTable = definition.FromTable;
        FromColumn = definition.FromColumn;
        ToTable = definition.ToTable;
    }

    public RelationDefinition ToDefinition() => new(FromTable, FromColumn, ToTable);
}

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

    public ObservableCollection<TablePreview> Tables { get; } = new();
    public ObservableCollection<RelationProposal> RelationProposals { get; } = new();

    private IReadOnlyList<TableDefinition> _tableDefinitions = [];
    private IReadOnlyList<FormulaRule> _formulaRules = [];

    public void LoadExcel(string filePath)
    {
        try
        {
            IsBusy = true;
            ExcelFilePath = filePath;

            var sheets = ExcelSheetReader.ReadAllVisibleSheets(filePath);
            var tableDefinitions = sheets.Select(ColumnTypeInferrer.Infer).ToList();
            _tableDefinitions = tableDefinitions;

            Tables.Clear();
            foreach (var table in tableDefinitions)
                Tables.Add(new TablePreview(
                    table.Name,
                    table.Columns.Select(c => new ColumnPreview(c.Name, c.Type.ToString())).ToList()));

            RelationProposals.Clear();
            foreach (var relation in RelationDetector.Detect(tableDefinitions))
                RelationProposals.Add(new RelationProposal(relation));

            // Degradación visible: toda columna con fórmula en el Excel original que NO
            // termina en una FormulaRule (referencia cruzada de fila, función fuera de la
            // lista soportada, fórmula inconsistente entre filas) queda como campo editable
            // normal con el último valor importado -- nunca un cálculo silenciosamente mal.
            var formulaRules = new List<FormulaRule>();
            var columnsWithAnyFormula = 0;
            foreach (var sheet in sheets)
            {
                formulaRules.AddRange(FormulaExtractor.Extract(sheet));
                columnsWithAnyFormula += sheet.Headers
                    .Where((_, colIndex) => sheet.Formulas.Any(row => row[colIndex] is not null))
                    .Count();
            }
            _formulaRules = formulaRules;
            var unsupportedFormulaColumns = columnsWithAnyFormula - formulaRules.Count;

            CanGenerate = Tables.Count > 0;
            StatusMessage = $"{Tables.Count} hoja(s) detectada(s), {RelationProposals.Count} relación(es) propuesta(s), " +
                $"{formulaRules.Count} fórmula(s) migrada(s)" +
                (unsupportedFormulaColumns > 0
                    ? $", {unsupportedFormulaColumns} no soportada(s) (quedan como valor fijo editable)."
                    : ".");
        }
        catch (Exception ex)
        {
            _tableDefinitions = [];
            _formulaRules = [];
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
        if (_tableDefinitions.Count == 0) return;

        IsBusy = true;
        try
        {
            StatusMessage = "Generando el proyecto...";
            var confirmedRelations = RelationProposals
                .Where(r => r.IsAccepted)
                .Select(r => r.ToDefinition())
                .ToList();
            var tables = GeneratedTable.FromAppDefinition(_tableDefinitions, confirmedRelations, _formulaRules);

            var appName = ExcelFilePath is null ? "MiApp" : Path.GetFileNameWithoutExtension(ExcelFilePath);
            var files = ProjectGenerator.Render(tables, appName);
            var (formatted, errors) = RoslynValidator.ValidateAndFormat(files);
            if (errors.Count > 0)
            {
                StatusMessage = $"Error de generación: {errors[0].Message}";
                return;
            }

            var outputDir = outputDirectory ?? ResolveOutputDirectory(appName);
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
    private static string ResolveOutputDirectory(string appName)
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", ".."));
        return Path.Combine(repoRoot, "generated-output", $"{appName}-{DateTime.Now:yyyyMMdd-HHmmss}");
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
