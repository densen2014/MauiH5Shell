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
                key.Equals("session", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("format", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        try
        {
            if (request.Parameters.TryGetValue("format", out var format))
            {
                if (format != "structured-v1")
                {
                    return false;
                }
                StructuredReceipt.Build(request.Payload);
            }
            else
            {
                PrintableReceipt.Build(request.Payload);
            }
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
