namespace Assistant.Application;

public interface IDatabaseBackup
{
    void CreateBackup(string databasePath, string backupPath);
    void RestoreToNewDatabase(string backupPath, string restoredDatabasePath);
}
