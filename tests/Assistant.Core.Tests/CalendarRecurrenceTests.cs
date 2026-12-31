using System.Reflection;
using Assistant.Application;
using Assistant.Domain;
using Assistant.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Assistant.Core.Tests;

public sealed class CalendarRecurrenceTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "aether-calendar-tests", Guid.NewGuid().ToString());
    private string DatabasePath => Path.Combine(directory, "assistant.db");

    public CalendarRecurrenceTests() => Directory.CreateDirectory(directory);

    [Fact]
    public async Task AllDayEventsAndRecurringRemindersSurviveRestart()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var service = new CoreService(store);
        var calendarEvent = await service.CreateAllDayEventAsync("Holiday", new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 3), "Asia/Tehran");
        var reminder = await service.CreateRecurringReminderAsync("Daily", new DateOnly(2027, 3, 1), new TimeOnly(9, 30), "Asia/Tehran", "daily");
        var restarted = new CoreService(new SqliteCoreStore(DatabasePath));
        var loadedEvent = (await restarted.GetEventAsync(calendarEvent.Id))!;
        Assert.True(loadedEvent.IsAllDay);
        Assert.Equal(new DateOnly(2027, 3, 1), loadedEvent.AllDayStartDate);
        Assert.Equal(new DateOnly(2027, 3, 3), loadedEvent.AllDayEndDateExclusive);
        var next = await restarted.CompleteReminderOccurrenceAsync(reminder.Id);
        Assert.Equal("daily", next.Recurrence!.Frequency);
        Assert.NotEqual(reminder.DeliveryKey, next.DeliveryKey);
        Assert.Equal(new DateTimeOffset(2027, 3, 2, 6, 0, 0, TimeSpan.Zero), next.DueAtUtc);
        Assert.Equal(next.DueAtUtc, (await restarted.GetReminderAsync(reminder.Id))!.DueAtUtc);
        var cancelled = await restarted.CancelEventAsync(calendarEvent.Id);
        Assert.Equal(loadedEvent.AllDayStartDate, cancelled.AllDayStartDate);
    }

    [Fact]
    public void RecurrencePreservesWallTimeAcrossDstTransitions()
    {
        const string zone = "America/New_York";
        var rule = new RecurrenceRule("daily", new TimeOnly(2, 30));
        var first = LocalTime.Resolve(new DateTime(2024, 3, 9, 2, 30, 0), zone);
        var gap = rule.Next(first, zone);
        Assert.Equal(new DateTimeOffset(2024, 3, 10, 7, 0, 0, TimeSpan.Zero), gap);
        Assert.Equal(new DateTimeOffset(2024, 3, 11, 6, 30, 0, TimeSpan.Zero), rule.Next(gap, zone));
        Assert.Equal(new DateTimeOffset(2024, 11, 3, 5, 30, 0, TimeSpan.Zero), LocalTime.Resolve(new DateTime(2024, 11, 3, 1, 30, 0), zone));
        var weekly = new RecurrenceRule("weekly", new TimeOnly(9, 0));
        var prior = LocalTime.Resolve(new DateTime(2024, 3, 4, 9, 0, 0), zone);
        Assert.Equal(new DateTimeOffset(2024, 3, 11, 13, 0, 0, TimeSpan.Zero), weekly.Next(prior, zone));
        Assert.Equal(rule, RecurrenceRule.Parse(rule.Serialize()));
        Assert.Throws<ArgumentException>(() => RecurrenceRule.Parse("{\"frequency\":\"monthly\",\"local_time\":\"09:00:00.0000000\"}"));
        Assert.Throws<ArgumentException>(() => CalendarEvent.CreateAllDay("Invalid", new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1), "UTC"));
    }

    [Fact]
    public async Task VersionOneMigrationPreservesEventsAndReminderReferencesAndBacksUp()
    {
        var eventId = Guid.NewGuid();
        var reminderId = Guid.NewGuid();
        var migration = (string)typeof(SqliteCoreStore).GetField("MigrationOne", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!;
        await using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA foreign_keys=ON; CREATE TABLE schema_migrations(version INTEGER PRIMARY KEY,name TEXT NOT NULL,applied_at_utc TEXT NOT NULL);" + migration + "INSERT INTO schema_migrations VALUES(1,'initial_core','2027-01-01T00:00:00Z');";
            await command.ExecuteNonQueryAsync();
            command.CommandText = "INSERT INTO calendar_events(id,title,start_at_utc,end_at_utc,time_zone,status,created_at_utc,updated_at_utc,row_version) VALUES($event,'Event','2027-01-01T00:00:00.0000000+00:00','2027-01-01T01:00:00.0000000+00:00','UTC','active','2027-01-01T00:00:00.0000000+00:00','2027-01-01T00:00:00.0000000+00:00',1); INSERT INTO reminders(id,title,event_id,due_at_utc,time_zone,status,delivery_key,created_at_utc,updated_at_utc,row_version) VALUES($reminder,'Reminder',$event,'2027-01-01T00:00:00.0000000+00:00','UTC','scheduled','key','2027-01-01T00:00:00.0000000+00:00','2027-01-01T00:00:00.0000000+00:00',1)";
            command.Parameters.AddWithValue("$event", eventId.ToString());
            command.Parameters.AddWithValue("$reminder", reminderId.ToString());
            await command.ExecuteNonQueryAsync();
        }
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        Assert.Equal(eventId, (await store.GetReminderAsync(reminderId))!.EventId);
        Assert.NotNull(await store.GetEventAsync(eventId));
        var backup = Assert.Single(Directory.GetFiles(directory, "*.pre-v2-*.backup"));
        var restoredPath = Path.Combine(directory, "restored.db");
        new SqliteDatabaseBackup().RestoreToNewDatabase(backup, restoredPath);
        var restored = new SqliteCoreStore(restoredPath);
        await restored.InitializeAsync();
        Assert.Equal(eventId, (await restored.GetReminderAsync(reminderId))!.EventId);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
