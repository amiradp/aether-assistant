# Implemented local core schema

Migration 1 creates `schema_migrations`, `tasks`, `calendar_events`, and `reminders`, including core foreign keys and indexes. It is an initial subset of the logical model in `DATABASE_SCHEMA.md`; the other tables require later migrations. UUIDs are lower-case text, and instants use UTC ISO-8601 strings. Connections enable foreign keys and use a bounded timeout; initialization enables WAL and applies migrations transactionally.

Only timed local calendar events and one-time reminders are currently supported. The migration explicitly rejects all-day events and recurrence until their semantics and serialization are designed. It also forbids a reminder from referencing both a task and an event. New support must use a new migration rather than changing migration 1 after release. Reminder delivery and OS notification guarantees are not implemented.

Records use optimistic concurrency through `row_version`. A failed update raises an error rather than overwriting another update. Deletion is not currently exposed; tasks, events, and reminders use cancellation or dismissal instead.

SQLite backups and restoration to a new database are implemented; see `backup-and-recovery.md` for the validation and limitations.
