namespace MauiH5Shell.Core.Navigation;

public static class WebAddress
{
    public static bool TryParseWeb(string? value, out Uri? address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(value) ||
            !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var candidate) ||
            (candidate.Scheme != Uri.UriSchemeHttps && candidate.Scheme != Uri.UriSchemeHttp) ||
            string.IsNullOrEmpty(candidate.Host) || !string.IsNullOrEmpty(candidate.UserInfo))
        {
            return false;
        }

        address = candidate;
        return true;
    }

    public static bool TryParseHttps(string? value, out Uri? address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(value)
            || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var candidate)
            || candidate.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrEmpty(candidate.Host)
            || !string.IsNullOrEmpty(candidate.UserInfo))
        {
            return false;
        }

        address = candidate;
        return true;
    }
}
