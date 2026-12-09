using System.Text.Json;
using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Tests;

public class NativeProtocolTests
{
    private static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.Ordinal)
    {
        "deviceinfo",
        "tts"
    };

    [Fact]
    public void ParsesNativeProtocolRequest()
    {
        var ok = NativeProtocol.TryParse("TTS://Hello%20world?voice=en&requestId=req-1", Allowed, out var request, out var error);

        Assert.True(ok, error);
        Assert.NotNull(request);
        Assert.Equal("tts", request.Protocol);
        Assert.Equal("Hello world", request.Payload);
        Assert.Equal("req-1", request.RequestId);
        Assert.Equal("en", request.Parameters["voice"]);
    }

    [Theory]
    [InlineData("tts://%2Fhello%2F?requestId=1", "/hello/")]
    [InlineData("tts:///hello/?requestId=1", "hello")]
    public void PreservesEncodedSlashesInPayload(string input, string expected)
    {
        Assert.True(NativeProtocol.TryParse(input, Allowed, out var request, out var error), error);
        Assert.Equal(expected, request!.Payload);
    }

    [Theory]
    [InlineData("deviceinfo://?requestId=1&REQUESTID=2")]
    [InlineData("deviceinfo://")]
    [InlineData("deviceinfo://?requestId=")]
    [InlineData("deviceinfo://?requestId=%GG")]
    [InlineData("unknown://?requestId=1")]
    [InlineData("deviceinfo:?requestId=1")]
    public void RejectsInvalidRequests(string value)
    {
        Assert.False(NativeProtocol.TryParse(value, Allowed, out var request, out var error));
        Assert.Null(request);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void RejectsOversizedRequest()
    {
        Assert.False(NativeProtocol.TryParse("tts://" + new string('a', NativeProtocol.MaximumRequestLength), Allowed, out _, out _));
    }

    [Fact]
    public void SerializesNativeResultShape()
    {
        var json = new NativeResult("deviceinfo", "1", true, new { platform = "Android" }, null).ToJson();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("deviceinfo", root.GetProperty("protocol").GetString());
        Assert.Equal("1", root.GetProperty("requestId").GetString());
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("Android", root.GetProperty("data").GetProperty("platform").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
    }
}
