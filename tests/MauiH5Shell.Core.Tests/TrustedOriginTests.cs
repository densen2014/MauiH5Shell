using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Tests;

public class TrustedOriginTests
{
    [Theory]
    [InlineData("https://example.com/a", "https://EXAMPLE.com/b", true)]
    [InlineData("https://example.com:443/a", "https://example.com/", true)]
    [InlineData("https://example.com:444/a", "https://example.com/", false)]
    [InlineData("http://example.com/", "https://example.com/", false)]
    [InlineData("https://example.com.evil.test/", "https://example.com/", false)]
    [InlineData("https://user@example.com/", "https://example.com/", false)]
    [InlineData("about:blank", "https://example.com/", false)]
    [InlineData(null, "https://example.com/", false)]
    public void ComparesOnlyHttpsOrigins(string? source, string home, bool expected)
    {
        Assert.Equal(expected, TrustedOrigin.Matches(source, home));
    }
}
