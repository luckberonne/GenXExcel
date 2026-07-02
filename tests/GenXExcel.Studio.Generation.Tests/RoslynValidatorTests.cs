using GenXExcel.Studio.Generation;
using Xunit;

namespace GenXExcel.Studio.Generation.Tests;

public class RoslynValidatorTests
{
    [Fact]
    public void ValidateAndFormat_GeneratedProject_HasNoSyntaxErrors()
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
        var (formatted, errors) = RoslynValidator.ValidateAndFormat(files);

        Assert.Empty(errors);
        Assert.Equal(files.Count, formatted.Count);
    }

    [Fact]
    public void ValidateAndFormat_BrokenSyntax_ReportsError()
    {
        var files = new Dictionary<string, string>
        {
            ["Domain/Roto.cs"] = "namespace X { public class Roto { public string Nombre { get; set; ",
        };

        var (_, errors) = RoslynValidator.ValidateAndFormat(files);

        Assert.NotEmpty(errors);
        Assert.Equal("Domain/Roto.cs", errors[0].FilePath);
    }

    [Fact]
    public void ValidateAndFormat_NonCsFiles_PassThroughUnchanged()
    {
        var files = new Dictionary<string, string> { ["View.axaml"] = "<Window></Window>" };

        var (formatted, errors) = RoslynValidator.ValidateAndFormat(files);

        Assert.Empty(errors);
        Assert.Equal("<Window></Window>", formatted["View.axaml"]);
    }
}
