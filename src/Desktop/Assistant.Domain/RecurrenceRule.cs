using System.Globalization;
using System.Text.Json;

namespace Assistant.Domain;

public sealed record RecurrenceRule
{
    public string Frequency { get; }
    public TimeOnly LocalTime { get; }

    public RecurrenceRule(string frequency, TimeOnly localTime)
    {
        if (frequency is not ("daily" or "weekly")) throw new ArgumentException("Only daily and weekly recurrence are supported.");
        Frequency = frequency;
        LocalTime = localTime;
    }

    public string Serialize() => JsonSerializer.Serialize(new Dictionary<string, string>
    {
        ["frequency"] = Frequency,
        ["local_time"] = LocalTime.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture)
    });

    public static RecurrenceRule Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 2 ||
                !root.TryGetProperty("frequency", out var frequency) || !root.TryGetProperty("local_time", out var time) ||
                frequency.ValueKind != JsonValueKind.String || time.ValueKind != JsonValueKind.String ||
                !TimeOnly.TryParseExact(time.GetString(), "HH:mm:ss.fffffff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                throw new ArgumentException("Invalid recurrence rule.");
            return new RecurrenceRule(frequency.GetString()!, parsed);
        }
        catch (JsonException exception) { throw new ArgumentException("Invalid recurrence rule.", exception); }
    }

    public DateTimeOffset Next(DateTimeOffset previousUtc, string timeZone)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Validation.TimeZone(timeZone));
        var localDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(previousUtc, zone).DateTime);
        var nextDate = localDate.AddDays(Frequency == "daily" ? 1 : 7);
        return Assistant.Domain.LocalTime.Resolve(nextDate.ToDateTime(LocalTime), timeZone);
    }
}
