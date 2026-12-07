using System.Text.Json;
using System.Text.Json.Serialization;

namespace MauiH5Shell.Core.Bridge;

public sealed record NativeResult(
    [property: JsonPropertyName("protocol")] string Protocol,
    [property: JsonPropertyName("requestId")] string RequestId,
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("data")] object? Data,
    [property: JsonPropertyName("error")] string? Error)
{
    public string ToJson() => JsonSerializer.Serialize(this);
}
