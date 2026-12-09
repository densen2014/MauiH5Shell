using MauiH5Shell.Core.Bridge;
using MauiH5Shell.Core.Speech;

namespace MauiH5Shell.Core.Tests;

public class BridgeSpeechRequestTests
{
    [Fact]
    public void RequiresValidSessionAndText()
    {
        Assert.True(BridgeSpeechRequest.IsValid(Create("hello", Guid.NewGuid().ToString("N"))));
        Assert.False(BridgeSpeechRequest.IsValid(Create(" ", Guid.NewGuid().ToString("N"))));
        Assert.False(BridgeSpeechRequest.IsValid(Create("hello", "not-a-session")));
        Assert.False(BridgeSpeechRequest.IsValid(Create(new string('x', 1001), Guid.NewGuid().ToString("N"))));
    }

    [Fact]
    public void RejectsUnknownParametersAndLongVoice()
    {
        var valid = Create("hello", Guid.NewGuid().ToString("N"));
        var parameters = new Dictionary<string, string>(valid.Parameters, StringComparer.OrdinalIgnoreCase)
        {
            ["voice"] = "en"
        };
        Assert.True(BridgeSpeechRequest.IsValid(valid with { Parameters = parameters }));
        parameters["voice"] = new string('x', 65);
        Assert.False(BridgeSpeechRequest.IsValid(valid with { Parameters = parameters }));
        parameters["voice"] = "en";
        parameters["volume"] = "1";
        Assert.False(BridgeSpeechRequest.IsValid(valid with { Parameters = parameters }));
    }

    private static NativeRequest Create(string text, string session)
    {
        return new NativeRequest("tts", "1", text, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["requestId"] = "1",
            ["session"] = session
        });
    }
}
