using System.Globalization;
using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Reminders;

public static class BridgeReminderRequest
{
    public static bool TryParse(NativeRequest request, DateTimeOffset now, TimeZoneInfo zone, out DateTimeOffset notifyTime)
    {
        ArgumentNullException.ThrowIfNull(request);
        notifyTime = default;
        if (request.Payload != "schedule" ||
            !request.Parameters.TryGetValue("session", out var session) ||
            !Guid.TryParseExact(session, "N", out _) ||
            !request.Parameters.TryGetValue("message", out var message) ||
            !ReminderValidation.IsValidMessage(message) ||
            message.Any(char.IsControl) ||
            !request.Parameters.TryGetValue("time", out var text) ||
            !DateTime.TryParseExact(text, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var localTime) ||
            !request.Parameters.Keys.All(key => key.Equals("requestId", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("session", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("message", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("time", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return ReminderValidation.TryGetTime(localTime, now, zone, out notifyTime);
    }
}
