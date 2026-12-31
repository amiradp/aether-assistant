namespace Assistant.Domain;

public static class LocalTime
{
    public static DateTimeOffset Resolve(DateTime local, string timeZone)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Validation.TimeZone(timeZone));
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        for (var minutes = 0; zone.IsInvalidTime(local); minutes++)
        {
            if (minutes >= 2880) throw new ArgumentException("Could not resolve local time.");
            local = local.AddMinutes(1);
        }
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
