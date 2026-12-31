# Local database backup and recovery

The infrastructure exposes `SqliteDatabaseBackup` through the `IDatabaseBackup` application port. It creates a consistent local snapshot with SQLite's online backup API, including committed data still in the WAL. A backup stores its schema version, the infrastructure assembly's informational version, and its creation time in UTC.

`CreateBackup(databasePath, backupPath)` and `RestoreToNewDatabase(backupPath, restoredDatabasePath)` require a destination that does not already exist. They stage the copy in the destination directory, validate it, and move it to the requested name without overwriting another file. The operation never replaces the original database or the backup. If interrupted by process termination, a temporary file may be left in the destination directory.

The copy is checked using `PRAGMA integrity_check`, `PRAGMA foreign_key_check`, the supported migration version, and required table columns. Restore additionally checks backup metadata and removes it from the restored application database. The current implementation accepts only schema version 1. This validation does not authenticate a backup or protect against malicious modification.

Example from C# after initializing a store:

```csharp
IDatabaseBackup backups = new SqliteDatabaseBackup();
backups.CreateBackup(databasePath, backupPath);
backups.RestoreToNewDatabase(backupPath, restoredDatabasePath);
```

Both operations are synchronous and may take time on large databases. The application does not yet provide a UI or an automated way to switch its active database to the restored copy; do not replace an actively used SQLite database. Backups are not encrypted and can contain private data. Keep them in a suitably protected location. Cloud backup is not implemented.

Migration 1 is transactional and refuses schemas newer than it supports. Future destructive or complex migrations must create and verify a backup and test recovery from every supported prior version before changing data.
