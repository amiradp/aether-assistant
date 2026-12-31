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
    public bool IsAllDay { get; }
    public DateOnly? AllDayStartDate { get; }
    public DateOnly? AllDayEndDateExclusive { get; }

    public CalendarEvent(Guid id, string title, DateTimeOffset startAtUtc, DateTimeOffset endAtUtc, string timeZone,
        string status, DateTimeOffset createdAtUtc, DateTimeOffset updatedAtUtc, long rowVersion,
        DateOnly? allDayStartDate = null, DateOnly? allDayEndDateExclusive = null)
    {
        if (id == Guid.Empty || rowVersion < 1) throw new ArgumentException("Invalid identity or version.");
        if (endAtUtc <= startAtUtc) throw new ArgumentException("Event end must follow its start.");
        if (status is not ("active" or "cancelled")) throw new ArgumentException("Invalid event status.");
        if ((allDayStartDate is null) != (allDayEndDateExclusive is null) ||
            (allDayStartDate is not null && allDayEndDateExclusive <= allDayStartDate)) throw new ArgumentException("Invalid all-day date range.");
        if (allDayStartDate is { } startDate && allDayEndDateExclusive is { } endDate &&
            (Validation.Utc(startAtUtc) != LocalTime.Resolve(startDate.ToDateTime(TimeOnly.MinValue), timeZone) ||
             Validation.Utc(endAtUtc) != LocalTime.Resolve(endDate.ToDateTime(TimeOnly.MinValue), timeZone)))
            throw new ArgumentException("All-day instants must match their local date boundaries.");
        Id = id; Title = Validation.Title(title); StartAtUtc = Validation.Utc(startAtUtc); EndAtUtc = Validation.Utc(endAtUtc);
        TimeZone = Validation.TimeZone(timeZone); Status = status; CreatedAtUtc = Validation.Utc(createdAtUtc);
        UpdatedAtUtc = Validation.Utc(updatedAtUtc); RowVersion = rowVersion;
        AllDayStartDate = allDayStartDate; AllDayEndDateExclusive = allDayEndDateExclusive; IsAllDay = allDayStartDate is not null;
    }

    public static CalendarEvent CreateAllDay(string title, DateOnly startDate, DateOnly endDateExclusive, string timeZone)
    {
        if (endDateExclusive <= startDate) throw new ArgumentException("The exclusive end date must follow the start date.");
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), title, LocalTime.Resolve(startDate.ToDateTime(TimeOnly.MinValue), timeZone),
            LocalTime.Resolve(endDateExclusive.ToDateTime(TimeOnly.MinValue), timeZone), timeZone, "active", now, now, 1, startDate, endDateExclusive);
    }

    public CalendarEvent UpdateAllDay(string title, DateOnly startDate, DateOnly endDateExclusive, string timeZone)
    {
        if (Status != "active") throw new InvalidOperationException("Only active events can be updated.");
        if (endDateExclusive <= startDate) throw new ArgumentException("The exclusive end date must follow the start date.");
        return new(Id, title, LocalTime.Resolve(startDate.ToDateTime(TimeOnly.MinValue), timeZone),
            LocalTime.Resolve(endDateExclusive.ToDateTime(TimeOnly.MinValue), timeZone), timeZone, Status, CreatedAtUtc, DateTimeOffset.UtcNow, RowVersion + 1, startDate, endDateExclusive);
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
        return new(Id, Title, StartAtUtc, EndAtUtc, TimeZone, "cancelled", CreatedAtUtc, DateTimeOffset.UtcNow, RowVersion + 1, AllDayStartDate, AllDayEndDateExclusive);
    }
}
