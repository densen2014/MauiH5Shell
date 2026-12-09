# 第 5 篇：设计安全的原生桥接

上一篇我们让应用配置网页地址并处理加载失败。这一篇先不急着连接相机：先设计网页和原生端说什么、如何对应请求和结果，以及谁有权调用。

本章使用 `scheme://` 协议和 `mauih5shell:native-result` 事件，先实现平台无关的协议解析和结果模型。它们本身不是 WebView 传输层，下一篇会先实现 Windows 的消息通道。

## 1. 约定一次请求

这里通过自定义协议表达能力。路径是正文，查询参数携带选项及请求标识：

```text
tts://Hello%20world?voice=en&requestId=req-1
deviceinfo://?requestId=req-2
```

路径和值应由网页使用 `encodeURIComponent` 编码。每次调用生成唯一 `requestId`，才能让并发请求找到各自的结果。本项目要求 ID 非空且不超过 128 字符；重复参数和超过 8192 字符的请求会被拒绝。

新增 `src/MauiH5Shell.Core/Bridge/NativeRequest.cs`，把解析后的协议名、请求标识、正文和参数分开保存：

```csharp
public sealed record NativeRequest(
    string Protocol,
    string RequestId,
    string Payload,
    IReadOnlyDictionary<string, string> Parameters);
```

## 2. 解析并限制请求

在 `NativeProtocol.cs` 中，调用方提供实际允许的协议集合，解析器先检查长度和 `://`，再拆分正文与查询字符串：

```csharp
var separator = value.IndexOf("://", StringComparison.Ordinal);
var protocol = value[..separator].ToLowerInvariant();
if (!allowedProtocols.Contains(protocol))
{
    error = "Unsupported protocol.";
    return false;
}
```

完整实现先检查分隔符是否存在，再检查百分号编码，拒绝重复参数，最后 URL 解码并验证 `requestId`。例如：

```csharp
var allowed = new HashSet<string>(StringComparer.Ordinal) { "tts" };
if (NativeProtocol.TryParse(
    "tts://Hello%20world?voice=en&requestId=req-1",
    allowed, out var request, out var error))
{
    Console.WriteLine(request!.Payload); // Hello world
}
else
{
    Console.WriteLine(error);
}
```

解析器先去掉正文中未编码的两端 `/`，再进行解码，因此编码后的 `%2F` 会作为正文保留；查询值里的 `+` 表示空格。协议白名单需要随实际注册的功能维护，解析成功不等于请求可信，也不等于功能已经实现。

`NativeProtocol.cs` 的完整实现如下，可以直接放进核心工程的 `Bridge` 目录：

```csharp
namespace MauiH5Shell.Core.Bridge;

public static class NativeProtocol
{
    public const int MaximumRequestLength = 8192;

    public static bool TryParse(
        string? value,
        IReadOnlySet<string> allowedProtocols,
        out NativeRequest? request,
        out string error)
    {
        request = null;
        error = string.Empty;
        if (string.IsNullOrEmpty(value) || value.Length > MaximumRequestLength)
        {
            error = "Request is empty or too long.";
            return false;
        }

        var separator = value.IndexOf("://", StringComparison.Ordinal);
        if (separator <= 0)
        {
            error = "Request must use a supported protocol.";
            return false;
        }

        var protocol = value[..separator].ToLowerInvariant();
        if (!allowedProtocols.Contains(protocol))
        {
            error = "Unsupported protocol.";
            return false;
        }

        var content = value[(separator + 3)..];
        var queryStart = content.IndexOf('?');
        var encodedPayload = queryStart < 0 ? content : content[..queryStart];
        var query = queryStart < 0 ? string.Empty : content[(queryStart + 1)..];
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!HasValidEscapes(encodedPayload) || !HasValidEscapes(query))
        {
            error = "Invalid percent encoding.";
            return false;
        }

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = pair.IndexOf('=');
            var key = Uri.UnescapeDataString(equals < 0 ? pair : pair[..equals]);
            var encodedValue = equals < 0 ? string.Empty : pair[(equals + 1)..];
            var parameterValue = Uri.UnescapeDataString(encodedValue.Replace('+', ' '));
            if (string.IsNullOrWhiteSpace(key) || !parameters.TryAdd(key, parameterValue))
            {
                error = "Query parameters must have unique, nonempty names.";
                return false;
            }
        }

        if (!parameters.TryGetValue("requestId", out var requestId) ||
            string.IsNullOrWhiteSpace(requestId) || requestId.Length > 128)
        {
            error = "A requestId of at most 128 characters is required.";
            return false;
        }

        request = new NativeRequest(
            protocol,
            requestId,
            Uri.UnescapeDataString(encodedPayload.Trim('/')),
            parameters);
        return true;
    }

    private static bool HasValidEscapes(string value)
    {
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] != '%')
            {
                continue;
            }
            if (index + 2 >= value.Length ||
                !Uri.IsHexDigit(value[index + 1]) ||
                !Uri.IsHexDigit(value[index + 2]))
            {
                return false;
            }
            index += 2;
        }
        return true;
    }
}
```

## 3. 统一结果

`NativeResult.cs` 使用 JSON 特性固定外层字段名：

```csharp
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
```

使用它生成结果：

```csharp
var result = new NativeResult(
    "deviceinfo", "req-2", true,
    new { platform = "Android" }, null);
Console.WriteLine(result.ToJson());
```

结果形状：

```json
{"protocol":"deviceinfo","requestId":"req-2","ok":true,"data":{"platform":"Android"},"error":null}
```

下一篇由 Windows 平台消息通道把这个对象交给网页的 `mauih5shell:native-result` 事件。传递给 JavaScript 时必须使用安全的 JSON 序列化，不要把网页提供的字符串直接拼成脚本。

## 4. 信任边界

HTTPS 只是传输加密。授权还需要验证实际发送者的 scheme、host、有效端口及主框架身份，并处理重定向、页面切换与异步结果。普通 MAUI `Navigating` 回调不能在所有平台证明请求来自哪个 frame，因此本章不将解析器接到 WebView，也不以“上次访问的地址”替代发送者身份。调用者受信任也不能消除 XSS 风险；敏感功能仍需权限和参数限制。

## 5. 验证

`tests/MauiH5Shell.Core.Tests/NativeProtocolTests.cs` 检查 URL 解码、白名单、缺失或重复 ID、无效编码、长度限制和结果 JSON。运行：

```powershell
dotnet test .\tests\MauiH5Shell.Core.Tests\MauiH5Shell.Core.Tests.csproj
```

本章完成的是协议模型，不是端到端桥接。下一篇先完成 Windows 消息传输和设备信息；其他平台的安全传输需要分别实现。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
