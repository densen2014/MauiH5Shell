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

    public void Complete(ulong navigationId, bool succeeded, string? currentPage, string? configuredHome)
    {
        if (hasNavigation && navigationId == currentNavigationId)
        {
            ready = succeeded && TrustedOrigin.Matches(currentPage, configuredHome);
        }
    }

    public void Reset()
    {
        currentNavigationId = 0;
        hasNavigation = false;
        ready = false;
    }

    public bool CanReceive(string? source, string? currentPage, string? configuredHome)
    {
        return ready &&
            TrustedOrigin.Matches(source, configuredHome) &&
            TrustedOrigin.Matches(currentPage, configuredHome);
    }
}
