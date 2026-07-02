using Dapper;
using Microsoft.Data.Sqlite;

namespace GeneratedApp.Infrastructure;

// clase mutable (no record): Dapper materializa por setters de propiedad, que tolera
// la conversión TEXT(SQLite) -> DateTime. El binding por constructor de un record es
// estricto con tipos y falla contra el tipo de columna que reporta el reader.
public sealed class AuditEntry
{
    public long Id { get; set; }
    public string TableName { get; set; } = "";
    public long RecordId { get; set; }
    public string Action { get; set; } = "";
    public DateTime Timestamp { get; set; }
}

public static class AuditService
{
    public static void EnsureSchema(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS audit_log (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TableName TEXT NOT NULL,
                RecordId INTEGER NOT NULL,
                Action TEXT NOT NULL,
                Timestamp TEXT NOT NULL
            );";
        command.ExecuteNonQuery();
    }

    public static void Log(string tableName, long recordId, string action)
    {
        using var connection = new SqliteConnection(Database.ConnectionString);
        connection.Execute(
            "INSERT INTO audit_log (TableName, RecordId, Action, Timestamp) VALUES (@tableName, @recordId, @action, @timestamp)",
            new { tableName, recordId, action, timestamp = DateTime.Now });
    }

    public static IReadOnlyList<AuditEntry> GetTrail(string tableName, long recordId)
    {
        using var connection = new SqliteConnection(Database.ConnectionString);
        return connection.Query<AuditEntry>(
            "SELECT * FROM audit_log WHERE TableName = @tableName AND RecordId = @recordId ORDER BY Timestamp DESC",
            new { tableName, recordId }).ToList();
    }
}
