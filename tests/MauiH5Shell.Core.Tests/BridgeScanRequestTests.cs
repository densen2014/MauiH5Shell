using MauiH5Shell.Core.Bridge;
using MauiH5Shell.Core.Scanning;

namespace MauiH5Shell.Core.Tests;

public class BridgeScanRequestTests
{
    private static readonly IReadOnlySet<string> Protocols = new HashSet<string> { "scan" };

    [Theory]
    [InlineData("scan://?requestId=1&session=0123456789abcdef0123456789abcdef", true)]
    [InlineData("scan://?requestId=1", false)]
    [InlineData("scan://?requestId=1&session=bad", false)]
    [InlineData("scan://text?requestId=1&session=0123456789abcdef0123456789abcdef", false)]
    [InlineData("scan://?requestId=1&session=0123456789abcdef0123456789abcdef&extra=1", false)]
    public void ValidatesScanRequests(string value, bool expected)
    {
        Assert.True(NativeProtocol.TryParse(value, Protocols, out var request, out _));
        Assert.Equal(expected, BridgeScanRequest.IsValid(request!));
    }
}
