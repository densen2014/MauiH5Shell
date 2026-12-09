using MauiH5Shell.Core.Bridge;
using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.Core.Tests;

public class BridgePrintRequestTests
{
    private static readonly IReadOnlySet<string> Protocols = new HashSet<string> { "print", "printble" };
    private const string Session = "0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData("ORDER%201%0AITEM", true)]
    [InlineData("", false)]
    [InlineData("%E4%B8%AD%E6%96%87", false)]
    [InlineData("TEST%1B", false)]
    public void ValidatesReceipt(string payload, bool expected)
    {
        Assert.True(NativeProtocol.TryParse($"print://{payload}?requestId=1&session={Session}", Protocols, out var request, out _));
        Assert.Equal(expected, BridgePrintRequest.IsValid(request!));
    }

    [Theory]
    [InlineData("requestId=1")]
    [InlineData("requestId=1&session=bad")]
    [InlineData("requestId=1&session=0123456789abcdef0123456789abcdef&address=127.0.0.1")]
    public void RejectsUntrustedParameters(string query)
    {
        Assert.True(NativeProtocol.TryParse($"print://test?{query}", Protocols, out var request, out _));
        Assert.False(BridgePrintRequest.IsValid(request!));
    }

    [Fact]
    public void RejectsOversizeReceipt()
    {
        Assert.True(NativeProtocol.TryParse($"print://{new string('A', 4097)}?requestId=1&session={Session}", Protocols, out var request, out _));
        Assert.False(BridgePrintRequest.IsValid(request!));
    }

    [Fact]
    public void ValidatesBleReceiptWithSameRestrictions()
    {
        Assert.True(NativeProtocol.TryParse($"printble://ORDER%201?requestId=1&session={Session}", Protocols, out var request, out _));
        Assert.True(BridgePrintRequest.IsValid(request!));
        Assert.True(NativeProtocol.TryParse($"printble://ORDER?requestId=1&session={Session}&device=123", Protocols, out request, out _));
        Assert.False(BridgePrintRequest.IsValid(request!));
    }

    [Theory]
    [InlineData("print")]
    [InlineData("printble")]
    public void AllowsOnlyValidatedStructuredJobs(string protocol)
    {
        var payload = Uri.EscapeDataString("""{"text":"TEST","barcode":"123","qr":"ABC","cut":true}""");
        Assert.True(NativeProtocol.TryParse($"{protocol}://{payload}?requestId=1&session={Session}&format=structured-v1", Protocols, out var request, out _));
        Assert.True(BridgePrintRequest.IsValid(request!));
        Assert.True(NativeProtocol.TryParse($"{protocol}://{payload}?requestId=1&session={Session}&format=raw", Protocols, out request, out _));
        Assert.False(BridgePrintRequest.IsValid(request!));
        var invalid = Uri.EscapeDataString("""{"text":"TEST","raw":"1B40"}""");
        Assert.True(NativeProtocol.TryParse($"{protocol}://{invalid}?requestId=1&session={Session}&format=structured-v1", Protocols, out request, out _));
        Assert.False(BridgePrintRequest.IsValid(request!));
    }
}
