namespace Assistant.Domain;

public sealed record Reminder
{
    public Guid Id { get; }
    public string Title { get; }
    public Guid? TaskId { get; }
    public Guid? EventId { get; }
    public DateTimeOffset DueAtUtc { get; }
    public string TimeZone { get; }
    public string Status { get; }
    public string DeliveryKey { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; }
    public long RowVersion { get; }

    public Reminder(Guid id, string title, Guid? taskId, Guid? eventId, DateTimeOffset dueAtUtc, string timeZone,
        string status, string deliveryKey, DateTimeOffset createdAtUtc, DateTimeOffset updatedAtUtc, long rowVersion)
    {
        if (id == Guid.Empty || rowVersion < 1 || string.IsNullOrWhiteSpace(deliveryKey)) throw new ArgumentException("Invalid identity, version or delivery key.");
        if (taskId == Guid.Empty || eventId == Guid.Empty || (taskId is not null && eventId is not null)) throw new ArgumentException("A reminder may reference at most one task or event.");
        if (status is not ("scheduled" or "fired" or "dismissed" or "cancelled")) throw new ArgumentException("Invalid reminder status.");
        Id = id; Title = Validation.Title(title); TaskId = taskId; EventId = eventId; DueAtUtc = Validation.Utc(dueAtUtc);
        TimeZone = Validation.TimeZone(timeZone); Status = status; DeliveryKey = deliveryKey;
        CreatedAtUtc = Validation.Utc(createdAtUtc); UpdatedAtUtc = Validation.Utc(updatedAtUtc); RowVersion = rowVersion;
    }

    public static Reminder Create(string title, DateTimeOffset dueAtUtc, string timeZone, Guid? taskId = null, Guid? eventId = null)
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), title, taskId, eventId, dueAtUtc, timeZone, "scheduled", Guid.NewGuid().ToString(), now, now, 1);
    }

    public Reminder Reschedule(DateTimeOffset dueAtUtc, string timeZone)
    {
        if (Status is "dismissed" or "cancelled") throw new InvalidOperationException("Dismissed or cancelled reminders cannot be rescheduled.");
        return new(Id, Title, TaskId, EventId, dueAtUtc, timeZone, "scheduled", Guid.NewGuid().ToString(), CreatedAtUtc, DateTimeOffset.UtcNow, RowVersion + 1);
    }

    public Reminder Dismiss() => Transition("dismissed");
    public Reminder Cancel() => Transition("cancelled");

    private Reminder Transition(string status)
    {
        if (Status is not ("scheduled" or "fired")) throw new InvalidOperationException("Reminder is already closed.");
        return new(Id, Title, TaskId, EventId, DueAtUtc, TimeZone, status, DeliveryKey, CreatedAtUtc, DateTimeOffset.UtcNow, RowVersion + 1);
    }
}
