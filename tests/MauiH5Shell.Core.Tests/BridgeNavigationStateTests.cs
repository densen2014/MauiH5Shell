using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Tests;

public class BridgeNavigationStateTests
{
    private const string Home = "https://example.com/";
    private readonly BridgeNavigationState state = new();

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("https://other.test:444/page")]
    [InlineData("http://other.test/page")]
    [InlineData("file:///demo/index.html")]
    public void SuccessfulNavigationAllowsAnyCurrentPage(string page)
    {
        Assert.False(state.CanReceive(page, page));
        state.Start(1);
        state.Complete(1, true);
        Assert.True(state.CanReceive(page, page));
        Assert.False(state.CanReceive(page, Home + "different"));
        Assert.False(state.CanReceive(null, page));
        Assert.False(state.CanReceive(page, null));
    }

    [Fact]
    public void IgnoresStaleCompletionAndClosesDuringNavigation()
    {
        state.Start(1);
        state.Start(2);
        state.Complete(1, true);
        Assert.False(state.CanReceive(Home, Home));
        state.Complete(2, true);
        Assert.True(state.CanReceive(Home, Home));
        state.Start(3);
        Assert.False(state.CanReceive(Home, Home));
        state.Complete(3, false);
        Assert.False(state.CanReceive(Home, Home));
    }

    [Fact]
    public void ResetDisablesTheChannel()
    {
        state.Start(1);
        state.Complete(1, true);
        state.Reset();
        state.Complete(0, true);
        Assert.False(state.CanReceive(Home, Home));
    }
}
