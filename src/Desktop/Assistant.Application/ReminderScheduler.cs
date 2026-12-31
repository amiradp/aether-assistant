using Assistant.Domain;

namespace Assistant.Application;

public sealed class ReminderScheduler(ICoreStore store, Func<Reminder, Task> notify, TimeProvider? clock = null)
{
    private readonly TimeProvider clock = clock ?? TimeProvider.System;

    public async Task<int> ProcessDueAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var count = 0;
        foreach (var candidate in await store.GetPendingRemindersAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (candidate.Status != "scheduled" || candidate.DueAtUtc > now) continue;
            var current = await store.GetReminderAsync(candidate.Id, cancellationToken);
            if (current is null || current.Status != "scheduled" || current.DeliveryKey != candidate.DeliveryKey || current.DueAtUtc > now) continue;
            await notify(current);
            await store.UpdateReminderAsync(current.AfterNotification(now), cancellationToken);
            count++;
            break;
        }
        return count;
    }
}
