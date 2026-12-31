using Assistant.Application;
using Assistant.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Assistant.Core.Tests;

public sealed class ReminderSchedulerTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "aether-scheduler-tests", Guid.NewGuid().ToString());
    private readonly DateTimeOffset now = new(2027, 1, 3, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DueOneTimeReminderIsPersistedAndNotRepeatedAfterRestart()
    {
        Directory.CreateDirectory(directory);
        var store = new SqliteCoreStore(Path.Combine(directory, "aether.db"));
        await store.InitializeAsync();
        var service = new CoreService(store);
        var due = await service.CreateReminderAsync("Due", now.AddMinutes(-1), "UTC");
        await service.CreateReminderAsync("Future", now.AddMinutes(1), "UTC");
        var cancelled = await service.CreateReminderAsync("Cancelled", now.AddMinutes(-1), "UTC");
        await service.CancelReminderAsync(cancelled.Id);
        var delivered = new List<Guid>();
        Task Notify(Assistant.Domain.Reminder reminder) { delivered.Add(reminder.Id); return Task.CompletedTask; }
        var scheduler = new ReminderScheduler(store, Notify, new FixedTimeProvider(now));
        Assert.Equal(1, await scheduler.ProcessDueAsync());
        Assert.Equal("fired", (await service.GetReminderAsync(due.Id))!.Status);
        var restarted = new ReminderScheduler(new SqliteCoreStore(Path.Combine(directory, "aether.db")), Notify, new FixedTimeProvider(now));
        Assert.Equal(0, await restarted.ProcessDueAsync());
        Assert.Equal(new[] { due.Id }, delivered);
        await service.CompleteReminderOccurrenceAsync(due.Id);
        Assert.Equal("dismissed", (await service.GetReminderAsync(due.Id))!.Status);
    }

    [Fact]
    public async Task RecurringReminderAdvancesPastMissedOccurrencesAndRetriesFailedDelivery()
    {
        Directory.CreateDirectory(directory);
        var store = new SqliteCoreStore(Path.Combine(directory, "aether.db"));
        await store.InitializeAsync();
        var service = new CoreService(store);
        var reminder = await service.CreateRecurringReminderAsync("Daily", new DateOnly(2027, 1, 1), new TimeOnly(9, 0), "UTC", "daily");
        var failures = new ReminderScheduler(store, _ => throw new InvalidOperationException("notification failed"), new FixedTimeProvider(now));
        await Assert.ThrowsAsync<InvalidOperationException>(() => failures.ProcessDueAsync());
        Assert.Equal(reminder.DeliveryKey, (await service.GetReminderAsync(reminder.Id))!.DeliveryKey);
        var scheduler = new ReminderScheduler(store, _ => Task.CompletedTask, new FixedTimeProvider(now));
        Assert.Equal(1, await scheduler.ProcessDueAsync());
        var next = (await service.GetReminderAsync(reminder.Id))!;
        Assert.Equal(now.AddDays(1), next.DueAtUtc);
        Assert.NotEqual(reminder.DeliveryKey, next.DeliveryKey);
        Assert.Equal(0, await scheduler.ProcessDueAsync());
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }

    private sealed class FixedTimeProvider(DateTimeOffset value) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
