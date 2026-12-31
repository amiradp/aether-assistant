namespace Assistant.Domain;

public sealed record CalendarEvent
{
    public Guid Id { get; }
    public string Title { get; }
    public DateTimeOffset StartAtUtc { get; }
    public DateTimeOffset EndAtUtc { get; }
    public string TimeZone { get; }
    public string Status { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; }
    public long RowVersion { get; }

    public CalendarEvent(Guid id, string title, DateTimeOffset startAtUtc, DateTimeOffset endAtUtc, string timeZone,
        string status, DateTimeOffset createdAtUtc, DateTimeOffset updatedAtUtc, long rowVersion)
    {
        if (id == Guid.Empty || rowVersion < 1) throw new ArgumentException("Invalid identity or version.");
        if (endAtUtc <= startAtUtc) throw new ArgumentException("Event end must follow its start.");
        if (status is not ("active" or "cancelled")) throw new ArgumentException("Invalid event status.");
        Id = id; Title = Validation.Title(title); StartAtUtc = Validation.Utc(startAtUtc); EndAtUtc = Validation.Utc(endAtUtc);
        TimeZone = Validation.TimeZone(timeZone); Status = status; CreatedAtUtc = Validation.Utc(createdAtUtc);
        UpdatedAtUtc = Validation.Utc(updatedAtUtc); RowVersion = rowVersion;
    }

    public static CalendarEvent Create(string title, DateTimeOffset startAtUtc, DateTimeOffset endAtUtc, string timeZone)
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), title, startAtUtc, endAtUtc, timeZone, "active", now, now, 1);
    }

    public CalendarEvent Update(string title, DateTimeOffset startAtUtc, DateTimeOffset endAtUtc, string timeZone)
    {
        if (Status != "active") throw new InvalidOperationException("Only active events can be updated.");
        return new(Id, title, startAtUtc, endAtUtc, timeZone, Status, CreatedAtUtc, DateTimeOffset.UtcNow, RowVersion + 1);
    }

    public CalendarEvent Cancel()
    {
        if (Status != "active") throw new InvalidOperationException("Only active events can be cancelled.");
        return new(Id, Title, StartAtUtc, EndAtUtc, TimeZone, "cancelled", CreatedAtUtc, DateTimeOffset.UtcNow, RowVersion + 1);
    }
}
