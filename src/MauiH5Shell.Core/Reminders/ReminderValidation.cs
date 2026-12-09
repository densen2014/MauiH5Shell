namespace MauiH5Shell.Core.Reminders;

public static class ReminderValidation
{
    public static bool TryGetTime(DateTime localTime, DateTimeOffset now, TimeZoneInfo zone, out DateTimeOffset result)
    {
        result = default;
        var wallTime = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(wallTime) || zone.IsAmbiguousTime(wallTime))
        {
            return false;
        }

        var candidate = new DateTimeOffset(wallTime, zone.GetUtcOffset(wallTime));
        if (candidate <= now)
        {
            return false;
        }

        result = candidate;
        return true;
    }

    public static bool IsValidMessage(string? text)
    {
        return !string.IsNullOrWhiteSpace(text) && text.Length <= 500;
    }
}
