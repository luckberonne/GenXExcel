using System.Reflection;
using Scriban;

namespace GenXExcel.Studio.Generation;

/// <summary>
/// Renderiza una lista de <see cref="GeneratedTable"/> (con sus relaciones ya resueltas)
/// a los archivos de texto de un proyecto Avalonia/Dapper/SQLite completo, en memoria
/// (ruta relativa -> contenido). No escribe a disco ni compila: eso lo hacen el gate de
/// Roslyn y el build real.
/// </summary>
public static class ProjectGenerator
{
    public static IReadOnlyDictionary<string, string> Render(IReadOnlyList<GeneratedTable> tables, string appName)
    {
        if (tables.Count == 0)
            throw new ArgumentException("Un proyecto generado necesita al menos una tabla.", nameof(tables));

        var files = new Dictionary<string, string>
        {
            ["Infrastructure/Database.cs"] = RenderTemplate("Database.scriban", new { tables }),
            ["Presentation/MainWindow.axaml"] = RenderTemplate("Shell.axaml.scriban", new { tables, appName }),
            ["Presentation/ShellViewModel.cs"] = RenderTemplate("ShellViewModel.scriban", new { tables }),

            ["GeneratedApp.csproj"] = ReadStatic("static.GeneratedApp.csproj"),
            ["Program.cs"] = ReadStatic("static.Program.cs"),
            ["App.axaml"] = ReadStatic("static.App.axaml"),
            ["App.axaml.cs"] = ReadStatic("static.App.axaml.cs"),
            ["Presentation/MainWindow.axaml.cs"] = ReadStatic("static.MainWindow.axaml.cs"),
            ["Presentation/ITableViewModel.cs"] = ReadStatic("static.ITableViewModel.cs"),
            ["Infrastructure/BackupService.cs"] = ReadStatic("static.BackupService.cs"),
            ["Infrastructure/AuditService.cs"] = ReadStatic("static.AuditService.cs"),
            ["Presentation/TrashLabelConverter.cs"] = ReadStatic("static.TrashLabelConverter.cs"),
            ["Presentation/BoolPillConverters.cs"] = ReadStatic("static.BoolPillConverters.cs"),
            ["Presentation/AuditWindow.axaml"] = ReadStatic("static.AuditWindow.axaml"),
            ["Presentation/AuditWindow.axaml.cs"] = ReadStatic("static.AuditWindow.axaml.cs"),
            ["Infrastructure/ErrorReporting.cs"] = ReadStatic("static.ErrorReporting.cs"),
            ["Presentation/ErrorDialog.axaml"] = ReadStatic("static.ErrorDialog.axaml"),
            ["Presentation/ErrorDialog.axaml.cs"] = ReadStatic("static.ErrorDialog.axaml.cs"),
            ["Infrastructure/ExcelExportService.cs"] = ReadStatic("static.ExcelExportService.cs"),

            ["Infrastructure/FormulaEngine/CellAddress.cs"] = ReadStatic("static.FormulaEngine.CellAddress.cs"),
            ["Infrastructure/FormulaEngine/UnsupportedFormulaException.cs"] = ReadStatic("static.FormulaEngine.UnsupportedFormulaException.cs"),
            ["Infrastructure/FormulaEngine/FormulaEvaluator.cs"] = ReadStatic("static.FormulaEngine.FormulaEvaluator.cs"),
            ["Infrastructure/FormulaEngine/FormulaFunctions.cs"] = ReadStatic("static.FormulaEngine.FormulaFunctions.cs"),
        };

        foreach (var table in tables)
        {
            var model = new { table };
            files[$"Domain/{table.ClassName}.cs"] = RenderTemplate("Entity.scriban", model);
            files[$"Infrastructure/{table.ClassName}Repository.cs"] = RenderTemplate("Repository.scriban", model);
            files[$"Presentation/{table.ClassName}ViewModel.cs"] = RenderTemplate("ViewModel.scriban", model);
            files[$"Presentation/{table.ClassName}View.axaml"] = RenderTemplate("View.axaml.scriban", model);
            files[$"Presentation/{table.ClassName}View.axaml.cs"] = RenderTemplate("ViewCodeBehind.scriban", model);
        }

        return files;
    }

    private static string RenderTemplate(string logicalName, object model)
    {
        var source = ReadStatic(logicalName);
        var template = Template.Parse(source, logicalName);
        if (template.HasErrors)
            throw new InvalidOperationException(
                $"La plantilla '{logicalName}' tiene errores de sintaxis: " +
                string.Join("; ", template.Messages));

        // renamer identidad: las plantillas usan los mismos nombres PascalCase que las
        // propiedades C# de GeneratedTable/GeneratedColumn, sin conversión a snake_case.
        return template.Render(model, member => member.Name);
    }

    private static string ReadStatic(string logicalName)
    {
        var assembly = typeof(ProjectGenerator).Assembly;
        using var stream = assembly.GetManifestResourceStream(logicalName)
            ?? throw new InvalidOperationException(
                $"No se encontró el recurso embebido '{logicalName}'. " +
                "Verificá el EmbeddedResource en el .csproj de Generation.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
