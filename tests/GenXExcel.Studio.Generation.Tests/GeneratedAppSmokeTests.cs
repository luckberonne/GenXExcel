using System.Diagnostics;
using System.Reflection;
using GenXExcel.Studio.Generation;
using Xunit;

namespace GenXExcel.Studio.Generation.Tests;

/// <summary>
/// El gate crítico de la Iteración 1: un Excel-shape simple debe convertirse en un
/// proyecto que compila de verdad (dotnet build, no solo Roslyn en memoria) y cuyo
/// CRUD persiste datos reales en SQLite. Corre lento (build real con restore); es
/// intencional, es la garantía central del producto.
/// </summary>
public class GeneratedAppSmokeTests : IDisposable
{
    private readonly string _outputDir = Path.Combine(Path.GetTempPath(), $"genxexcel-smoke-{Guid.NewGuid()}");

    [Fact]
    public void GeneratedProject_BuildsAndPersistsCrudOperations()
    {
        var table = new GeneratedTable(
            "Cliente",
            "Clientes",
            [
                new GeneratedColumn("Nombre", "Nombre", "string", "TEXT"),
                new GeneratedColumn("SaldoPendiente", "SaldoPendiente", "double", "REAL"),
                new GeneratedColumn("Activo", "Activo", "bool", "INTEGER"),
                new GeneratedColumn("FechaAlta", "FechaAlta", "DateTime", "TEXT"),
            ]);

        var files = ProjectGenerator.Render(table);
        var (formatted, syntaxErrors) = RoslynValidator.ValidateAndFormat(files);
        Assert.Empty(syntaxErrors);

        ProjectWriter.WriteToDisk(formatted, _outputDir);

        RunDotnet("build -c Release", _outputDir, timeoutSeconds: 300);

        var assemblyPath = Directory.GetFiles(_outputDir, "GeneratedApp.dll", SearchOption.AllDirectories)
            .Single(p => p.Contains(Path.Combine("bin", "Release")));

        var workingDir = Path.GetDirectoryName(assemblyPath)!;
        var previousCwd = Environment.CurrentDirectory;
        var previousPath = Environment.GetEnvironmentVariable("PATH");
        Environment.CurrentDirectory = workingDir;
        // SQLitePCLRaw resuelve e_sqlite3.dll (nativo) relativo al proceso host, no al
        // assembly cargado por reflection: sin esto, Assembly.LoadFrom + P/Invoke no la
        // encuentra. Vive en runtimes/<rid>/native/, no en la raíz del output.
        var nativeDir = Path.Combine(workingDir, "runtimes", "win-x64", "native");
        Environment.SetEnvironmentVariable("PATH", $"{nativeDir}{Path.PathSeparator}{workingDir}{Path.PathSeparator}{previousPath}");
        try
        {
            var assembly = Assembly.LoadFrom(assemblyPath);
            ExerciseCrud(assembly, table);
        }
        finally
        {
            Environment.CurrentDirectory = previousCwd;
            Environment.SetEnvironmentVariable("PATH", previousPath);
        }
    }

    private static void ExerciseCrud(Assembly assembly, GeneratedTable table)
    {
        var databaseType = assembly.GetType("GeneratedApp.Infrastructure.Database")!;
        databaseType.GetMethod("EnsureCreated")!.Invoke(null, null);

        var entityType = assembly.GetType($"GeneratedApp.Domain.{table.ClassName}")!;
        var repositoryType = assembly.GetType($"GeneratedApp.Infrastructure.{table.ClassName}Repository")!;
        var repository = Activator.CreateInstance(repositoryType)!;

        var fechaAlta = new DateTime(2026, 3, 15);
        var item = Activator.CreateInstance(entityType)!;
        entityType.GetProperty("Nombre")!.SetValue(item, "Ana");
        entityType.GetProperty("SaldoPendiente")!.SetValue(item, 150.5);
        entityType.GetProperty("Activo")!.SetValue(item, true);
        entityType.GetProperty("FechaAlta")!.SetValue(item, fechaAlta);

        var insertedId = (long)repositoryType.GetMethod("Insert")!.Invoke(repository, [item])!;
        Assert.True(insertedId > 0);

        var loaded = GetAll(repository, repositoryType).Single();
        Assert.Equal("Ana", entityType.GetProperty("Nombre")!.GetValue(loaded));
        Assert.Equal(150.5, entityType.GetProperty("SaldoPendiente")!.GetValue(loaded));
        Assert.Equal(true, entityType.GetProperty("Activo")!.GetValue(loaded));
        Assert.Equal(fechaAlta, entityType.GetProperty("FechaAlta")!.GetValue(loaded));

        entityType.GetProperty("SaldoPendiente")!.SetValue(loaded, 0.0);
        repositoryType.GetMethod("Update")!.Invoke(repository, [loaded]);

        var afterUpdate = GetAll(repository, repositoryType).Single();
        Assert.Equal(0.0, entityType.GetProperty("SaldoPendiente")!.GetValue(afterUpdate));

        var id = (long)entityType.GetProperty("Id")!.GetValue(afterUpdate)!;
        repositoryType.GetMethod("Delete")!.Invoke(repository, [id]);

        Assert.Empty(GetAll(repository, repositoryType));
        Assert.Single(GetMany(repository, repositoryType, "GetDeleted"));

        repositoryType.GetMethod("Restore")!.Invoke(repository, [id]);

        Assert.Single(GetAll(repository, repositoryType));
        Assert.Empty(GetMany(repository, repositoryType, "GetDeleted"));

        var trail = GetMany(repository, repositoryType, "GetAuditTrail", id)
            .Select(e => (string)e.GetType().GetProperty("Action")!.GetValue(e)!)
            .ToList();
        Assert.Equal(["Restauración", "Baja", "Edición", "Alta"], trail);

        // segundo "arranque" de la app: debe generar un backup timestamped de la .db previa
        databaseType.GetMethod("EnsureCreated")!.Invoke(null, null);
        Assert.NotEmpty(Directory.GetFiles("backups", "app-*.db"));
    }

    private static List<object> GetAll(object repository, Type repositoryType) =>
        GetMany(repository, repositoryType, "GetAll");

    private static List<object> GetMany(object repository, Type repositoryType, string methodName, params object[] args)
    {
        var result = (System.Collections.IEnumerable)repositoryType.GetMethod(methodName)!.Invoke(repository, args.Length == 0 ? null : args)!;
        return result.Cast<object>().ToList();
    }

    private static void RunDotnet(string arguments, string workingDirectory, int timeoutSeconds)
    {
        var psi = new ProcessStartInfo("dotnet", arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        using var process = Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(timeoutSeconds * 1000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"'dotnet {arguments}' no terminó en {timeoutSeconds}s.");
        }

        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"'dotnet {arguments}' falló (exit {process.ExitCode}):\n{stdout}\n{stderr}");
    }

    public void Dispose()
    {
        if (Directory.Exists(_outputDir))
        {
            try { Directory.Delete(_outputDir, recursive: true); }
            catch { /* build/SQLite pueden tardar en soltar el lock del archivo */ }
        }
    }
}
