using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Speech;

public static class BridgeSpeechRequest
{
    public static bool IsValid(NativeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Parameters.TryGetValue("session", out var session) &&
            Guid.TryParseExact(session, "N", out _) &&
            SpeechText.IsValid(request.Payload) &&
            request.Parameters.Keys.All(key => key.Equals("requestId", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("session", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("voice", StringComparison.OrdinalIgnoreCase)) &&
            (!request.Parameters.TryGetValue("voice", out var voice) || voice.Length <= 64);
    }
}
