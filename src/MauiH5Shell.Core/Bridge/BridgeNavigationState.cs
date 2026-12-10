namespace MauiH5Shell.Core.Bridge;

public sealed class BridgeNavigationState
{
    private ulong currentNavigationId;
    private bool ready;
    private bool hasNavigation;

    public void Start(ulong navigationId)
    {
        currentNavigationId = navigationId;
        hasNavigation = true;
        ready = false;
    }

    public void Complete(ulong navigationId, bool succeeded)
    {
        if (hasNavigation && navigationId == currentNavigationId)
        {
            ready = succeeded;
        }
    }

    public void Reset()
    {
        currentNavigationId = 0;
        hasNavigation = false;
        ready = false;
    }

    public static bool IsCurrentPage(string? source, string? currentPage)
    {
        return !string.IsNullOrEmpty(source) && string.Equals(source, currentPage, StringComparison.Ordinal);
    }

    public bool CanReceive(string? source, string? currentPage)
    {
        return ready && IsCurrentPage(source, currentPage);
    }
}
