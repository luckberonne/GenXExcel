using System.Text.Json;
using GenXExcel.Shared.Definition;
using Xunit;

namespace GenXExcel.Shared.Definition.Tests;

public class AppDefinitionSerializationTests
{
    [Fact]
    public void RoundTrip_PreservesAllData()
    {
        var original = new AppDefinition(
            SchemaVersion: AppDefinition.CurrentSchemaVersion,
            Name: "Clientes",
            Tables: new List<TableDefinition>
            {
                new("Clientes", new List<ColumnDefinition>
                {
                    new("Nombre", ColumnType.Text),
                    new("SaldoPendiente", ColumnType.Currency),
                    new("FechaAlta", ColumnType.Date),
                })
            });

        var json = JsonSerializer.Serialize(original);
        var roundTripped = JsonSerializer.Deserialize<AppDefinition>(json);

        // record equality on IReadOnlyList<T> is reference-based, not structural,
        // so compare via re-serialization instead of Assert.Equal(original, roundTripped).
        Assert.Equal(json, JsonSerializer.Serialize(roundTripped));
    }

    [Fact]
    public void CurrentSchemaVersion_IsPositive()
    {
        Assert.True(AppDefinition.CurrentSchemaVersion > 0);
    }
}
