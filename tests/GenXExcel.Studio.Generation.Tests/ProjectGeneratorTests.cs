using GenXExcel.Studio.Generation;
using Xunit;

namespace GenXExcel.Studio.Generation.Tests;

public class ProjectGeneratorTests
{
    private static GeneratedTable SampleTable() => new(
        ClassName: "Cliente",
        TableName: "Clientes",
        Columns:
        [
            new GeneratedColumn("Nombre", "Nombre", "string", "TEXT"),
            new GeneratedColumn("SaldoPendiente", "SaldoPendiente", "double", "REAL"),
            new GeneratedColumn("Activo", "Activo", "bool", "INTEGER"),
        ]);

    [Fact]
    public void Render_ProducesAllExpectedFiles()
    {
        var files = ProjectGenerator.Render(SampleTable());

        Assert.Equal(10, files.Count);
        Assert.Contains("Domain/Cliente.cs", files.Keys);
        Assert.Contains("Infrastructure/Database.cs", files.Keys);
        Assert.Contains("Infrastructure/ClienteRepository.cs", files.Keys);
        Assert.Contains("Presentation/MainWindowViewModel.cs", files.Keys);
        Assert.Contains("Presentation/MainWindow.axaml", files.Keys);
        Assert.Contains("GeneratedApp.csproj", files.Keys);
    }

    [Fact]
    public void Render_Entity_HasOnePropertyPerColumnPlusId()
    {
        var files = ProjectGenerator.Render(SampleTable());
        var entity = files["Domain/Cliente.cs"];

        Assert.Contains("public long Id { get; set; }", entity);
        Assert.Contains("public string? Nombre { get; set; } = \"\";", entity);
        Assert.Contains("public double SaldoPendiente { get; set; }", entity);
        Assert.Contains("public bool Activo { get; set; }", entity);
    }

    [Fact]
    public void Render_Database_CreatesTableWithAllColumns()
    {
        var files = ProjectGenerator.Render(SampleTable());
        var database = files["Infrastructure/Database.cs"];

        Assert.Contains("CREATE TABLE IF NOT EXISTS Clientes", database);
        Assert.Contains("Nombre TEXT", database);
        Assert.Contains("SaldoPendiente REAL", database);
        Assert.Contains("Activo INTEGER", database);
    }

    [Fact]
    public void Render_Repository_InsertUsesAllColumnsWithoutTrailingComma()
    {
        var files = ProjectGenerator.Render(SampleTable());
        var repository = files["Infrastructure/ClienteRepository.cs"];

        Assert.Contains("INSERT INTO Clientes (Nombre, SaldoPendiente, Activo)", repository);
        Assert.Contains("VALUES (@Nombre, @SaldoPendiente, @Activo)", repository);
    }

    [Fact]
    public void Render_View_HasOneGridColumnAndOneFormFieldPerColumn()
    {
        var files = ProjectGenerator.Render(SampleTable());
        var view = files["Presentation/MainWindow.axaml"];

        Assert.Contains("<DataGridTextColumn Header=\"Nombre\" Binding=\"{Binding Nombre}\" />", view);
        Assert.Contains("<TextBox Text=\"{Binding DraftNombre}\"", view);
        Assert.Contains("<CheckBox IsChecked=\"{Binding DraftActivo}\" />", view);
    }
}
