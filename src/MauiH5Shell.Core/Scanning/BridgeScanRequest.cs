using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Scanning;

public static class BridgeScanRequest
{
    public static bool IsValid(NativeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Payload.Length == 0 &&
            request.Parameters.TryGetValue("session", out var session) &&
            Guid.TryParseExact(session, "N", out _) &&
            request.Parameters.Keys.All(key => key.Equals("requestId", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("session", StringComparison.OrdinalIgnoreCase));
    }
}
