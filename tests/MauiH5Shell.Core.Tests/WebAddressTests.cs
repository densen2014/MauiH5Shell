using MauiH5Shell.Core.Navigation;

namespace MauiH5Shell.Core.Tests;

public class WebAddressTests
{
    [Theory]
    [InlineData("http://192.168.1.5:8080/path")]
    [InlineData("http://intranet.example/")]
    [InlineData("https://example.com/")]
    public void AcceptsWebAddresses(string value)
    {
        Assert.True(WebAddress.TryParseWeb(value, out _));
    }

    [Theory]
    [InlineData("file:///C:/test.html")]
    [InlineData("http://user:pass@example.com/")]
    [InlineData("javascript:alert(1)")]
    public void RejectsUnsupportedWebAddresses(string value)
    {
        Assert.False(WebAddress.TryParseWeb(value, out _));
    }

    [Theory]
    [InlineData("file:///android_asset/index.html")]
    [InlineData("file:///storage/emulated/0/Download/index.html")]
    [InlineData("https://example.com/")]
    [InlineData("http://example.com/")]
    public void AcceptsPageAddresses(string value)
    {
        Assert.True(WebAddress.TryParsePage(value, out var address));
        Assert.NotNull(address);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("file://example.com/share/index.html")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:pass@example.com/")]
    public void RejectsUnsupportedPageAddresses(string? value)
    {
        Assert.False(WebAddress.TryParsePage(value, out var address));
        Assert.Null(address);
    }

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData(" https://example.com:8443/path?q=1 ")]
    public void AcceptsHttpsAddresses(string value)
    {
        Assert.True(WebAddress.TryParseHttps(value, out var address));
        Assert.NotNull(address);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("example.com")]
    [InlineData("http://example.com/")]
    [InlineData("file:///C:/test.html")]
    [InlineData("https://user:password@example.com/")]
    public void RejectsUnsupportedAddresses(string? value)
    {
        Assert.False(WebAddress.TryParseHttps(value, out var address));
        Assert.Null(address);
    }
}
