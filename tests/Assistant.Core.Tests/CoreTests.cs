using Assistant.Application;
using Assistant.Domain;
using Assistant.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Assistant.Core.Tests;

public sealed class CoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "aether-tests", Guid.NewGuid().ToString());
    private string DatabasePath => Path.Combine(directory, "assistant.db");

    public CoreTests() => Directory.CreateDirectory(directory);

    [Fact]
    public async Task CoreOperationsSurviveRestart()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var service = new CoreService(store);
        var due = new DateTimeOffset(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
        var task = await service.CreateTaskAsync("گزارش", "توضیح", due, "Asia/Tehran");
        var calendarEvent = await service.CreateEventAsync("جلسه", due, due.AddHours(1), "Asia/Tehran");
        var reminder = await service.CreateReminderAsync("یادآوری", due, "Asia/Tehran", taskId: task.Id);
        await service.UpdateTaskAsync(task.Id, "گزارش نهایی", "توضیح", due, "Asia/Tehran");
        await service.CompleteTaskAsync(task.Id);
        await service.UpdateEventAsync(calendarEvent.Id, "جلسه جدید", due, due.AddHours(2), "Asia/Tehran");
        await service.CancelEventAsync(calendarEvent.Id);

        var restarted = new SqliteCoreStore(DatabasePath);
        await restarted.InitializeAsync();
        var recovered = new CoreService(restarted);
        Assert.Equal("completed", (await recovered.GetTaskAsync(task.Id))!.Status);
        Assert.Equal("گزارش نهایی", (await recovered.GetTasksAsync()).Single().Title);
        Assert.Equal("cancelled", (await recovered.GetEventAsync(calendarEvent.Id))!.Status);
        Assert.Single(await recovered.GetEventsAsync());
        var pending = Assert.Single(await recovered.GetPendingRemindersAsync());
        Assert.Equal(reminder.Id, pending.Id);
        Assert.Equal(task.Id, pending.TaskId);
        Assert.Equal(due, pending.DueAtUtc);
        var rescheduled = await recovered.RescheduleReminderAsync(reminder.Id, due.AddDays(1), "Asia/Tehran");
        Assert.NotEqual(reminder.DeliveryKey, rescheduled.DeliveryKey);
        await recovered.DismissReminderAsync(reminder.Id);
        Assert.Empty(await recovered.GetPendingRemindersAsync());
    }

    [Fact]
    public void InvalidTimesAndTransitionsAreRejected()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Throws<ArgumentException>(() => CalendarEvent.Create("Meeting", now, now, "UTC"));
        Assert.Throws<ArgumentException>(() => TaskItem.Create(" "));
        Assert.Throws<ArgumentException>(() => TaskItem.Create("Task", dueAtUtc: now));
        Assert.Throws<ArgumentException>(() => Reminder.Create("Reminder", now, "invalid"));
        Assert.Throws<ArgumentException>(() => Reminder.Create("Reminder", now, "UTC", Guid.NewGuid(), Guid.NewGuid()));
        Assert.Throws<InvalidOperationException>(() => TaskItem.Create("Task").Complete().Complete());
        Assert.Throws<InvalidOperationException>(() => CalendarEvent.Create("Meeting", now, now.AddHours(1), "UTC").Cancel().Cancel());
        Assert.Throws<InvalidOperationException>(() => Reminder.Create("Reminder", now, "UTC").Dismiss().Reschedule(now, "UTC"));
    }

    [Fact]
    public async Task ForeignKeysAndOptimisticConcurrencyAreEnforced()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var service = new CoreService(store);
        await Assert.ThrowsAsync<SqliteException>(() => service.CreateReminderAsync("Invalid", DateTimeOffset.UtcNow, "UTC", taskId: Guid.NewGuid()));
        var task = await service.CreateTaskAsync("Task");
        var first = (await service.GetTaskAsync(task.Id))!;
        var second = (await service.GetTaskAsync(task.Id))!;
        await store.UpdateTaskAsync(first.Update("First", null, null, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.UpdateTaskAsync(second.Update("Stale", null, null, null)));
        Assert.Equal("First", (await service.GetTaskAsync(task.Id))!.Title);
    }

    [Fact]
    public async Task MigrationIsIdempotentAndRejectsNewerVersions()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        await store.InitializeAsync();
        await using var connection = new SqliteConnection($"Data Source={DatabasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM schema_migrations";
        Assert.Equal(1L, (long)(await command.ExecuteScalarAsync())!);
        command.CommandText = "INSERT INTO schema_migrations VALUES(2, 'future', '2027-01-01T00:00:00Z')";
        await command.ExecuteNonQueryAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.InitializeAsync());
    }

    [Fact]
    public async Task FailedMigrationRollsBackAndPreservesExistingData()
    {
        await using var connection = new SqliteConnection($"Data Source={DatabasePath}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE tasks (marker TEXT); INSERT INTO tasks VALUES ('preserve');";
        await command.ExecuteNonQueryAsync();
        var store = new SqliteCoreStore(DatabasePath);
        await Assert.ThrowsAsync<SqliteException>(() => store.InitializeAsync());
        command.CommandText = "SELECT marker FROM tasks";
        Assert.Equal("preserve", await command.ExecuteScalarAsync());
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='schema_migrations'";
        Assert.Equal(0L, (long)(await command.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task TaskAndReminderCancellationPersist()
    {
        var store = new SqliteCoreStore(DatabasePath);
        await store.InitializeAsync();
        var service = new CoreService(store);
        var task = await service.CreateTaskAsync("Task");
        var reminder = await service.CreateReminderAsync("Reminder", DateTimeOffset.UtcNow, "UTC");
        await service.CancelTaskAsync(task.Id);
        await service.CancelReminderAsync(reminder.Id);
        Assert.Equal("cancelled", (await service.GetTaskAsync(task.Id))!.Status);
        Assert.Equal("cancelled", (await service.GetReminderAsync(reminder.Id))!.Status);
        Assert.Empty(await service.GetPendingRemindersAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CompleteTaskAsync(task.Id));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
