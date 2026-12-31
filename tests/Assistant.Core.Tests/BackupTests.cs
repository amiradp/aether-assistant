using Assistant.Application;
using Assistant.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Assistant.Core.Tests;

public sealed class BackupTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "aether-backup-tests", Guid.NewGuid().ToString());
    private string DatabasePath => Path.Combine(directory, "assistant.db");
    private string BackupPath => Path.Combine(directory, "backup.db");
    private string RestoredPath => Path.Combine(directory, "restored.db");

    public BackupTests() => Directory.CreateDirectory(directory);

    [Fact]
    public async Task BackupAndRestorePreserveCommittedDataAndOriginalDatabase()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var service = new CoreService(store);
        var task = await service.CreateTaskAsync("Original");
        var reminder = await service.CreateReminderAsync("Reminder", DateTimeOffset.UtcNow, "UTC", taskId: task.Id);
        var backup = new SqliteDatabaseBackup();
        backup.CreateBackup(DatabasePath, BackupPath);
        await service.UpdateTaskAsync(task.Id, "Changed after backup", null, null, null);
        backup.RestoreToNewDatabase(BackupPath, RestoredPath);

        var restoredStore = new SqliteCoreStore(RestoredPath);
        await restoredStore.InitializeAsync();
        var restored = new CoreService(restoredStore);
        Assert.Equal("Original", (await restored.GetTaskAsync(task.Id))!.Title);
        Assert.Equal(reminder.Id, Assert.Single(await restored.GetPendingRemindersAsync()).Id);
        Assert.Equal("Changed after backup", (await service.GetTaskAsync(task.Id))!.Title);

        await using var backupConnection = new SqliteConnection($"Data Source={BackupPath};Mode=ReadOnly");
        await backupConnection.OpenAsync();
        await using var command = backupConnection.CreateCommand();
        command.CommandText = "SELECT schema_version, app_version FROM aether_backup_metadata";
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(2L, reader.GetInt64(0));
        Assert.StartsWith("0.1.0-alpha.4", reader.GetString(1));
    }

    [Fact]
    public async Task BackupReadsCommittedSnapshotDuringUncommittedWrite()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var service = new CoreService(store);
        var task = await service.CreateTaskAsync("Committed");
        await using var writer = new SqliteConnection($"Data Source={DatabasePath}");
        await writer.OpenAsync();
        using var transaction = writer.BeginTransaction();
        await using var command = writer.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE tasks SET title = 'Uncommitted' WHERE id = $id";
        command.Parameters.AddWithValue("$id", task.Id.ToString());
        await command.ExecuteNonQueryAsync();

        var backup = new SqliteDatabaseBackup();
        backup.CreateBackup(DatabasePath, BackupPath);
        backup.RestoreToNewDatabase(BackupPath, RestoredPath);
        await transaction.RollbackAsync();
        var restored = new CoreService(new SqliteCoreStore(RestoredPath));
        Assert.Equal("Committed", (await restored.GetTaskAsync(task.Id))!.Title);
    }

    [Fact]
    public async Task ExistingDestinationsAreNeverOverwritten()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var backup = new SqliteDatabaseBackup();
        backup.CreateBackup(DatabasePath, BackupPath);
        await File.WriteAllTextAsync(RestoredPath, "preserve");
        Assert.Throws<IOException>(() => backup.RestoreToNewDatabase(BackupPath, RestoredPath));
        Assert.Throws<IOException>(() => backup.CreateBackup(DatabasePath, BackupPath));
        Assert.Throws<IOException>(() => backup.RestoreToNewDatabase(BackupPath, DatabasePath));
        Assert.Equal("preserve", await File.ReadAllTextAsync(RestoredPath));
        await store.InitializeAsync();
    }

    [Fact]
    public async Task InvalidAndUnsupportedBackupsAreRejectedWithoutLeavingOutput()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var backup = new SqliteDatabaseBackup();
        backup.CreateBackup(DatabasePath, BackupPath);
        await using (var connection = new SqliteConnection($"Data Source={BackupPath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO schema_migrations VALUES(3,'future','2027-01-01T00:00:00Z')";
            await command.ExecuteNonQueryAsync();
        }
        Assert.Throws<InvalidDataException>(() => backup.RestoreToNewDatabase(BackupPath, RestoredPath));
        Assert.False(File.Exists(RestoredPath));
        var corruptedPath = Path.Combine(directory, "corrupted.db");
        await File.WriteAllTextAsync(corruptedPath, "not a database");
        Assert.Throws<SqliteException>(() => backup.RestoreToNewDatabase(corruptedPath, RestoredPath));
        Assert.False(File.Exists(RestoredPath));
        Assert.Throws<FileNotFoundException>(() => backup.CreateBackup(Path.Combine(directory, "missing.db"), RestoredPath));
        await store.InitializeAsync();
    }

    [Fact]
    public async Task RestoreRejectsDatabaseWithoutBackupMetadata()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var backup = new SqliteDatabaseBackup();
        Assert.Throws<SqliteException>(() => backup.RestoreToNewDatabase(DatabasePath, RestoredPath));
        Assert.False(File.Exists(RestoredPath));
    }

    [Fact]
    public async Task RestoreRejectsInvalidMetadataAndMissingSchema()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var backup = new SqliteDatabaseBackup();
        backup.CreateBackup(DatabasePath, BackupPath);
        await using (var connection = new SqliteConnection($"Data Source={BackupPath};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE aether_backup_metadata SET schema_version=99";
            await command.ExecuteNonQueryAsync();
        }
        Assert.Throws<InvalidDataException>(() => backup.RestoreToNewDatabase(BackupPath, RestoredPath));
        Assert.False(File.Exists(RestoredPath));
        await using (var connection = new SqliteConnection($"Data Source={BackupPath};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE aether_backup_metadata SET schema_version=2; DROP TABLE calendar_events";
            await command.ExecuteNonQueryAsync();
        }
        Assert.Throws<SqliteException>(() => backup.RestoreToNewDatabase(BackupPath, RestoredPath));
        Assert.False(File.Exists(RestoredPath));
        Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
    }

    [Fact]
    public async Task RestoreRejectsBrokenForeignKeys()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var backup = new SqliteDatabaseBackup();
        backup.CreateBackup(DatabasePath, BackupPath);
        await using (var connection = new SqliteConnection($"Data Source={BackupPath};Foreign Keys=False;Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO reminders(id,title,task_id,due_at_utc,time_zone,status,delivery_key,created_at_utc,updated_at_utc,row_version) VALUES('id','reminder','missing','2027-01-01T00:00:00Z','UTC','scheduled','key','2027-01-01T00:00:00Z','2027-01-01T00:00:00Z',1)";
            await command.ExecuteNonQueryAsync();
        }
        Assert.Throws<InvalidDataException>(() => backup.RestoreToNewDatabase(BackupPath, RestoredPath));
        Assert.False(File.Exists(RestoredPath));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
