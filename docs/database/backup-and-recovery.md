# Local database backup and recovery design

Status: proposed; no backup or restore operation is implemented yet.

The local SQLite database is the canonical copy of core product data. A future backup operation should use SQLite's online backup API, or a documented checkpoint and close procedure, so that the database and its WAL are captured consistently. Copying a live database file alone is not a supported backup method.

A backup should include the database schema version and application version. Restore should first validate the backup with `PRAGMA integrity_check` and reject unsupported schema versions. It must preserve the current database until a verified replacement is ready and provide an actionable error if recovery fails. Backups are local by default; cloud backup requires separate consent and design.

Migration 1 is transactional and refuses schemas newer than it supports. Before a future destructive or complex migration, the application must create and verify a backup using the chosen implementation and test recovery from every supported prior version.
