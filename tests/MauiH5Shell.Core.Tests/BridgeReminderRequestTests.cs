using MauiH5Shell.Core.Bridge;
using MauiH5Shell.Core.Reminders;

namespace MauiH5Shell.Core.Tests;

public class BridgeReminderRequestTests
{
    private static readonly IReadOnlySet<string> Protocols = new HashSet<string> { "reminder" };
    private static readonly DateTimeOffset Now = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string Session = "0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData("schedule", "2030-01-02T09:30", "hello", true)]
    [InlineData("cancel", "2030-01-02T09:30", "hello", false)]
    [InlineData("schedule", "2029-01-02T09:30", "hello", false)]
    [InlineData("schedule", "2030-01-02T09:30Z", "hello", false)]
    [InlineData("schedule", "2030-01-02T09:30", "", false)]
    [InlineData("schedule", "2030-01-02T09:30", "line\nbreak", false)]
    public void ValidatesSchedule(string action, string time, string message, bool expected)
    {
        var value = $"reminder://{action}?requestId=1&session={Session}&time={Uri.EscapeDataString(time)}&message={Uri.EscapeDataString(message)}";
        Assert.True(NativeProtocol.TryParse(value, Protocols, out var request, out _));
        Assert.Equal(expected, BridgeReminderRequest.TryParse(request!, Now, TimeZoneInfo.Utc, out _));
    }

    [Fact]
    public void RejectsUnknownParameter()
    {
        Assert.True(NativeProtocol.TryParse($"reminder://schedule?requestId=1&session={Session}&time=2030-01-02T09%3A30&message=x&repeat=daily", Protocols, out var request, out _));
        Assert.False(BridgeReminderRequest.TryParse(request!, Now, TimeZoneInfo.Utc, out _));
    }

    [Theory]
    [InlineData("2030-03-31T02:30")]
    [InlineData("2030-10-27T02:30")]
    public void RejectsInvalidAndAmbiguousLocalTimes(string time)
    {
        var value = $"reminder://schedule?requestId=1&session={Session}&time={Uri.EscapeDataString(time)}&message=hello";
        Assert.True(NativeProtocol.TryParse(value, Protocols, out var request, out _));
        Assert.False(BridgeReminderRequest.TryParse(request!, Now, TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"), out _));
    }
}
