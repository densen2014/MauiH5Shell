using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Tests;

public class BridgeNavigationStateTests
{
    private const string Home = "https://example.com/";
    private readonly BridgeNavigationState state = new();

    [Fact]
    public void RequiresSuccessfulCurrentNavigationAndMatchingOrigins()
    {
        Assert.False(state.CanReceive(Home, Home, Home));
        state.Start(1);
        state.Complete(1, true, Home, Home);
        Assert.True(state.CanReceive(Home, Home, Home));
        Assert.False(state.CanReceive("https://evil.test/", Home, Home));
        Assert.False(state.CanReceive(Home, "https://evil.test/", Home));
        Assert.False(state.CanReceive(Home, Home, "https://other.test/"));
    }

    [Fact]
    public void IgnoresStaleCompletionAndClosesDuringNavigation()
    {
        state.Start(1);
        state.Start(2);
        state.Complete(1, true, Home, Home);
        Assert.False(state.CanReceive(Home, Home, Home));
        state.Complete(2, true, Home, Home);
        Assert.True(state.CanReceive(Home, Home, Home));
        state.Start(3);
        Assert.False(state.CanReceive(Home, Home, Home));
        state.Complete(3, false, Home, Home);
        Assert.False(state.CanReceive(Home, Home, Home));
    }

    [Fact]
    public void ResetDisablesTheChannel()
    {
        state.Start(1);
        state.Complete(1, true, Home, Home);
        state.Reset();
        state.Complete(0, true, Home, Home);
        Assert.False(state.CanReceive(Home, Home, Home));
    }
}
