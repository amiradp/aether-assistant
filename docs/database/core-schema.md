# Implemented local core schema

Migration 1 creates `schema_migrations`, `tasks`, `calendar_events`, and `reminders`, including core foreign keys and indexes. It is an initial subset of the logical model in `DATABASE_SCHEMA.md`; the other tables require later migrations. UUIDs are lower-case text, and instants use UTC ISO-8601 strings. Connections enable foreign keys and use a bounded timeout; initialization enables WAL and applies migrations transactionally.

Migration 2 adds all-day date ranges and daily or weekly recurrence while preserving existing records. All-day end dates are exclusive. Recurrences retain their intended local wall-clock time and IANA zone; see the decision record for daylight-saving rules. A reminder cannot reference both a task and an event. In-window notifications are available while the app runs; OS notifications and delivery guarantees are not implemented.

Records use optimistic concurrency through `row_version`. A failed update raises an error rather than overwriting another update. Deletion is not currently exposed; tasks, events, and reminders use cancellation or dismissal instead.

SQLite backups and restoration to a new database are implemented; see `backup-and-recovery.md` for the validation and limitations.
