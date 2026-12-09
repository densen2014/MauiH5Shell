namespace MauiH5Shell.Core.Bridge;

public static class WindowsDemoOrigin
{
    public const string Home = "https://mauih5shell.invalid/demo/index.html";

    private static readonly HashSet<string> Pages = new(StringComparer.Ordinal)
    {
        "/demo/index.html", "/demo/device-info.html", "/demo/scan.html",
        "/demo/speech.html", "/demo/reminder.html", "/demo/print.html", "/demo/pos.html"
    };

    public static bool IsPage(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            TrustedOrigin.Matches(value, Home) &&
            string.IsNullOrEmpty(uri.UserInfo) &&
            string.IsNullOrEmpty(uri.Query) &&
            Pages.Contains(uri.AbsolutePath);
    }

    public static bool IsCurrentPage(string? source, string? currentPage)
    {
        return IsPage(source) && IsPage(currentPage) &&
            Uri.TryCreate(source, UriKind.Absolute, out var sourceUri) &&
            Uri.TryCreate(currentPage, UriKind.Absolute, out var currentUri) &&
            string.Equals(sourceUri.AbsolutePath, currentUri.AbsolutePath, StringComparison.Ordinal);
    }
}
