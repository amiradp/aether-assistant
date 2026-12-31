using System.Reflection;
using Assistant.Application;
using Microsoft.Data.Sqlite;

namespace Assistant.Infrastructure;

public sealed class SqliteDatabaseBackup : IDatabaseBackup
{
    public void CreateBackup(string databasePath, string backupPath) => Copy(databasePath, backupPath, false);

    public void RestoreToNewDatabase(string backupPath, string restoredDatabasePath) => Copy(backupPath, restoredDatabasePath, true);

    private static void Copy(string sourcePath, string destinationPath, bool restore)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        var source = Path.GetFullPath(sourcePath);
        var destination = Path.GetFullPath(destinationPath);
        if (!File.Exists(source)) throw new FileNotFoundException("The source database does not exist.", source);
        if (File.Exists(destination)) throw new IOException("The destination already exists.");
        var temporaryPath = Path.Combine(Path.GetDirectoryName(destination)!, $".{Path.GetFileName(destination)}.{Guid.NewGuid():N}.tmp");

        using var sourceConnection = Open(source, SqliteOpenMode.ReadOnly);
        using (new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        try
        {
            using (var destinationConnection = Open(temporaryPath, SqliteOpenMode.ReadWrite))
            {
                sourceConnection.BackupDatabase(destinationConnection);
                var schemaVersion = ValidateDatabase(destinationConnection);
                if (restore)
                {
                    ValidateBackupMetadata(destinationConnection, schemaVersion);
                    using var command = destinationConnection.CreateCommand();
                    command.CommandText = "DROP TABLE aether_backup_metadata";
                    command.ExecuteNonQuery();
                }
                else
                {
                    using var command = destinationConnection.CreateCommand();
                    command.CommandText = "CREATE TABLE aether_backup_metadata (schema_version INTEGER NOT NULL, app_version TEXT NOT NULL, created_at_utc TEXT NOT NULL); INSERT INTO aether_backup_metadata VALUES ($schema, $version, $created)";
                    var version = typeof(SqliteDatabaseBackup).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                        ?? throw new InvalidOperationException("Application version is unavailable.");
                    command.Parameters.AddWithValue("$version", version);
                    command.Parameters.AddWithValue("$schema", schemaVersion);
                    command.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToString("O"));
                    command.ExecuteNonQuery();
                }
                ValidateDatabase(destinationConnection);
            }
            File.Move(temporaryPath, destination, false);
        }
        catch
        {
            File.Delete(temporaryPath);
            throw;
        }
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 5
        }.ToString());
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    private static long ValidateDatabase(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read() || reader.GetString(0) != "ok" || reader.Read())
                throw new InvalidDataException("The database failed its integrity check.");
        }
        command.CommandText = "SELECT COUNT(*) FROM schema_migrations WHERE version = 1 AND name = 'initial_core'";
        if (Convert.ToInt64(command.ExecuteScalar()) != 1) throw new InvalidDataException("Unsupported or missing database schema.");
        command.CommandText = "SELECT COUNT(*) FROM schema_migrations";
        var version = Convert.ToInt64(command.ExecuteScalar());
        if (version is < 1 or > 2) throw new InvalidDataException("Unsupported or missing database schema.");
        if (version == 2)
        {
            command.CommandText = "SELECT COUNT(*) FROM schema_migrations WHERE version = 2 AND name = 'all_day_and_recurrence'";
            if (Convert.ToInt64(command.ExecuteScalar()) != 1) throw new InvalidDataException("Unsupported or missing database schema.");
        }
        string[] schemaChecks =
        [
            "SELECT id,title,description,status,priority,due_at_utc,due_time_zone,completed_at_utc,created_at_utc,updated_at_utc,row_version FROM tasks LIMIT 0",
            "SELECT id,title,description,location,start_at_utc,end_at_utc,time_zone,is_all_day,all_day_start_date,all_day_end_date_exclusive,status,source,external_provider,external_event_id,created_at_utc,updated_at_utc,row_version FROM calendar_events LIMIT 0",
            "SELECT id,title,message,task_id,event_id,due_at_utc,time_zone,recurrence_rule,status,snoozed_until_utc,last_fired_at_utc,delivery_key,created_at_utc,updated_at_utc,row_version FROM reminders LIMIT 0"
        ];
        foreach (var check in schemaChecks)
        {
            command.CommandText = check;
            using var schemaReader = command.ExecuteReader();
        }
        command.CommandText = "PRAGMA foreign_key_check";
        using var foreignKeys = command.ExecuteReader();
        if (foreignKeys.Read()) throw new InvalidDataException("The database contains invalid references.");
        return version;
    }

    private static void ValidateBackupMetadata(SqliteConnection connection, long schemaVersion)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT schema_version,app_version,created_at_utc FROM aether_backup_metadata";
        using var reader = command.ExecuteReader();
        if (!reader.Read() || reader.GetInt64(0) != schemaVersion || string.IsNullOrWhiteSpace(reader.GetString(1)) ||
            !DateTimeOffset.TryParse(reader.GetString(2), out _) || reader.Read())
            throw new InvalidDataException("Invalid backup metadata.");
    }
}
