using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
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
    private IReadOnlyList<ImportedSheet> _importedSheets = [];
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
            _importedSheets = sheets;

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
            _importedSheets = [];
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

            StatusMessage = "Cargando los datos del Excel en la app generada...";
            SeedInitialData(outputDir, tables);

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

    // Carga en la app recién compilada las filas que ya existían en el Excel importado --
    // sin esto, "generar la app" daba una base de datos vacía y el configurador perdía
    // toda su información. Se hace acá (Studio), no en la app generada: es una acción de
    // una sola vez al generar, no algo que la app final necesite saber hacer.
    //
    // ponytail: el valor de una columna FK (p. ej. "ClienteId=2") se interpreta como
    // "la fila Nº2 (1-based) de la hoja referenciada", no como una clave real -- Excel no
    // tiene un concepto formal de Id. Es la única interpretación genérica posible sin
    // detectar además "cuál columna de Clientes es la clave" (un heurístico aparte, no
    // resuelto). Si el configurador usó IDs reales que no coinciden con el orden de fila,
    // la relación importada va a estar mal: es una limitación documentada, no un intento
    // a medias de adivinar la clave real.
    private void SeedInitialData(string outputDir, IReadOnlyList<GeneratedTable> tables)
    {
        var assemblyPath = Directory.GetFiles(outputDir, "GeneratedApp.dll", SearchOption.AllDirectories)
            .Single(p => p.Contains(Path.Combine("bin", "Release")));

        var workingDir = Path.GetDirectoryName(assemblyPath)!;
        var previousCwd = Environment.CurrentDirectory;
        var previousPath = Environment.GetEnvironmentVariable("PATH");
        Environment.CurrentDirectory = workingDir;
        // Igual que en el smoke test de Generation: SQLitePCLRaw busca la nativa junto al
        // proceso host, no junto al assembly cargado por reflection.
        var nativeDir = Path.Combine(workingDir, "runtimes", "win-x64", "native");
        Environment.SetEnvironmentVariable("PATH", $"{nativeDir}{Path.PathSeparator}{workingDir}{Path.PathSeparator}{previousPath}");
        try
        {
            var assembly = Assembly.LoadFrom(assemblyPath);
            assembly.GetType("GeneratedApp.Infrastructure.Database")!.GetMethod("EnsureCreated")!.Invoke(null, null);

            var idsByTable = new Dictionary<string, Dictionary<int, long>>();

            foreach (var table in OrderByDependency(tables))
                InsertRowsForTable(assembly, table, idsByTable);
        }
        finally
        {
            Environment.CurrentDirectory = previousCwd;
            Environment.SetEnvironmentVariable("PATH", previousPath);
        }
    }

    // Tablas sin FK primero; una tabla con FK entra recién cuando todas las tablas a las
    // que referencia ya fueron insertadas (para poder resolver el remapeo de Ids).
    private static List<GeneratedTable> OrderByDependency(IReadOnlyList<GeneratedTable> tables)
    {
        var remaining = tables.ToList();
        var ordered = new List<GeneratedTable>();

        while (remaining.Count > 0)
        {
            var next = remaining.FirstOrDefault(t =>
                t.Columns.Where(c => c.IsForeignKey)
                    .All(c => ordered.Any(o => o.TableName == c.ReferencedTableName)));

            if (next is null) next = remaining[0]; // dependencia circular: no debería pasar, pero no colgarse
            ordered.Add(next);
            remaining.Remove(next);
        }

        return ordered;
    }

    private void InsertRowsForTable(Assembly assembly, GeneratedTable table, Dictionary<string, Dictionary<int, long>> idsByTable)
    {
        var sheetIndex = _tableDefinitions.ToList().FindIndex(t =>
            Identifiers_ToSqlIdentifier(t.Name) == table.TableName);
        if (sheetIndex < 0) return;

        var sheet = _importedSheets[sheetIndex];
        var entityType = assembly.GetType($"GeneratedApp.Domain.{table.ClassName}")!;
        var repositoryType = assembly.GetType($"GeneratedApp.Infrastructure.{table.ClassName}Repository")!;
        var repository = Activator.CreateInstance(repositoryType)!;
        var newIdByRow = new Dictionary<int, long>();

        for (var rowIndex = 0; rowIndex < sheet.Rows.Count; rowIndex++)
        {
            var row = sheet.Rows[rowIndex];
            var entity = Activator.CreateInstance(entityType)!;

            for (var columnIndex = 0; columnIndex < table.Columns.Count; columnIndex++)
            {
                var column = table.Columns[columnIndex];
                if (column.IsFormula) continue; // se recalcula solo al insertar

                var rawValue = columnIndex < row.Count ? row[columnIndex] : null;

                if (column.IsForeignKey)
                {
                    var oneBasedRow = rawValue is double d ? (int)d : 0;
                    var resolvedId = column.ReferencedTableName is not null
                        && idsByTable.TryGetValue(column.ReferencedTableName, out var refIds)
                        && refIds.TryGetValue(oneBasedRow, out var newId)
                        ? (double)newId
                        : 0.0;
                    entityType.GetProperty(column.PropertyName)!.SetValue(entity, resolvedId);
                    continue;
                }

                entityType.GetProperty(column.PropertyName)!.SetValue(entity, ConvertForEntity(rawValue, column.ClrType));
            }

            var insertedId = (long)repositoryType.GetMethod("Insert")!.Invoke(repository, [entity])!;
            newIdByRow[rowIndex + 1] = insertedId; // 1-based: coincide con la convención de FK de arriba
        }

        idsByTable[table.TableName] = newIdByRow;
    }

    private static object? ConvertForEntity(object? rawValue, string clrType) => (rawValue, clrType) switch
    {
        (null, "string") => "",
        (null, "bool") => false,
        (null, "DateTime") => DateTime.Today,
        (null, _) => 0.0,
        _ => rawValue,
    };

    // Identifiers.ToSqlIdentifier vive en Studio.Generation; se duplica la firma acá para
    // no crear una dependencia extra solo por una función de una línea.
    private static string Identifiers_ToSqlIdentifier(string raw)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in raw)
            sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        var result = sb.ToString().Trim('_');
        if (result.Length == 0) result = "columna";
        if (char.IsDigit(result[0])) result = "_" + result;
        return result;
    }

    private static void LaunchGeneratedApp(string projectDir)
    {
        var exePath = Directory.GetFiles(projectDir, "GeneratedApp.exe", SearchOption.AllDirectories)
            .FirstOrDefault(p => p.Contains(Path.Combine("bin", "Release")));

        if (exePath is null) return;

        Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = Path.GetDirectoryName(exePath) });
    }
}
