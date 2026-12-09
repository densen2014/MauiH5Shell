using MauiH5Shell.Core.Navigation;

namespace MauiH5Shell.Core.Bridge;

public static class TrustedOrigin
{
    public static bool Matches(string? source, string? configuredHome)
    {
        return WebAddress.TryParseWeb(source, out var sourceUri) &&
            WebAddress.TryParseWeb(configuredHome, out var homeUri) &&
            sourceUri!.Scheme == homeUri!.Scheme &&
            string.Equals(sourceUri!.IdnHost, homeUri!.IdnHost, StringComparison.OrdinalIgnoreCase) &&
            sourceUri.Port == homeUri.Port;
    }
}
