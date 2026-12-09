using System.Security.Cryptography;

namespace MauiH5Shell.Core.Bridge;

public sealed class BridgeChallengeStore
{
    private const int MaximumPending = 32;
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(15);
    private readonly Dictionary<string, Challenge> pending = new(StringComparer.Ordinal);

    public string Create(NativeRequest request, long navigationGeneration, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(request);
        foreach (var key in pending.Where(pair => pair.Value.ExpiresAt <= now).Select(pair => pair.Key).ToArray())
        {
            pending.Remove(key);
        }
        if (pending.Count >= MaximumPending)
        {
            throw new InvalidOperationException("Too many pending native requests.");
        }

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        pending.Add(token, new Challenge(request, navigationGeneration, now + Lifetime));
        return token;
    }

    public NativeRequest? Consume(string token, string requestId, long navigationGeneration, DateTimeOffset now)
    {
        if (!pending.Remove(token, out var challenge))
        {
            return null;
        }
        return challenge.NavigationGeneration == navigationGeneration &&
            challenge.ExpiresAt > now &&
            string.Equals(challenge.Request.RequestId, requestId, StringComparison.Ordinal)
                ? challenge.Request
                : null;
    }

    public void Clear() => pending.Clear();

    private sealed record Challenge(NativeRequest Request, long NavigationGeneration, DateTimeOffset ExpiresAt);
}
