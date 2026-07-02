using GenXExcel.Shared.Definition;
using GenXExcel.Studio.Generation;
using Xunit;

namespace GenXExcel.Studio.Generation.Tests;

public class ProjectGeneratorTests
{
    // Clientes (sin FK) + Pedidos (FK a Clientes): el mismo par que usa el plan como
    // fixture de referencia para múltiples hojas + relaciones. Los identificadores no
    // singularizan el nombre de hoja (Clientes -> clase "Clientes", no "Cliente"): ver
    // ponytail en Identifiers.ToPascalCaseIdentifier, no hay pluralizador.
    private static IReadOnlyList<GeneratedTable> SampleTables()
    {
        var tableDefs = new List<TableDefinition>
        {
            new("Clientes",
            [
                new("Nombre", ColumnType.Text),
                new("SaldoPendiente", ColumnType.Currency),
                new("Activo", ColumnType.Boolean),
            ]),
            new("Pedidos",
            [
                new("ClienteId", ColumnType.Number),
                new("Total", ColumnType.Currency),
            ]),
        };
        var relations = new List<RelationDefinition> { new("Pedidos", "ClienteId", "Clientes") };

        return GeneratedTable.FromAppDefinition(tableDefs, relations);
    }

    [Fact]
    public void Render_ProducesAllExpectedFiles()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");

        Assert.Equal(32, files.Count);
        Assert.Contains("Domain/Clientes.cs", files.Keys);
        Assert.Contains("Domain/Pedidos.cs", files.Keys);
        Assert.Contains("Infrastructure/Database.cs", files.Keys);
        Assert.Contains("Infrastructure/ClientesRepository.cs", files.Keys);
        Assert.Contains("Infrastructure/PedidosRepository.cs", files.Keys);
        Assert.Contains("Infrastructure/BackupService.cs", files.Keys);
        Assert.Contains("Infrastructure/AuditService.cs", files.Keys);
        Assert.Contains("Presentation/ClientesViewModel.cs", files.Keys);
        Assert.Contains("Presentation/PedidosViewModel.cs", files.Keys);
        Assert.Contains("Presentation/ClientesView.axaml", files.Keys);
        Assert.Contains("Presentation/PedidosView.axaml", files.Keys);
        Assert.Contains("Presentation/ClientesView.axaml.cs", files.Keys);
        Assert.Contains("Presentation/MainWindow.axaml", files.Keys);
        Assert.Contains("Presentation/MainWindow.axaml.cs", files.Keys);
        Assert.Contains("Presentation/ShellViewModel.cs", files.Keys);
        Assert.Contains("Presentation/ITableViewModel.cs", files.Keys);
        Assert.Contains("Presentation/AuditWindow.axaml", files.Keys);
        Assert.Contains("GeneratedApp.csproj", files.Keys);
    }

    [Fact]
    public void Render_ThrowsForEmptyTableList()
    {
        Assert.Throws<ArgumentException>(() => ProjectGenerator.Render([], "MiApp"));
    }

    [Fact]
    public void Render_Entity_HasOnePropertyPerColumnPlusId()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");
        var entity = files["Domain/Clientes.cs"];

        Assert.Contains("public long Id { get; set; }", entity);
        Assert.Contains("public bool Deleted { get; set; }", entity);
        Assert.Contains("public string? Nombre { get; set; } = \"\";", entity);
        Assert.Contains("public double SaldoPendiente { get; set; }", entity);
        Assert.Contains("public bool Activo { get; set; }", entity);
    }

    [Fact]
    public void Render_Database_CreatesBothTablesWithForeignKey()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");
        var database = files["Infrastructure/Database.cs"];

        Assert.Contains("CREATE TABLE IF NOT EXISTS Clientes", database);
        Assert.Contains("CREATE TABLE IF NOT EXISTS Pedidos", database);
        Assert.Contains("Deleted INTEGER NOT NULL DEFAULT 0", database);
        Assert.Contains("FOREIGN KEY (ClienteId) REFERENCES Clientes(Id)", database);
    }

    [Fact]
    public void Render_Repository_InsertUsesAllColumnsWithoutTrailingComma()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");
        var repository = files["Infrastructure/ClientesRepository.cs"];

        Assert.Contains("INSERT INTO Clientes (Nombre, SaldoPendiente, Activo)", repository);
        Assert.Contains("VALUES (@Nombre, @SaldoPendiente, @Activo)", repository);
    }

    [Fact]
    public void Render_Repository_DeleteIsSoftAndRestoreExists()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");
        var repository = files["Infrastructure/ClientesRepository.cs"];

        Assert.Contains("UPDATE Clientes SET Deleted = 1 WHERE Id = @id", repository);
        Assert.Contains("UPDATE Clientes SET Deleted = 0 WHERE Id = @id", repository);
        Assert.DoesNotContain("DELETE FROM Clientes", repository);
        Assert.Contains("AuditService.Log(TableNameForAudit, id, \"Alta\")", repository);
        Assert.Contains("AuditService.Log(TableNameForAudit, item.Id, \"Edición\")", repository);
        Assert.Contains("AuditService.Log(TableNameForAudit, id, \"Baja\")", repository);
        Assert.Contains("AuditService.Log(TableNameForAudit, id, \"Restauración\")", repository);
    }

    [Fact]
    public void Render_ClientesRepository_DeleteGuardsAgainstReferencingPedidos()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");
        var repository = files["Infrastructure/ClientesRepository.cs"];

        Assert.Contains("SELECT COUNT(*) FROM Pedidos WHERE ClienteId = @id AND Deleted = 0", repository);
        Assert.Contains("No se puede eliminar: hay registros de Pedidos que todavía lo referencian.", repository);
    }

    [Fact]
    public void Render_PedidosView_HasComboBoxForForeignKeyColumn()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");
        var view = files["Presentation/PedidosView.axaml"];

        Assert.Contains("<ComboBox ItemsSource=\"{Binding ClienteIdOptions}\"", view);
        Assert.Contains("SelectedItem=\"{Binding DraftClienteIdSelection}\"", view);
        Assert.DoesNotContain("DraftClienteId}", view);
    }

    [Fact]
    public void Render_ClientesView_HasOneGridColumnAndOneFormFieldPerColumn()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");
        var view = files["Presentation/ClientesView.axaml"];

        Assert.Contains("<DataGridTextColumn Header=\"Nombre\" Binding=\"{Binding Nombre}\" />", view);
        Assert.Contains("<TextBox Text=\"{Binding DraftNombre}\"", view);
        Assert.Contains("<CheckBox IsChecked=\"{Binding DraftActivo}\" />", view);
    }

    [Fact]
    public void Render_Shell_HasOneNavigationButtonPerTable()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");
        var shell = files["Presentation/MainWindow.axaml"];

        Assert.Contains("Command=\"{Binding NavigateToClientesCommand}\"", shell);
        Assert.Contains("Command=\"{Binding NavigateToPedidosCommand}\"", shell);
        Assert.Contains("Text=\"Clientes\"", shell);
        Assert.Contains("Text=\"Pedidos\"", shell);
    }

    // Pedidos.Total = Cantidad * PrecioUnitario, tal como en el ejemplo del plan.
    private static IReadOnlyList<GeneratedTable> TablesWithFormula()
    {
        var tableDefs = new List<TableDefinition>
        {
            new("Pedidos",
            [
                new("Cantidad", ColumnType.Number),
                new("PrecioUnitario", ColumnType.Currency),
                new("Total", ColumnType.Currency),
            ]),
        };
        var formulaRules = new List<FormulaRule>
        {
            new("Pedidos", "Total", "=A2*B2", new List<string> { "Cantidad", "PrecioUnitario" }),
        };

        return GeneratedTable.FromAppDefinition(tableDefs, [], formulaRules);
    }

    [Fact]
    public void Render_Repository_RecalculatesFormulaColumnBeforeInsertAndUpdate()
    {
        var files = ProjectGenerator.Render(TablesWithFormula(), "MiApp");
        var repository = files["Infrastructure/PedidosRepository.cs"];

        Assert.Contains("Recalculate(item);", repository);
        Assert.Contains("item.Total = (double)FormulaEvaluator.Evaluate(", repository);
        Assert.Contains("\"A2\" => item.Cantidad,", repository);
        Assert.Contains("\"B2\" => item.PrecioUnitario,", repository);
    }

    [Fact]
    public void Render_ViewModel_FormulaColumnHasNoDraftProperty()
    {
        var files = ProjectGenerator.Render(TablesWithFormula(), "MiApp");
        var viewModel = files["Presentation/PedidosViewModel.cs"];

        Assert.DoesNotContain("_draftTotal", viewModel);
        Assert.Contains("_draftCantidad", viewModel);
    }

    [Fact]
    public void Render_View_FormulaColumnShowsCalculatedNoteInsteadOfInput()
    {
        var files = ProjectGenerator.Render(TablesWithFormula(), "MiApp");
        var view = files["Presentation/PedidosView.axaml"];

        Assert.Contains("(se calcula solo al guardar)", view);
        Assert.DoesNotContain("DraftTotal}", view);
    }

    [Fact]
    public void Render_TableWithoutFormulas_HasNoRecalculateMethod()
    {
        var files = ProjectGenerator.Render(SampleTables(), "MiApp");
        var repository = files["Infrastructure/ClientesRepository.cs"];

        Assert.DoesNotContain("Recalculate", repository);
    }
}
