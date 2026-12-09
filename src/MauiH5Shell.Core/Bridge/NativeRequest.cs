namespace MauiH5Shell.Core.Bridge;

public sealed record NativeRequest(
    string Protocol,
    string RequestId,
    string Payload,
    IReadOnlyDictionary<string, string> Parameters);
