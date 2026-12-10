using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Tests;

public class ToolbarAppearanceTests
{
    private static NativeRequest Request(params (string Key, string Value)[] parameters)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["requestId"] = "test" };
        foreach (var (key, value) in parameters) { values.Add(key, value); }
        return new NativeRequest("toolbar", "test", "", values);
    }

    [Fact]
    public void DefaultsAndCustomValuesAreApplied()
    {
        Assert.True(ToolbarAppearance.TryParse(Request(), out var defaults));
        Assert.Equal(ToolbarAppearance.Default, defaults);
        Assert.True(ToolbarAppearance.TryParse(Request(("background", "#abcdef"), ("foreground", "#123456"),
            ("idleOpacity", "0.3"), ("buttonWidth", "200"), ("buttonHeight", "44"), ("collapseDelayMs", "1000")), out var appearance));
        Assert.Equal(new ToolbarAppearance("#abcdef", "#123456", 0.3, 200, 44, 1000), appearance);
    }

    [Theory]
    [InlineData("background", "red")]
    [InlineData("foreground", "#12345g")]
    [InlineData("idleOpacity", "0.29")]
    [InlineData("idleOpacity", "NaN")]
    [InlineData("buttonWidth", "87")]
    [InlineData("buttonWidth", "201")]
    [InlineData("buttonHeight", "43")]
    [InlineData("buttonHeight", "101")]
    [InlineData("collapseDelayMs", "999")]
    [InlineData("collapseDelayMs", "30001")]
    [InlineData("visible", "false")]
    public void InvalidOrUnknownParametersAreRejected(string key, string value)
    {
        Assert.False(ToolbarAppearance.TryParse(Request((key, value)), out _));
    }

    [Fact]
    public void PayloadIsRejected()
    {
        Assert.False(ToolbarAppearance.TryParse(Request() with { Payload = "unexpected" }, out _));
    }
}
