using MauiH5Shell.Core.Reminders;

namespace MauiH5Shell.Core.Tests;

public class ReminderValidationTests
{
    [Fact]
    public void RequiresFutureTime()
    {
        var now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.False(ReminderValidation.TryGetTime(now.DateTime, now, TimeZoneInfo.Utc, out _));
        Assert.True(ReminderValidation.TryGetTime(now.DateTime.AddMinutes(1), now, TimeZoneInfo.Utc, out var result));
        Assert.Equal(now.AddMinutes(1), result);
    }

    [Theory]
    [InlineData(2026, 3, 29, 2, 30)]
    [InlineData(2026, 10, 25, 2, 30)]
    public void RejectsInvalidAndAmbiguousDaylightSavingTimes(int year, int month, int day, int hour, int minute)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
        var local = new DateTime(year, month, day, hour, minute, 0);
        Assert.False(ReminderValidation.TryGetTime(local, DateTimeOffset.MinValue, zone, out _));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("  ", false)]
    [InlineData("检查设备", true)]
    public void RequiresMessage(string? value, bool valid)
    {
        Assert.Equal(valid, ReminderValidation.IsValidMessage(value));
    }

    [Fact]
    public void RejectsOversizeMessage()
    {
        Assert.False(ReminderValidation.IsValidMessage(new string('x', 501)));
    }
}
