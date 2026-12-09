using MauiH5Shell.Core.Navigation;

namespace MauiH5Shell.Core.Scanning;

public enum ScanCommandKind
{
    SetHome,
    OpenHome,
    Refresh
}

public static class ScanCommand
{
    public const string Prefix = "mauih5shell://";

    public static bool TryParse(string value, out ScanCommandKind kind, out Uri? address)
    {
        kind = default;
        address = null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var command) ||
            !string.Equals(command.Scheme, "mauih5shell", StringComparison.OrdinalIgnoreCase) ||
            command.AbsolutePath != "/" || !string.IsNullOrEmpty(command.UserInfo) ||
            !command.IsDefaultPort || !string.IsNullOrEmpty(command.Fragment))
        {
            return false;
        }

        if (string.Equals(command.Host, "open-home", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(command.Host, "refresh", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrEmpty(command.Query))
            {
                return false;
            }
            kind = string.Equals(command.Host, "open-home", StringComparison.OrdinalIgnoreCase)
                ? ScanCommandKind.OpenHome : ScanCommandKind.Refresh;
            return true;
        }

        if (!string.Equals(command.Host, "set-home", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var query = command.Query;
        if (!query.StartsWith("?url=", StringComparison.Ordinal) || query.Contains('&'))
        {
            return false;
        }

        var encoded = query[5..];
        for (var index = 0; index < encoded.Length; index++)
        {
            if (encoded[index] == '%' &&
                (index + 2 >= encoded.Length || !Uri.IsHexDigit(encoded[index + 1]) || !Uri.IsHexDigit(encoded[index + 2])))
            {
                return false;
            }
            if (encoded[index] == '%')
            {
                index += 2;
            }
        }

        if (!WebAddress.TryParsePage(Uri.UnescapeDataString(encoded), out address))
        {
            return false;
        }

        kind = ScanCommandKind.SetHome;
        return true;
    }
}
