using System.Globalization;
using Assistant.Application;
using Assistant.Domain;
using Microsoft.Data.Sqlite;

namespace Assistant.Infrastructure;

public sealed class SqliteCoreStore : ICoreStore
{
    private readonly string connectionString;

    public SqliteCoreStore(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath)) throw new ArgumentException("A database path is required.", nameof(databasePath));
        connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadWriteCreate, ForeignKeys = true, DefaultTimeout = 5 }.ToString();
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var journal = connection.CreateCommand();
        journal.CommandText = "PRAGMA journal_mode=WAL;";
        await journal.ExecuteNonQueryAsync(cancellationToken);
        await using var transaction = connection.BeginTransaction();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "CREATE TABLE IF NOT EXISTS schema_migrations (version INTEGER PRIMARY KEY, name TEXT NOT NULL, applied_at_utc TEXT NOT NULL); SELECT COALESCE(MAX(version), 0) FROM schema_migrations;";
        var version = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        if (version > 2) throw new InvalidOperationException("The database schema is newer than this application supports.");
        if (version == 0)
        {
            command.CommandText = MigrationOne;
            await command.ExecuteNonQueryAsync(cancellationToken);
            command.CommandText = "INSERT INTO schema_migrations(version, name, applied_at_utc) VALUES (1, 'initial_core', $now)";
            command.Parameters.AddWithValue("$now", Format(DateTimeOffset.UtcNow));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        if (version < 2)
        {
            if (version == 1)
            {
                var databasePath = new SqliteConnectionStringBuilder(connectionString).DataSource;
                if (databasePath == ":memory:") throw new InvalidOperationException("An in-memory database cannot be backed up before migration.");
                new SqliteDatabaseBackup().CreateBackup(databasePath, $"{databasePath}.pre-v2-{Guid.NewGuid():N}.backup");
            }
            command.CommandText = MigrationTwo;
            await command.ExecuteNonQueryAsync(cancellationToken);
            command.CommandText = "INSERT INTO schema_migrations(version, name, applied_at_utc) VALUES (2, 'all_day_and_recurrence', $applied)";
            command.Parameters.AddWithValue("$applied", Format(DateTimeOffset.UtcNow));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken token)
    {
        var connection = new SqliteConnection(connectionString);
        try { await connection.OpenAsync(token); return connection; }
        catch { await connection.DisposeAsync(); throw; }
    }

    public Task InsertTaskAsync(TaskItem item, CancellationToken token = default) => ExecuteAsync(
        "INSERT INTO tasks(id,title,description,status,due_at_utc,due_time_zone,completed_at_utc,created_at_utc,updated_at_utc,row_version) VALUES($id,$title,$description,$status,$due,$zone,$completed,$created,$updated,$version)", TaskParameters(item), false, token);

    public Task UpdateTaskAsync(TaskItem item, CancellationToken token = default) => ExecuteAsync(
        "UPDATE tasks SET title=$title,description=$description,status=$status,due_at_utc=$due,due_time_zone=$zone,completed_at_utc=$completed,updated_at_utc=$updated,row_version=$version WHERE id=$id AND row_version=$previous", TaskParameters(item), true, token);

    public async Task<TaskItem?> GetTaskAsync(Guid id, CancellationToken token = default) => (await QueryAsync("SELECT * FROM tasks WHERE id=$id", id, ReadTask, token)).SingleOrDefault();
    public Task<IReadOnlyList<TaskItem>> GetTasksAsync(CancellationToken token = default) => QueryAsync("SELECT * FROM tasks ORDER BY created_at_utc,id", null, ReadTask, token);

    public Task InsertEventAsync(CalendarEvent item, CancellationToken token = default) => ExecuteAsync(
        "INSERT INTO calendar_events(id,title,start_at_utc,end_at_utc,time_zone,is_all_day,all_day_start_date,all_day_end_date_exclusive,status,created_at_utc,updated_at_utc,row_version) VALUES($id,$title,$start,$end,$zone,$all_day,$start_date,$end_date,$status,$created,$updated,$version)", EventParameters(item), false, token);

    public Task UpdateEventAsync(CalendarEvent item, CancellationToken token = default) => ExecuteAsync(
        "UPDATE calendar_events SET title=$title,start_at_utc=$start,end_at_utc=$end,time_zone=$zone,is_all_day=$all_day,all_day_start_date=$start_date,all_day_end_date_exclusive=$end_date,status=$status,updated_at_utc=$updated,row_version=$version WHERE id=$id AND row_version=$previous", EventParameters(item), true, token);

    public async Task<CalendarEvent?> GetEventAsync(Guid id, CancellationToken token = default) => (await QueryAsync("SELECT * FROM calendar_events WHERE id=$id", id, ReadEvent, token)).SingleOrDefault();
    public Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(CancellationToken token = default) => QueryAsync("SELECT * FROM calendar_events ORDER BY start_at_utc,id", null, ReadEvent, token);

    public Task InsertReminderAsync(Reminder item, CancellationToken token = default) => ExecuteAsync(
        "INSERT INTO reminders(id,title,task_id,event_id,due_at_utc,time_zone,recurrence_rule,status,delivery_key,created_at_utc,updated_at_utc,row_version) VALUES($id,$title,$task,$event,$due,$zone,$recurrence,$status,$delivery,$created,$updated,$version)", ReminderParameters(item), false, token);

    public Task UpdateReminderAsync(Reminder item, CancellationToken token = default) => ExecuteAsync(
        "UPDATE reminders SET title=$title,task_id=$task,event_id=$event,due_at_utc=$due,time_zone=$zone,recurrence_rule=$recurrence,status=$status,delivery_key=$delivery,updated_at_utc=$updated,row_version=$version WHERE id=$id AND row_version=$previous", ReminderParameters(item), true, token);

    public async Task<Reminder?> GetReminderAsync(Guid id, CancellationToken token = default) => (await QueryAsync("SELECT * FROM reminders WHERE id=$id", id, ReadReminder, token)).SingleOrDefault();
    public Task<IReadOnlyList<Reminder>> GetPendingRemindersAsync(CancellationToken token = default) => QueryAsync("SELECT * FROM reminders WHERE status IN ('scheduled','fired') ORDER BY due_at_utc,id", null, ReadReminder, token);

    private async Task ExecuteAsync(string sql, Dictionary<string, object?> parameters, bool requireMatch, CancellationToken token)
    {
        await using var connection = await OpenAsync(token);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        var affected = await command.ExecuteNonQueryAsync(token);
        if (requireMatch && affected != 1) throw new InvalidOperationException("The record was changed or removed by another operation.");
    }

    private async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, Guid? id, Func<SqliteDataReader, T> map, CancellationToken token)
    {
        await using var connection = await OpenAsync(token);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        if (id is not null) command.Parameters.AddWithValue("$id", id.Value.ToString());
        await using var reader = await command.ExecuteReaderAsync(token);
        var items = new List<T>();
        while (await reader.ReadAsync(token)) items.Add(map(reader));
        return items;
    }

    private static string Format(DateTimeOffset value) => value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    private static DateTimeOffset ReadTime(SqliteDataReader reader, string name) => DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal(name)), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    private static string? ReadNullable(SqliteDataReader reader, string name) => reader.IsDBNull(reader.GetOrdinal(name)) ? null : reader.GetString(reader.GetOrdinal(name));
    private static DateTimeOffset? ReadOptionalTime(SqliteDataReader reader, string name) => ReadNullable(reader, name) is null ? null : ReadTime(reader, name);
    private static Guid? ReadOptionalId(SqliteDataReader reader, string name) => ReadNullable(reader, name) is { } value ? Guid.Parse(value) : null;
    private static long Version(SqliteDataReader reader) => reader.GetInt64(reader.GetOrdinal("row_version"));
    private static string Get(SqliteDataReader reader, string name) => reader.GetString(reader.GetOrdinal(name));
    private static TaskItem ReadTask(SqliteDataReader reader) => new(Guid.Parse(Get(reader, "id")), Get(reader, "title"), ReadNullable(reader, "description"), Get(reader, "status"), ReadOptionalTime(reader, "due_at_utc"), ReadNullable(reader, "due_time_zone"), ReadOptionalTime(reader, "completed_at_utc"), ReadTime(reader, "created_at_utc"), ReadTime(reader, "updated_at_utc"), Version(reader));
    private static CalendarEvent ReadEvent(SqliteDataReader reader) => new(Guid.Parse(Get(reader, "id")), Get(reader, "title"), ReadTime(reader, "start_at_utc"), ReadTime(reader, "end_at_utc"), Get(reader, "time_zone"), Get(reader, "status"), ReadTime(reader, "created_at_utc"), ReadTime(reader, "updated_at_utc"), Version(reader), ReadNullable(reader, "all_day_start_date") is { } start ? DateOnly.ParseExact(start, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null, ReadNullable(reader, "all_day_end_date_exclusive") is { } end ? DateOnly.ParseExact(end, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null);
    private static Reminder ReadReminder(SqliteDataReader reader) => new(Guid.Parse(Get(reader, "id")), Get(reader, "title"), ReadOptionalId(reader, "task_id"), ReadOptionalId(reader, "event_id"), ReadTime(reader, "due_at_utc"), Get(reader, "time_zone"), Get(reader, "status"), Get(reader, "delivery_key"), ReadTime(reader, "created_at_utc"), ReadTime(reader, "updated_at_utc"), Version(reader), ReadNullable(reader, "recurrence_rule") is { } recurrence ? RecurrenceRule.Parse(recurrence) : null);

    private static Dictionary<string, object?> Common(Guid id, string title, string status, DateTimeOffset created, DateTimeOffset updated, long version) => new()
    { ["$id"] = id.ToString(), ["$title"] = title, ["$status"] = status, ["$created"] = Format(created), ["$updated"] = Format(updated), ["$version"] = version, ["$previous"] = version - 1 };

    private static Dictionary<string, object?> TaskParameters(TaskItem item)
    {
        var values = Common(item.Id, item.Title, item.Status, item.CreatedAtUtc, item.UpdatedAtUtc, item.RowVersion);
        values["$description"] = item.Description; values["$due"] = item.DueAtUtc is { } due ? Format(due) : null;
        values["$zone"] = item.DueTimeZone; values["$completed"] = item.CompletedAtUtc is { } completed ? Format(completed) : null;
        return values;
    }

    private static Dictionary<string, object?> EventParameters(CalendarEvent item)
    {
        var values = Common(item.Id, item.Title, item.Status, item.CreatedAtUtc, item.UpdatedAtUtc, item.RowVersion);
        values["$start"] = Format(item.StartAtUtc); values["$end"] = Format(item.EndAtUtc); values["$zone"] = item.TimeZone;
        values["$all_day"] = item.IsAllDay ? 1 : 0; values["$start_date"] = item.AllDayStartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); values["$end_date"] = item.AllDayEndDateExclusive?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return values;
    }

    private static Dictionary<string, object?> ReminderParameters(Reminder item)
    {
        var values = Common(item.Id, item.Title, item.Status, item.CreatedAtUtc, item.UpdatedAtUtc, item.RowVersion);
        values["$task"] = item.TaskId?.ToString(); values["$event"] = item.EventId?.ToString(); values["$due"] = Format(item.DueAtUtc);
        values["$zone"] = item.TimeZone; values["$delivery"] = item.DeliveryKey; values["$recurrence"] = item.Recurrence?.Serialize();
        return values;
    }

    private const string MigrationOne = """
        CREATE TABLE tasks (
          id TEXT PRIMARY KEY, title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 300), description TEXT,
          status TEXT NOT NULL CHECK(status IN ('open','completed','cancelled')), priority INTEGER NOT NULL DEFAULT 0,
          due_at_utc TEXT, due_time_zone TEXT, completed_at_utc TEXT, created_at_utc TEXT NOT NULL,
          updated_at_utc TEXT NOT NULL, row_version INTEGER NOT NULL CHECK(row_version > 0),
          CHECK((due_at_utc IS NULL) = (due_time_zone IS NULL)),
          CHECK((status = 'completed') = (completed_at_utc IS NOT NULL))
        );
        CREATE INDEX ix_tasks_status_due ON tasks(status,due_at_utc);
        CREATE INDEX ix_tasks_updated ON tasks(updated_at_utc);
        CREATE TABLE calendar_events (
          id TEXT PRIMARY KEY, title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 300), description TEXT, location TEXT,
          start_at_utc TEXT NOT NULL, end_at_utc TEXT NOT NULL CHECK(end_at_utc > start_at_utc), time_zone TEXT NOT NULL,
          is_all_day INTEGER NOT NULL DEFAULT 0 CHECK(is_all_day = 0), all_day_start_date TEXT, all_day_end_date_exclusive TEXT,
          status TEXT NOT NULL CHECK(status IN ('active','cancelled')), source TEXT NOT NULL DEFAULT 'local' CHECK(source = 'local'),
          external_provider TEXT, external_event_id TEXT, created_at_utc TEXT NOT NULL, updated_at_utc TEXT NOT NULL,
          row_version INTEGER NOT NULL CHECK(row_version > 0)
        );
        CREATE INDEX ix_events_range ON calendar_events(start_at_utc,end_at_utc);
        CREATE INDEX ix_events_updated ON calendar_events(updated_at_utc);
        CREATE UNIQUE INDEX ux_events_external ON calendar_events(external_provider,external_event_id) WHERE external_provider IS NOT NULL AND external_event_id IS NOT NULL;
        CREATE TABLE reminders (
          id TEXT PRIMARY KEY, title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 300), message TEXT,
          task_id TEXT REFERENCES tasks(id) ON DELETE SET NULL, event_id TEXT REFERENCES calendar_events(id) ON DELETE SET NULL,
          due_at_utc TEXT NOT NULL, time_zone TEXT NOT NULL, recurrence_rule TEXT CHECK(recurrence_rule IS NULL),
          status TEXT NOT NULL CHECK(status IN ('scheduled','fired','dismissed','cancelled')), snoozed_until_utc TEXT,
          last_fired_at_utc TEXT, delivery_key TEXT NOT NULL UNIQUE, created_at_utc TEXT NOT NULL,
          updated_at_utc TEXT NOT NULL, row_version INTEGER NOT NULL CHECK(row_version > 0),
          CHECK(task_id IS NULL OR event_id IS NULL)
        );
        CREATE INDEX ix_reminders_status_due ON reminders(status,due_at_utc);
        CREATE INDEX ix_reminders_snooze ON reminders(snoozed_until_utc);
        """;

    private const string MigrationTwo = """
        ALTER TABLE reminders RENAME TO reminders_v1;
        ALTER TABLE calendar_events RENAME TO calendar_events_v1;
        CREATE TABLE calendar_events (
          id TEXT PRIMARY KEY, title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 300), description TEXT, location TEXT,
          start_at_utc TEXT NOT NULL, end_at_utc TEXT NOT NULL CHECK(end_at_utc > start_at_utc), time_zone TEXT NOT NULL,
          is_all_day INTEGER NOT NULL DEFAULT 0 CHECK(is_all_day IN (0,1)), all_day_start_date TEXT, all_day_end_date_exclusive TEXT,
          status TEXT NOT NULL CHECK(status IN ('active','cancelled')), source TEXT NOT NULL DEFAULT 'local' CHECK(source = 'local'),
          external_provider TEXT, external_event_id TEXT, created_at_utc TEXT NOT NULL, updated_at_utc TEXT NOT NULL,
          row_version INTEGER NOT NULL CHECK(row_version > 0),
          CHECK((is_all_day=0 AND all_day_start_date IS NULL AND all_day_end_date_exclusive IS NULL) OR
                (is_all_day=1 AND all_day_start_date IS NOT NULL AND all_day_end_date_exclusive IS NOT NULL AND all_day_end_date_exclusive > all_day_start_date))
        );
        INSERT INTO calendar_events SELECT * FROM calendar_events_v1;
        CREATE TABLE reminders (
          id TEXT PRIMARY KEY, title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 300), message TEXT,
          task_id TEXT REFERENCES tasks(id) ON DELETE SET NULL, event_id TEXT REFERENCES calendar_events(id) ON DELETE SET NULL,
          due_at_utc TEXT NOT NULL, time_zone TEXT NOT NULL, recurrence_rule TEXT,
          status TEXT NOT NULL CHECK(status IN ('scheduled','fired','dismissed','cancelled')), snoozed_until_utc TEXT,
          last_fired_at_utc TEXT, delivery_key TEXT NOT NULL UNIQUE, created_at_utc TEXT NOT NULL,
          updated_at_utc TEXT NOT NULL, row_version INTEGER NOT NULL CHECK(row_version > 0), CHECK(task_id IS NULL OR event_id IS NULL)
        );
        INSERT INTO reminders SELECT * FROM reminders_v1;
        DROP TABLE reminders_v1;
        DROP TABLE calendar_events_v1;
        CREATE INDEX ix_events_range ON calendar_events(start_at_utc,end_at_utc);
        CREATE INDEX ix_events_updated ON calendar_events(updated_at_utc);
        CREATE UNIQUE INDEX ux_events_external ON calendar_events(external_provider,external_event_id) WHERE external_provider IS NOT NULL AND external_event_id IS NOT NULL;
        CREATE INDEX ix_reminders_status_due ON reminders(status,due_at_utc);
        CREATE INDEX ix_reminders_snooze ON reminders(snoozed_until_utc);
        """;
}
