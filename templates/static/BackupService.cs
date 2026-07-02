namespace GeneratedApp.Infrastructure;

public static class BackupService
{
    private const string BackupDir = "backups";
    private const int MaxBackups = 5;

    public static void CreateBackupIfDbExists()
    {
        if (!File.Exists(Database.DbFileName)) return;

        Directory.CreateDirectory(BackupDir);
        var backupPath = Path.Combine(BackupDir, $"app-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        File.Copy(Database.DbFileName, backupPath, overwrite: true);

        RotateOldBackups();
    }

    private static void RotateOldBackups()
    {
        var backups = Directory.GetFiles(BackupDir, "app-*.db")
            .OrderByDescending(f => f)
            .ToList();

        foreach (var old in backups.Skip(MaxBackups))
            File.Delete(old);
    }
}
