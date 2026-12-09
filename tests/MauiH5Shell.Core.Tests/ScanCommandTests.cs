using MauiH5Shell.Core.Scanning;

namespace MauiH5Shell.Core.Tests;

public class ScanCommandTests
{
    [Theory]
    [InlineData("mauih5shell://set-home?url=https%3A%2F%2Fexample.com%2F", "https://example.com/")]
    [InlineData("MAUIH5SHELL://set-home?url=https%3A%2F%2Fexample.com%2Fpage%3Fa%3D1%26b%3D2", "https://example.com/page?a=1&b=2")]
    [InlineData("mauih5shell://set-home?url=http%3A%2F%2F192.168.1.10%3A8080%2F", "http://192.168.1.10:8080/")]
    [InlineData("mauih5shell://set-home?url=file%3A%2F%2F%2Fandroid_asset%2Findex.html", "file:///android_asset/index.html")]
    public void AcceptsEncodedHome(string value, string expected)
    {
        Assert.True(ScanCommand.TryParse(value, out var kind, out var address));
        Assert.Equal(ScanCommandKind.SetHome, kind);
        Assert.Equal(expected, address!.AbsoluteUri);
    }

    [Theory]
    [InlineData("mauih5shell://set-home?url=https%3A%2F%2Fuser%3Apass%40example.com")]
    [InlineData("mauih5shell://set-home?url=https%3A%2F%2Fexample.com&other=x")]
    [InlineData("mauih5shell://set-home?url=https%3A%2F%2Fexample.com&url=https%3A%2F%2Fother.com")]
    [InlineData("mauih5shell://set-home?url=https%3A%2F%2Fexample.com%ZZ")]
    [InlineData("mauih5shell://unknown?url=https%3A%2F%2Fexample.com")]
    [InlineData("mauih5shell://user@set-home?url=https%3A%2F%2Fexample.com")]
    [InlineData("mauih5shell://set-home/path?url=https%3A%2F%2Fexample.com")]
    [InlineData("mauih5shell://set-home?url=https%3A%2F%2Fexample.com#fragment")]
    [InlineData("https://example.com/")]
    public void RejectsInvalidOrUnsupportedCommands(string value)
    {
        Assert.False(ScanCommand.TryParse(value, out _, out var address));
        Assert.Null(address);
    }

    [Theory]
    [InlineData("mauih5shell://open-home", ScanCommandKind.OpenHome)]
    [InlineData("MAUIH5SHELL://REFRESH/", ScanCommandKind.Refresh)]
    public void AcceptsExplicitNavigationCommands(string value, ScanCommandKind expected)
    {
        Assert.True(ScanCommand.TryParse(value, out var kind, out var address));
        Assert.Equal(expected, kind);
        Assert.Null(address);
    }

    [Theory]
    [InlineData("mauih5shell://open-home?url=https%3A%2F%2Fexample.com")]
    [InlineData("mauih5shell://refresh/path")]
    [InlineData("mauih5shell://refresh#fragment")]
    [InlineData("mauih5shell://user@refresh")]
    [InlineData("mauih5shell://refresh:123")]
    [InlineData("mauih5shell://unknown")]
    public void RejectsUnsupportedNavigationCommands(string value)
    {
        Assert.False(ScanCommand.TryParse(value, out _, out var address));
        Assert.Null(address);
    }
}
