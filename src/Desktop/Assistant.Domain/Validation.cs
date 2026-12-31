namespace Assistant.Domain;

internal static class Validation
{
    public static string Title(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 300)
            throw new ArgumentException("Title must contain between 1 and 300 characters.", nameof(value));
        return value.Trim();
    }

    public static string TimeZone(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.StartsWith('/') || value.Contains('\\') ||
            (!value.Contains('/') && value != "UTC"))
            throw new ArgumentException("An IANA time zone is required.", nameof(value));
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(value); }
        catch (TimeZoneNotFoundException) { throw new ArgumentException("Unknown time zone.", nameof(value)); }
        catch (InvalidTimeZoneException) { throw new ArgumentException("Invalid time zone.", nameof(value)); }
        return value;
    }

    public static DateTimeOffset Utc(DateTimeOffset value) => value.ToUniversalTime();
}
