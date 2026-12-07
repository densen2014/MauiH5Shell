namespace MauiH5Shell.Core.Bridge;

public static class NativeProtocol
{
    public const int MaximumRequestLength = 8192;

    public static bool TryParse(
        string? value,
        IReadOnlySet<string> allowedProtocols,
        out NativeRequest? request,
        out string error)
    {
        request = null;
        error = string.Empty;
        if (string.IsNullOrEmpty(value) || value.Length > MaximumRequestLength)
        {
            error = "Request is empty or too long.";
            return false;
        }

        var separator = value.IndexOf("://", StringComparison.Ordinal);
        if (separator <= 0)
        {
            error = "Request must use a supported protocol.";
            return false;
        }

        var protocol = value[..separator].ToLowerInvariant();
        if (!allowedProtocols.Contains(protocol))
        {
            error = "Unsupported protocol.";
            return false;
        }

        var content = value[(separator + 3)..];
        var queryStart = content.IndexOf('?');
        var encodedPayload = queryStart < 0 ? content : content[..queryStart];
        var query = queryStart < 0 ? string.Empty : content[(queryStart + 1)..];
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!HasValidEscapes(encodedPayload) || !HasValidEscapes(query))
        {
            error = "Invalid percent encoding.";
            return false;
        }

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = pair.IndexOf('=');
            var key = Uri.UnescapeDataString(equals < 0 ? pair : pair[..equals]);
            var encodedValue = equals < 0 ? string.Empty : pair[(equals + 1)..];
            var parameterValue = Uri.UnescapeDataString(encodedValue.Replace('+', ' '));
            if (string.IsNullOrWhiteSpace(key) || !parameters.TryAdd(key, parameterValue))
            {
                error = "Query parameters must have unique, nonempty names.";
                return false;
            }
        }

        if (!parameters.TryGetValue("requestId", out var requestId) ||
            string.IsNullOrWhiteSpace(requestId) || requestId.Length > 128)
        {
            error = "A requestId of at most 128 characters is required.";
            return false;
        }

        request = new NativeRequest(
            protocol,
            requestId,
            Uri.UnescapeDataString(encodedPayload.Trim('/')),
            parameters);
        return true;
    }

    private static bool HasValidEscapes(string value)
    {
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] != '%')
            {
                continue;
            }

            if (index + 2 >= value.Length ||
                !Uri.IsHexDigit(value[index + 1]) ||
                !Uri.IsHexDigit(value[index + 2]))
            {
                return false;
            }

            index += 2;
        }

        return true;
    }
}
