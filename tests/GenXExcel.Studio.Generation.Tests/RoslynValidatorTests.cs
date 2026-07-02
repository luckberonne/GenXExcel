using GenXExcel.Shared.Definition;
using GenXExcel.Studio.Generation;
using Xunit;

namespace GenXExcel.Studio.Generation.Tests;

public class RoslynValidatorTests
{
    [Fact]
    public void ValidateAndFormat_GeneratedProject_HasNoSyntaxErrors()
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
