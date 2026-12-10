using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Tests;

public class ThemeRequestTests
{
    private static NativeRequest Request(string? mode, string payload = "", bool extra = false)
    {
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["requestId"] = "1" };
        if (mode is not null) { parameters["mode"] = mode; }
        if (extra) { parameters["unexpected"] = "value"; }
        return new NativeRequest("theme", "1", payload, parameters);
    }

    [Theory]
    [InlineData("system", ThemeMode.System)]
    [InlineData("light", ThemeMode.Light)]
    [InlineData("dark", ThemeMode.Dark)]
    public void ParsesSupportedModes(string input, ThemeMode expected)
    {
        Assert.True(ThemeRequest.TryParse(Request(input), out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Dark")]
    [InlineData("auto")]
    public void RejectsUnknownModes(string? input) => Assert.False(ThemeRequest.TryParse(Request(input), out _));

    [Fact]
    public void RejectsPayloadAndAdditionalParameters()
    {
        Assert.False(ThemeRequest.TryParse(Request("dark", payload: "x"), out _));
        Assert.False(ThemeRequest.TryParse(Request("light", extra: true), out _));
    }
}
