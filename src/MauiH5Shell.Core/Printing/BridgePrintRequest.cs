using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Printing;

public static class BridgePrintRequest
{
    public static bool IsValid(NativeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Parameters.TryGetValue("session", out var session) ||
            !Guid.TryParseExact(session, "N", out _) ||
            !request.Parameters.Keys.All(key => key.Equals("requestId", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("session", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        try
        {
            PrintableReceipt.Build(request.Payload);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
