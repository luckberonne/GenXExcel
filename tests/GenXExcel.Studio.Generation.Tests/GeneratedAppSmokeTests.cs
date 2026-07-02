using System.Diagnostics;
using System.Reflection;
using GenXExcel.Shared.Definition;
using GenXExcel.Studio.Generation;
using Xunit;

namespace GenXExcel.Studio.Generation.Tests;

/// <summary>
/// El gate crítico de las Iteraciones 1-3: un Excel-shape de dos hojas relacionadas debe
/// convertirse en un proyecto que compila de verdad (dotnet build, no solo Roslyn en
/// memoria), cuyo CRUD persiste datos reales en SQLite, y cuya integridad referencial
/// bloquea borrar un padre con hijos activos. Corre lento (build real con restore); es
/// intencional, es la garantía central del producto.
/// </summary>
public class GeneratedAppSmokeTests : IDisposable
{
    private readonly string _outputDir = Path.Combine(Path.GetTempPath(), $"genxexcel-smoke-{Guid.NewGuid()}");

    [Fact]
    public void GeneratedProject_BuildsAndPersistsCrudWithRelations()
    {
        var tableDefs = new List<TableDefinition>
        {
            new("Clientes",
            [
                new("Nombre", ColumnType.Text),
                new("SaldoPendiente", ColumnType.Currency),
                new("Activo", ColumnType.Boolean),
                new("FechaAlta", ColumnType.Date),
            ]),
            new("Pedidos", [new("ClienteId", ColumnType.Number), new("Total", ColumnType.Currency)]),
        };
        var relations = new List<RelationDefinition> { new("Pedidos", "ClienteId", "Clientes") };
        var tables = GeneratedTable.FromAppDefinition(tableDefs, relations);

        var files = ProjectGenerator.Render(tables, "MiApp");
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
            ExerciseCrudAndRelations(assembly);
        }
        finally
        {
            Environment.CurrentDirectory = previousCwd;
            Environment.SetEnvironmentVariable("PATH", previousPath);
        }
    }

    private static void ExerciseCrudAndRelations(Assembly assembly)
    {
        var databaseType = assembly.GetType("GeneratedApp.Infrastructure.Database")!;
        databaseType.GetMethod("EnsureCreated")!.Invoke(null, null);

        var clienteType = assembly.GetType("GeneratedApp.Domain.Clientes")!;
        var clienteRepoType = assembly.GetType("GeneratedApp.Infrastructure.ClientesRepository")!;
        var clienteRepo = Activator.CreateInstance(clienteRepoType)!;

        var pedidoType = assembly.GetType("GeneratedApp.Domain.Pedidos")!;
        var pedidoRepoType = assembly.GetType("GeneratedApp.Infrastructure.PedidosRepository")!;
        var pedidoRepo = Activator.CreateInstance(pedidoRepoType)!;

        // Alta de Cliente + Pedido que lo referencia (round-trip de DateTime incluido).
        var fechaAlta = new DateTime(2026, 3, 15);
        var cliente = Activator.CreateInstance(clienteType)!;
        clienteType.GetProperty("Nombre")!.SetValue(cliente, "Ana");
        clienteType.GetProperty("SaldoPendiente")!.SetValue(cliente, 150.5);
        clienteType.GetProperty("Activo")!.SetValue(cliente, true);
        clienteType.GetProperty("FechaAlta")!.SetValue(cliente, fechaAlta);
        var clienteId = (long)clienteRepoType.GetMethod("Insert")!.Invoke(clienteRepo, [cliente])!;

        var pedido = Activator.CreateInstance(pedidoType)!;
        pedidoType.GetProperty("ClienteId")!.SetValue(pedido, (double)clienteId);
        pedidoType.GetProperty("Total")!.SetValue(pedido, 999.0);
        var pedidoId = (long)pedidoRepoType.GetMethod("Insert")!.Invoke(pedidoRepo, [pedido])!;
        Assert.True(pedidoId > 0);

        var loadedCliente = GetAll(clienteRepo, clienteRepoType).Single();
        Assert.Equal(fechaAlta, clienteType.GetProperty("FechaAlta")!.GetValue(loadedCliente));

        // Integridad referencial: no se puede borrar un Cliente con Pedidos activos.
        var deleteMethod = clienteRepoType.GetMethod("Delete")!;
        var ex = Assert.Throws<TargetInvocationException>(() => deleteMethod.Invoke(clienteRepo, [clienteId]));
        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Contains("Pedido", ex.InnerException!.Message);

        // Sin el hijo activo (soft-deleted), el borrado del padre ya funciona.
        pedidoRepoType.GetMethod("Delete")!.Invoke(pedidoRepo, [pedidoId]);
        deleteMethod.Invoke(clienteRepo, [clienteId]);
        Assert.Empty(GetAll(clienteRepo, clienteRepoType));

        // Auditoría del padre: Alta + Baja.
        var trail = GetMany(clienteRepo, clienteRepoType, "GetAuditTrail", clienteId)
            .Select(e => (string)e.GetType().GetProperty("Action")!.GetValue(e)!)
            .ToList();
        Assert.Equal(["Baja", "Alta"], trail);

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
