using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Tests;

public class WindowsDemoOriginTests
{
    [Theory]
    [InlineData("https://mauih5shell.invalid/demo/index.html", true)]
    [InlineData("https://mauih5shell.invalid/demo/device-info.html", true)]
    [InlineData("https://mauih5shell.invalid/demo/pos.html#cart", true)]
    [InlineData("https://mauih5shell.invalid/demo/index.html?x=1", false)]
    [InlineData("http://mauih5shell.invalid/demo/index.html", false)]
    [InlineData("https://mauih5shell.invalid:444/demo/index.html", false)]
    [InlineData("https://user@mauih5shell.invalid/demo/index.html", false)]
    [InlineData("https://mauih5shell.invalid@other.invalid/demo/index.html", false)]
    [InlineData("https://other.invalid/demo/index.html", false)]
    [InlineData("https://mauih5shell.invalid.evil.example/demo/index.html", false)]
    [InlineData("https://mauih5shell.invalid/demo/evil.html", false)]
    [InlineData("https://mauih5shell.invalid/demo%2findex.html", false)]
    [InlineData("file:///demo/index.html", false)]
    [InlineData("https://mauih5shell.invalid/shell-sdk/shell-sdk.mjs", false)]
    [InlineData(null, false)]
    public void OnlyAllowsPackagedDemoPages(string? url, bool expected)
    {
        Assert.Equal(expected, WindowsDemoOrigin.IsPage(url));
    }

    [Fact]
    public void MessageMustComeFromCurrentDemoPage()
    {
        Assert.True(WindowsDemoOrigin.IsCurrentPage(WindowsDemoOrigin.Home, WindowsDemoOrigin.Home));
        Assert.False(WindowsDemoOrigin.IsCurrentPage(WindowsDemoOrigin.Home, "https://mauih5shell.invalid/demo/scan.html"));
        Assert.False(WindowsDemoOrigin.IsCurrentPage("https://evil.invalid/demo/index.html", WindowsDemoOrigin.Home));
        Assert.False(WindowsDemoOrigin.IsCurrentPage(WindowsDemoOrigin.Home, "https://evil.invalid/demo/index.html"));
    }
}
