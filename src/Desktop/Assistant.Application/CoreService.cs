using Assistant.Domain;

namespace Assistant.Application;

public sealed class CoreService(ICoreStore store)
{
    public async Task<TaskItem> CreateTaskAsync(string title, string? description = null, DateTimeOffset? dueAtUtc = null, string? timeZone = null, CancellationToken cancellationToken = default)
    {
        var item = TaskItem.Create(title, description, dueAtUtc, timeZone);
        await store.InsertTaskAsync(item, cancellationToken);
        return item;
    }

    public Task<TaskItem?> GetTaskAsync(Guid id, CancellationToken cancellationToken = default) => store.GetTaskAsync(id, cancellationToken);
    public Task<IReadOnlyList<TaskItem>> GetTasksAsync(CancellationToken cancellationToken = default) => store.GetTasksAsync(cancellationToken);

    public async Task<TaskItem> UpdateTaskAsync(Guid id, string title, string? description, DateTimeOffset? dueAtUtc, string? timeZone, CancellationToken cancellationToken = default)
    {
        var item = (await RequireTask(id, cancellationToken)).Update(title, description, dueAtUtc, timeZone);
        await store.UpdateTaskAsync(item, cancellationToken);
        return item;
    }

    public async Task<TaskItem> CompleteTaskAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = (await RequireTask(id, cancellationToken)).Complete();
        await store.UpdateTaskAsync(item, cancellationToken);
        return item;
    }

    public async Task<TaskItem> CancelTaskAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = (await RequireTask(id, cancellationToken)).Cancel();
        await store.UpdateTaskAsync(item, cancellationToken);
        return item;
    }

    public async Task<CalendarEvent> CreateEventAsync(string title, DateTimeOffset start, DateTimeOffset end, string timeZone, CancellationToken cancellationToken = default)
    {
        var item = CalendarEvent.Create(title, start, end, timeZone);
        await store.InsertEventAsync(item, cancellationToken);
        return item;
    }

    public async Task<CalendarEvent> CreateAllDayEventAsync(string title, DateOnly startDate, DateOnly endDateExclusive, string timeZone, CancellationToken cancellationToken = default)
    {
        var item = CalendarEvent.CreateAllDay(title, startDate, endDateExclusive, timeZone);
        await store.InsertEventAsync(item, cancellationToken);
        return item;
    }

    public async Task<CalendarEvent> UpdateAllDayEventAsync(Guid id, string title, DateOnly startDate, DateOnly endDateExclusive, string timeZone, CancellationToken cancellationToken = default)
    {
        var item = (await RequireEvent(id, cancellationToken)).UpdateAllDay(title, startDate, endDateExclusive, timeZone);
        await store.UpdateEventAsync(item, cancellationToken);
        return item;
    }

    public Task<CalendarEvent?> GetEventAsync(Guid id, CancellationToken cancellationToken = default) => store.GetEventAsync(id, cancellationToken);
    public Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(CancellationToken cancellationToken = default) => store.GetEventsAsync(cancellationToken);

    public async Task<CalendarEvent> UpdateEventAsync(Guid id, string title, DateTimeOffset start, DateTimeOffset end, string timeZone, CancellationToken cancellationToken = default)
    {
        var item = (await RequireEvent(id, cancellationToken)).Update(title, start, end, timeZone);
        await store.UpdateEventAsync(item, cancellationToken);
        return item;
    }

    public async Task<CalendarEvent> CancelEventAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = (await RequireEvent(id, cancellationToken)).Cancel();
        await store.UpdateEventAsync(item, cancellationToken);
        return item;
    }

    public async Task<Reminder> CreateReminderAsync(string title, DateTimeOffset dueAtUtc, string timeZone, Guid? taskId = null, Guid? eventId = null, CancellationToken cancellationToken = default)
    {
        var item = Reminder.Create(title, dueAtUtc, timeZone, taskId, eventId);
        await store.InsertReminderAsync(item, cancellationToken);
        return item;
    }

    public Task<Reminder?> GetReminderAsync(Guid id, CancellationToken cancellationToken = default) => store.GetReminderAsync(id, cancellationToken);
    public Task<IReadOnlyList<Reminder>> GetPendingRemindersAsync(CancellationToken cancellationToken = default) => store.GetPendingRemindersAsync(cancellationToken);

    public async Task<Reminder> CreateRecurringReminderAsync(string title, DateOnly firstDate, TimeOnly localTime, string timeZone, string frequency, CancellationToken cancellationToken = default)
    {
        var rule = new RecurrenceRule(frequency, localTime);
        var due = LocalTime.Resolve(firstDate.ToDateTime(localTime), timeZone);
        var item = Reminder.Create(title, due, timeZone, recurrence: rule);
        await store.InsertReminderAsync(item, cancellationToken);
        return item;
    }

    public async Task<Reminder> CompleteReminderOccurrenceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = (await RequireReminder(id, cancellationToken)).CompleteOccurrence();
        await store.UpdateReminderAsync(item, cancellationToken);
        return item;
    }

    public async Task<Reminder> RescheduleReminderAsync(Guid id, DateTimeOffset dueAtUtc, string timeZone, CancellationToken cancellationToken = default)
    {
        var item = (await RequireReminder(id, cancellationToken)).Reschedule(dueAtUtc, timeZone);
        await store.UpdateReminderAsync(item, cancellationToken);
        return item;
    }

    public async Task<Reminder> DismissReminderAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = (await RequireReminder(id, cancellationToken)).Dismiss();
        await store.UpdateReminderAsync(item, cancellationToken);
        return item;
    }

    public async Task<Reminder> CancelReminderAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = (await RequireReminder(id, cancellationToken)).Cancel();
        await store.UpdateReminderAsync(item, cancellationToken);
        return item;
    }

    private async Task<TaskItem> RequireTask(Guid id, CancellationToken token) => await store.GetTaskAsync(id, token) ?? throw new KeyNotFoundException("Task not found.");
    private async Task<CalendarEvent> RequireEvent(Guid id, CancellationToken token) => await store.GetEventAsync(id, token) ?? throw new KeyNotFoundException("Event not found.");
    private async Task<Reminder> RequireReminder(Guid id, CancellationToken token) => await store.GetReminderAsync(id, token) ?? throw new KeyNotFoundException("Reminder not found.");
}
