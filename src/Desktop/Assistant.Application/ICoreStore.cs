using Assistant.Domain;

namespace Assistant.Application;

public interface ICoreStore
{
    Task InsertTaskAsync(TaskItem item, CancellationToken cancellationToken = default);
    Task<TaskItem?> GetTaskAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TaskItem>> GetTasksAsync(CancellationToken cancellationToken = default);
    Task UpdateTaskAsync(TaskItem item, CancellationToken cancellationToken = default);
    Task InsertEventAsync(CalendarEvent item, CancellationToken cancellationToken = default);
    Task<CalendarEvent?> GetEventAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(CancellationToken cancellationToken = default);
    Task UpdateEventAsync(CalendarEvent item, CancellationToken cancellationToken = default);
    Task InsertReminderAsync(Reminder item, CancellationToken cancellationToken = default);
    Task<Reminder?> GetReminderAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Reminder>> GetPendingRemindersAsync(CancellationToken cancellationToken = default);
    Task UpdateReminderAsync(Reminder item, CancellationToken cancellationToken = default);
}
