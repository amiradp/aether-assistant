# Personal Assistant — Database Schema

> Status: Initial logical schema  
> Database: SQLite  
> Ownership: C# Infrastructure layer only  
> Schema version: `1` (baseline proposal)

Implementation status: migration 1 implements only the task, timed local event, and one-time reminder subset. See `docs/database/core-schema.md` for current constraints and `docs/database/backup-and-recovery.md` for implemented backup and restore. The remaining tables and capabilities below are still planned.

## 1. Purpose and rules

This document defines the initial local persistence model. It is a logical baseline; concrete SQL migrations must be reviewed and tested before release.

- C# is the only component allowed to read/write the product database.
- Python MUST NOT connect to SQLite.
- All primary keys are application-generated UUIDs stored as canonical lowercase text unless a measured performance reason justifies another representation.
- Store timestamps representing instants in UTC ISO-8601 text (or a consistently configured integer epoch representation). This baseline uses UTC ISO-8601 text for readability.
- Store IANA time-zone identifiers (for example, `Asia/Tehran`) for user-facing local-time semantics.
- Use foreign keys and enable `PRAGMA foreign_keys = ON` on every connection.
- Use WAL mode where supported and a bounded busy timeout.
- Apply migrations transactionally.
- Never delete or rewrite user data in a migration without an explicit, tested policy.
- Store secrets in the OS credential store, not in SQLite.

## 2. Data ownership and boundaries

| Data | Owner | Persistence |
|---|---|---|
| Tasks, events, reminders | C# Domain/Application | SQLite |
| Local preferences | C# Application | SQLite, excluding secrets |
| Conversation history | C# Application | Optional SQLite, user-controlled |
| AI model/provider configuration | C# Application | SQLite for non-secret settings |
| API keys and OAuth refresh tokens | Platform secret store | OS credential store |
| AI inference runtime state | Python sidecar | In-memory; optional non-sensitive cache |
| Google sync cursor/outbox | C# integration layer | SQLite |
| Cloud account/sync state | C# integration layer | SQLite, no secret values |

## 3. Entity relationship overview

```mermaid
erDiagram
    TASK ||--o{ TASK_TAG : has
    TAG ||--o{ TASK_TAG : labels
    CALENDAR_EVENT ||--o{ EVENT_ATTENDEE : includes
    REMINDER }o--|| TASK : may_reference
    REMINDER }o--|| CALENDAR_EVENT : may_reference
    CONVERSATION ||--o{ CONVERSATION_MESSAGE : contains
    SYNC_ACCOUNT ||--o{ SYNC_OUTBOX : queues
    SYNC_ACCOUNT ||--o{ SYNC_CURSOR : tracks
```

A reminder may be linked to a task, an event, both only if a future use case explicitly permits it, or neither as a standalone reminder. The application layer enforces this rule.

## 4. Tables

### 4.1 `schema_migrations`

Tracks applied migrations.

| Column | Type | Constraints |
|---|---|---|
| `version` | INTEGER | PK |
| `name` | TEXT | NOT NULL |
| `applied_at_utc` | TEXT | NOT NULL |

### 4.2 `tasks`

| Column | Type | Constraints |
|---|---|---|
| `id` | TEXT | PK, UUID |
| `title` | TEXT | NOT NULL, length 1–300 |
| `description` | TEXT | NULL |
| `status` | TEXT | NOT NULL: `open`, `completed`, `cancelled` |
| `priority` | INTEGER | NOT NULL, default 0; documented range |
| `due_at_utc` | TEXT | NULL |
| `due_time_zone` | TEXT | NULL |
| `completed_at_utc` | TEXT | NULL |
| `created_at_utc` | TEXT | NOT NULL |
| `updated_at_utc` | TEXT | NOT NULL |
| `row_version` | INTEGER | NOT NULL, default 1 |

Indexes: `(status, due_at_utc)`, `(updated_at_utc)`. Use optimistic concurrency through `row_version`.

### 4.3 `tags`

| Column | Type | Constraints |
|---|---|---|
| `id` | TEXT | PK |
| `name` | TEXT | NOT NULL, unique, normalized by application |
| `color` | TEXT | NULL |
| `created_at_utc` | TEXT | NOT NULL |

### 4.4 `task_tags`

| Column | Type | Constraints |
|---|---|---|
| `task_id` | TEXT | FK → tasks.id, cascade delete |
| `tag_id` | TEXT | FK → tags.id, cascade delete |

Primary key: `(task_id, tag_id)`.

### 4.5 `calendar_events`

| Column | Type | Constraints |
|---|---|---|
| `id` | TEXT | PK |
| `title` | TEXT | NOT NULL, length 1–300 |
| `description` | TEXT | NULL |
| `location` | TEXT | NULL |
| `start_at_utc` | TEXT | NOT NULL |
| `end_at_utc` | TEXT | NOT NULL |
| `time_zone` | TEXT | NOT NULL |
| `is_all_day` | INTEGER | NOT NULL, boolean |
| `all_day_start_date` | TEXT | NULL, local date `YYYY-MM-DD` |
| `all_day_end_date_exclusive` | TEXT | NULL |
| `status` | TEXT | NOT NULL: `active`, `cancelled` |
| `source` | TEXT | NOT NULL: `local`, `google` |
| `external_provider` | TEXT | NULL |
| `external_event_id` | TEXT | NULL |
| `created_at_utc` | TEXT | NOT NULL |
| `updated_at_utc` | TEXT | NOT NULL |
| `row_version` | INTEGER | NOT NULL, default 1 |

Constraints:
- `end_at_utc > start_at_utc` for timed events.
- For all-day events, use local date boundaries and an exclusive end date.
- `(external_provider, external_event_id)` is unique when both are non-null.
- Do not use UTC midnight as a substitute for an all-day local date.

Indexes: `(start_at_utc, end_at_utc)`, `(updated_at_utc)`, external identity unique index.

### 4.6 `event_attendees`

| Column | Type | Constraints |
|---|---|---|
| `id` | TEXT | PK |
| `event_id` | TEXT | FK → calendar_events.id, cascade delete |
| `display_name` | TEXT | NOT NULL |
| `email` | TEXT | NULL |
| `response_status` | TEXT | NULL |

Avoid storing attendee data unless required by a supported use case and disclosed to the user.

### 4.7 `reminders`

| Column | Type | Constraints |
|---|---|---|
| `id` | TEXT | PK |
| `title` | TEXT | NOT NULL, length 1–300 |
| `message` | TEXT | NULL |
| `task_id` | TEXT | NULL, FK → tasks.id, set null |
| `event_id` | TEXT | NULL, FK → calendar_events.id, set null |
| `due_at_utc` | TEXT | NOT NULL |
| `time_zone` | TEXT | NOT NULL |
| `recurrence_rule` | TEXT | NULL, validated structured recurrence |
| `status` | TEXT | NOT NULL: `scheduled`, `fired`, `dismissed`, `cancelled` |
| `snoozed_until_utc` | TEXT | NULL |
| `last_fired_at_utc` | TEXT | NULL |
| `delivery_key` | TEXT | NOT NULL, unique |
| `created_at_utc` | TEXT | NOT NULL |
| `updated_at_utc` | TEXT | NOT NULL |
| `row_version` | INTEGER | NOT NULL, default 1 |

Constraints:
- At least one of `task_id` or `event_id` may be null; standalone reminders are allowed.
- If both references are present, the Application layer must explicitly authorize that combination.
- `delivery_key` makes notification delivery idempotent.
- A fired one-time reminder cannot fire again unless explicitly rescheduled.
- Recurrence uses a documented rule format and local time zone.

Indexes: `(status, due_at_utc)`, `(snoozed_until_utc)`.

### 4.8 `user_settings`

| Column | Type | Constraints |
|---|---|---|
| `key` | TEXT | PK |
| `value_json` | TEXT | NOT NULL |
| `updated_at_utc` | TEXT | NOT NULL |

Only non-secret settings belong here. Each setting must have a versioned schema and validation rules. Do not store credentials or raw tokens.

### 4.9 `ai_provider_settings`

| Column | Type | Constraints |
|---|---|---|
| `provider_id` | TEXT | PK |
| `provider_type` | TEXT | NOT NULL |
| `mode` | TEXT | NOT NULL: `local`, `remote` |
| `enabled` | INTEGER | NOT NULL, boolean |
| `configuration_json` | TEXT | NOT NULL, secrets excluded |
| `created_at_utc` | TEXT | NOT NULL |
| `updated_at_utc` | TEXT | NOT NULL |

Secret references may be stored as opaque credential identifiers, but never secret values. Provider-specific configuration must be validated by the provider adapter.

### 4.10 `conversations`

| Column | Type | Constraints |
|---|---|---|
| `id` | TEXT | PK |
| `title` | TEXT | NULL |
| `created_at_utc` | TEXT | NOT NULL |
| `updated_at_utc` | TEXT | NOT NULL |
| `retention_mode` | TEXT | NOT NULL: `session_only`, `local_history` |

### 4.11 `conversation_messages`

| Column | Type | Constraints |
|---|---|---|
| `id` | TEXT | PK |
| `conversation_id` | TEXT | FK → conversations.id, cascade delete |
| `role` | TEXT | NOT NULL: `user`, `assistant`, `system_summary` |
| `content` | TEXT | NOT NULL |
| `provider_id` | TEXT | NULL |
| `created_at_utc` | TEXT | NOT NULL |
| `metadata_json` | TEXT | NULL, non-secret and validated |

Conversation persistence is user-controlled. Raw audio is not stored in this table. If local history is disabled, messages must not be persisted beyond the active session.

### 4.12 `sync_accounts`

| Column | Type | Constraints |
|---|---|---|
| `id` | TEXT | PK |
| `provider` | TEXT | NOT NULL |
| `account_label` | TEXT | NULL |
| `status` | TEXT | NOT NULL |
| `created_at_utc` | TEXT | NOT NULL |
| `updated_at_utc` | TEXT | NOT NULL |

No access token or refresh token is stored here.

### 4.13 `sync_outbox`

| Column | Type | Constraints |
|---|---|---|
| `id` | TEXT | PK |
| `account_id` | TEXT | FK → sync_accounts.id |
| `aggregate_type` | TEXT | NOT NULL |
| `aggregate_id` | TEXT | NOT NULL |
| `operation` | TEXT | NOT NULL |
| `payload_json` | TEXT | NOT NULL |
| `idempotency_key` | TEXT | NOT NULL, unique |
| `status` | TEXT | NOT NULL: `pending`, `processing`, `succeeded`, `failed` |
| `attempt_count` | INTEGER | NOT NULL, default 0 |
| `next_attempt_at_utc` | TEXT | NULL |
| `last_error_code` | TEXT | NULL |
| `created_at_utc` | TEXT | NOT NULL |
| `updated_at_utc` | TEXT | NOT NULL |

Do not put credentials in `payload_json`. Payloads should be minimized and redacted from logs.

### 4.14 `sync_cursors`

| Column | Type | Constraints |
|---|---|---|
| `account_id` | TEXT | FK → sync_accounts.id |
| `resource_type` | TEXT | NOT NULL |
| `cursor_value` | TEXT | NOT NULL |
| `updated_at_utc` | TEXT | NOT NULL |

Primary key: `(account_id, resource_type)`. Cursor values may be opaque provider tokens and must be treated as sensitive operational data.

## 5. Time and calendar semantics

- Persist instants in UTC.
- Persist an IANA time-zone ID for user intent and recurrence.
- Store all-day events as local dates with an exclusive end date.
- A recurring reminder is defined in local wall-clock time plus a time-zone ID; each occurrence is resolved to a UTC instant.
- Daylight-saving gaps: default policy is to move to the next valid local time, unless user settings or a future explicit policy says otherwise.
- Daylight-saving overlaps: default policy is the earlier offset; the UI should allow correction for ambiguous high-impact events.
- Never parse Persian calendar text in the database layer. Convert user-facing calendar representations in Application services and persist canonical dates/instants.

## 6. Migration policy

- Migrations are immutable once released.
- Each migration has a monotonically increasing version and deterministic name.
- Run migrations inside a transaction where SQLite permits.
- Back up the database before destructive or complex migrations.
- Test migrations from every supported prior schema version.
- If migration fails, preserve the original database and provide a recovery diagnostic.
- Do not silently drop unknown columns or user data.
- Use forward migrations; downgrade is not assumed to be safe.

## 7. Transaction and concurrency policy

- Use short transactions.
- Use optimistic concurrency via `row_version` for mutable aggregates.
- Use a single application-owned write coordination strategy.
- Avoid long-running network calls inside database transactions.
- Write local changes first; enqueue external sync in the same transaction through `sync_outbox`.
- Use idempotency keys for operations that may be retried.
- Notification delivery must be idempotent using `delivery_key`.

## 8. Backup and recovery

- Provide a consistent SQLite backup mechanism using SQLite's backup API or a safe checkpoint/close procedure.
- Never copy an actively written database file naïvely as the only backup strategy.
- Include schema version and app version in backup metadata.
- Restore must validate integrity (`PRAGMA integrity_check`) and schema compatibility.
- Backups are local by default; cloud backup is a separate opt-in feature.
- Provide user-visible export and delete controls for stored conversation history.

## 9. Retention and deletion

- User can disable conversation history.
- Deleting a conversation cascades its messages.
- Deleting a task or event detaches related reminders according to the foreign-key policy; the Application layer then asks whether to keep or cancel those reminders where appropriate.
- Provider disconnect must remove credentials from the OS secret store and mark sync account disconnected.
- Data export should use a documented, versioned format.

## 10. SQL baseline

The following is representative, not a complete migration script. The implementation MUST add CHECK constraints and indexes as described above.

```sql
PRAGMA foreign_keys = ON;

CREATE TABLE schema_migrations (
    version INTEGER PRIMARY KEY,
    name TEXT NOT NULL,
    applied_at_utc TEXT NOT NULL
);

CREATE TABLE tasks (
    id TEXT PRIMARY KEY,
    title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 300),
    description TEXT NULL,
    status TEXT NOT NULL CHECK(status IN ('open', 'completed', 'cancelled')),
    priority INTEGER NOT NULL DEFAULT 0,
    due_at_utc TEXT NULL,
    due_time_zone TEXT NULL,
    completed_at_utc TEXT NULL,
    created_at_utc TEXT NOT NULL,
    updated_at_utc TEXT NOT NULL,
    row_version INTEGER NOT NULL DEFAULT 1
);

CREATE INDEX ix_tasks_status_due ON tasks(status, due_at_utc);

CREATE TABLE calendar_events (
    id TEXT PRIMARY KEY,
    title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 300),
    description TEXT NULL,
    location TEXT NULL,
    start_at_utc TEXT NOT NULL,
    end_at_utc TEXT NOT NULL,
    time_zone TEXT NOT NULL,
    is_all_day INTEGER NOT NULL DEFAULT 0 CHECK(is_all_day IN (0, 1)),
    all_day_start_date TEXT NULL,
    all_day_end_date_exclusive TEXT NULL,
    status TEXT NOT NULL CHECK(status IN ('active', 'cancelled')),
    source TEXT NOT NULL CHECK(source IN ('local', 'google')),
    external_provider TEXT NULL,
    external_event_id TEXT NULL,
    created_at_utc TEXT NOT NULL,
    updated_at_utc TEXT NOT NULL,
    row_version INTEGER NOT NULL DEFAULT 1,
    CHECK(is_all_day = 0 OR
          (all_day_start_date IS NOT NULL AND all_day_end_date_exclusive IS NOT NULL)),
    CHECK(is_all_day = 1 OR end_at_utc > start_at_utc)
);

CREATE UNIQUE INDEX ux_events_external
ON calendar_events(external_provider, external_event_id)
WHERE external_provider IS NOT NULL AND external_event_id IS NOT NULL;
```

## 11. Items requiring ADR before implementation

- Exact recurrence serialization format (RFC 5545 subset vs internal JSON schema).
- Whether calendar events and tasks share a common `reminders` relation or remain separate.
- Full-text search implementation and Persian tokenization.
- Cloud sync conflict resolution and encryption/key recovery.
- Whether conversation messages are encrypted at rest.
- Database encryption requirement and platform/library trade-offs.
