using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Tests;

public class BridgeChallengeStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly NativeRequest Request = new("tts", "request", "hello", new Dictionary<string, string>());

    [Fact]
    public void ChallengeIsRandomAndSingleUse()
    {
        var store = new BridgeChallengeStore();
        var first = store.Create(Request, 1, Now);
        var second = store.Create(Request, 1, Now);
        Assert.NotEqual(first, second);
        Assert.Equal(64, first.Length);
        Assert.Equal(Request, store.Consume(first, "request", 1, Now));
        Assert.Null(store.Consume(first, "request", 1, Now));
    }

    [Fact]
    public void RejectsWrongIdNavigationAndExpiry()
    {
        var store = new BridgeChallengeStore();
        var wrongId = store.Create(Request, 1, Now);
        var wrongNavigation = store.Create(Request, 1, Now);
        var expired = store.Create(Request, 1, Now);
        Assert.Null(store.Consume(wrongId, "other", 1, Now));
        Assert.Null(store.Consume(wrongNavigation, "request", 2, Now));
        Assert.Null(store.Consume(expired, "request", 1, Now.AddSeconds(15)));
    }

    [Fact]
    public void LimitsPendingAndCanClearOrExpireThem()
    {
        var store = new BridgeChallengeStore();
        for (var i = 0; i < 32; i++)
        {
            store.Create(Request, 1, Now);
        }
        Assert.Throws<InvalidOperationException>(() => store.Create(Request, 1, Now));
        var token = store.Create(Request, 2, Now.AddSeconds(15));
        store.Clear();
        Assert.Null(store.Consume(token, "request", 2, Now.AddSeconds(15)));
    }
}
