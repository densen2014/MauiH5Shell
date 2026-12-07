using MauiH5Shell.Core.Navigation;

namespace MauiH5Shell.Core.Tests;

public class WebAddressTests
{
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
