namespace Assistant.Domain;

public sealed record TaskItem
{
    public Guid Id { get; }
    public string Title { get; }
    public string? Description { get; }
    public string Status { get; }
    public DateTimeOffset? DueAtUtc { get; }
    public string? DueTimeZone { get; }
    public DateTimeOffset? CompletedAtUtc { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; }
    public long RowVersion { get; }

    public TaskItem(Guid id, string title, string? description, string status, DateTimeOffset? dueAtUtc,
        string? dueTimeZone, DateTimeOffset? completedAtUtc, DateTimeOffset createdAtUtc, DateTimeOffset updatedAtUtc, long rowVersion)
    {
        if (id == Guid.Empty || rowVersion < 1) throw new ArgumentException("Invalid identity or version.");
        if (status is not ("open" or "completed" or "cancelled")) throw new ArgumentException("Invalid task status.");
        if ((dueAtUtc is null) != (dueTimeZone is null)) throw new ArgumentException("Due time and time zone must be supplied together.");
        if ((status == "completed") != (completedAtUtc is not null)) throw new ArgumentException("Completion time must match status.");
        Id = id; Title = Validation.Title(title); Description = description; Status = status;
        DueAtUtc = dueAtUtc?.ToUniversalTime(); DueTimeZone = dueTimeZone is null ? null : Validation.TimeZone(dueTimeZone);
        CompletedAtUtc = completedAtUtc?.ToUniversalTime(); CreatedAtUtc = Validation.Utc(createdAtUtc);
        UpdatedAtUtc = Validation.Utc(updatedAtUtc); RowVersion = rowVersion;
    }

    public static TaskItem Create(string title, string? description = null, DateTimeOffset? dueAtUtc = null, string? dueTimeZone = null)
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), title, description, "open", dueAtUtc, dueTimeZone, null, now, now, 1);
    }

    public TaskItem Update(string title, string? description, DateTimeOffset? dueAtUtc, string? dueTimeZone)
    {
        if (Status != "open") throw new InvalidOperationException("Only open tasks can be updated.");
        return new(Id, title, description, Status, dueAtUtc, dueTimeZone, null, CreatedAtUtc, DateTimeOffset.UtcNow, RowVersion + 1);
    }

    public TaskItem Complete() => Transition("completed");
    public TaskItem Cancel() => Transition("cancelled");

    private TaskItem Transition(string status)
    {
        if (Status != "open") throw new InvalidOperationException("Only open tasks can change status.");
        var now = DateTimeOffset.UtcNow;
        return new(Id, Title, Description, status, DueAtUtc, DueTimeZone, status == "completed" ? now : null, CreatedAtUtc, now, RowVersion + 1);
    }
}
