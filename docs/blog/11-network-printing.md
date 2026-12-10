# 第 11 篇：连接网络打印机

上一篇得到 ESC/POS 字节，这一篇把测试小票交给 TCP 网络连接。这里发送的是打印机 TCP 数据，不是向本地 HTTP API 发请求。

本章在 Windows 和 Android 原生界面开放文本小票打印，也允许网页提交小票内容；打印目标仍由用户在原生页面输入和确认，网页不能指定地址或端口。

## 1. 验证目标和任务

`TcpReceiptPrinter` 接受 IPv4、IPv6 和域名，不限制目标在局域网或公网。它拒绝无效主机、未指定地址、广播或组播地址、无效端口以及空或超过 65536 字节的任务。域名解析、路由、端口开放和打印机协议仍须由网络环境支持。

```csharp
if (!IsValidHost(host))
{
    throw new ArgumentException("A valid printer IP address or hostname is required.", nameof(host));
}
```

不要把这个方法直接作为任意网页的网络代理。网页请求不得指定目标，必须由用户在原生页面输入地址及端口并确认。这里的原始 TCP 不提供加密或身份认证；不应把打印端口直接暴露到公网，远程访问应使用 VPN 或其他安全通道。

## 2. 发送字节

生成器和网络传输保持独立。传输器使用一个信号量避免同一实例的任务并发，连接及写入的总等待时间为十秒：

```csharp
using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
timeout.CancelAfter(TimeSpan.FromSeconds(10));
await gate.WaitAsync(timeout.Token);
try
{
    using var client = new TcpClient();
    await client.ConnectAsync(host, port, timeout.Token);
    await using var stream = client.GetStream();
    await stream.WriteAsync(payload, timeout.Token);
}
finally
{
    gate.Release();
}
```

异常和取消向调用方传播，不自动重试。超时或断线时，设备可能已经收到部分或全部数据，结果不确定；重试前应检查打印机。

`TcpReceiptPrinter.cs` 完整代码：

```csharp
using System.Net;
using System.Net.Sockets;

namespace MauiH5Shell.Core.Printing;

public sealed class TcpReceiptPrinter
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task SendAsync(string host, int port, byte[] payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!IsValidHost(host))
        {
            throw new ArgumentException("A valid printer IP address or hostname is required.", nameof(host));
        }

        if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        if (payload.Length is < 1 or > EscPosReceipt.MaximumBytes)
        {
            throw new ArgumentException("The print job has an invalid size.", nameof(payload));
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await gate.WaitAsync(timeout.Token);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, timeout.Token);
            await using var stream = client.GetStream();
            await stream.WriteAsync(payload, timeout.Token);
        }
        finally
        {
            gate.Release();
        }
    }

    public static bool IsValidHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host) || host != host.Trim())
        {
            return false;
        }

        if (IPAddress.TryParse(host, out var address))
        {
            return !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any) &&
                !address.Equals(IPAddress.Broadcast) && !address.IsIPv6Multicast &&
                !(address.AddressFamily == AddressFamily.InterNetwork && address.GetAddressBytes()[0] is >= 224 and <= 239);
        }

        return Uri.CheckHostName(host) == UriHostNameType.Dns;
    }
}
```

## 3. 原生测试页面

主页“网络打印机”打开 `NetworkPrinterPage`，输入 IP 地址或域名、端口和内容，点击“打印小票”，确认目标和明文连接提示后发送。地址和端口在本机自动保存，重新打开页面或应用时恢复；打印前仍会校验目标并要求确认。页面默认填入 `TEST RECEIPT`，但可以修改；不会在打开时打印。不支持的系统明确显示不可用。

页面使用共享的 `PrintableReceipt` 把多行可打印 ASCII 转为 ESC/POS，拒绝控制字符、中文及超过 4096 字符的文本：

```csharp
namespace MauiH5Shell.Core.Printing;

public static class PrintableReceipt
{
    public const int MaximumTextLength = 4096;

    public static byte[] Build(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumTextLength)
        {
            throw new ArgumentException("Receipt text must contain at most 4096 characters.", nameof(text));
        }

        var normalized = text.Replace("\r\n", "\n");
        if (normalized.Any(character => character != '\n' && (character < ' ' || character > '~')))
        {
            throw new ArgumentException("Receipt text must contain printable ASCII and line breaks only.", nameof(text));
        }

        var receipt = new EscPosReceipt();
        foreach (var line in normalized.Split('\n'))
        {
            receipt.Line(line);
        }
        return receipt.Feed(3).ToArray();
    }
}
```

使用时先生成字节，再交给用户选定的目标：

```csharp
byte[] bytes = PrintableReceipt.Build("ORDER 123\nITEM A  2.00\nTOTAL   2.00");
await printer.SendAsync(host, port, bytes, cancellationToken);
```

不要把网页原文直接当作打印机指令。此处尚不支持中文渲染；若需要中文，必须针对设备字库和编码实现，或先把文字渲染成位图。发送期间页面禁止重复操作，失败不自动重试。

Android 清单声明 `ACCESS_LOCAL_NETWORK`。对于目标为 API 37 的应用，在 Android 17 及以上，用户确认发送后请求局域网运行时权限；拒绝时提示，但仍尝试连接，以便公网目标不被局域网权限阻断。局域网目标或 `.local` 域名可能需要授权。更早系统不请求这一新权限。具体策略参见 [Android 局域网权限文档](https://developer.android.com/privacy-and-security/local-network-permission)。

成功提示是“数据已发送，请检查打印机”，因为写入网络不等于打印机确认出纸。示例不发送切纸命令，避免假设设备有切刀。

## 4. 从网页请求打印

在 Windows 和 Android 上，先查询 `print` 能力，再提交可打印 ASCII 文本：

```javascript
const capabilities = await client.call("getapis");
if (capabilities.features.includes("print")) {
  const result = await client.call("print", {
    payload: "ORDER 123\nITEM A  2.00\nTOTAL   2.00",
    timeoutMs: 120000
  });
  console.log(result.sent);
}
```

完整演示见 `web/demo/print.html`。原生端验证会话、正文和参数后打开网络打印页，用户可以检查内容、输入 IP 地址或域名及端口并确认发送；普通文本可修改，结构化小票则只读，以确保确认内容与发送字节一致。不接受网页提供的地址或 ESC/POS 原始字节。网页导航后，尚未发送的请求失效；发送已经开始时不能保证撤销。一个网页请求成功发送后关闭页面，不自动重复打印。

返回 `sent: true` 表示数据已交给网络连接，不表示已出纸。关闭页面而未发送返回取消；发送发生异常后，结果可能不确定，应先检查打印机再决定是否重试。超时也不能证明没有发送。

### 校验网页请求

网络打印和下一篇的 BLE 打印共用 `BridgePrintRequest.cs`。除了原来的文本格式，也可通过 `format=structured-v1` 使用受限结构化小票；原生端根据 [StructuredReceipt.cs](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Printing/StructuredReceipt.cs) 生成命令，不接受网页直接提交原始字节。由平台桥负责检查来源并完成一次性挑战，校验类本身并不替代这些步骤。

```csharp
using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.Core.Printing;

public static class BridgePrintRequest
{
    public static bool IsValid(NativeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Parameters.TryGetValue("session", out var session) ||
            !Guid.TryParseExact(session, "N", out _) ||
            !request.Parameters.Keys.All(key => key.Equals("requestId", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("session", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("format", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        try
        {
            if (request.Parameters.TryGetValue("format", out var format))
            {
                if (format != "structured-v1")
                {
                    return false;
                }
                StructuredReceipt.Build(request.Payload);
            }
            else
            {
                PrintableReceipt.Build(request.Payload);
            }
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
```

### 打开页面并返回结果

挑战成功后，平台桥调用以下 `PrintBridge.cs`。它依协议进入网络或 BLE 页面，等待用户操作，再把结果绑定到原请求和会话。网页不能指定传输目标。

```csharp
using System.Text.Json;
using MauiH5Shell.Core.Bridge;
using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private async Task<string> PrintFromBridgeAsync(NativeRequest request, Func<bool> maySubmit)
    {
        if (printerOpen)
        {
            return PrintResult(request, false, "Printer is busy.");
        }
        try
        {
            var structured = request.Parameters.TryGetValue("format", out var format) && format == "structured-v1";
            var bytes = structured ? StructuredReceipt.Build(request.Payload) : null;
            var outcome = request.Protocol == "printble"
                ? await OpenBlePrinterAsync(request.Payload, maySubmit, bytes)
                : await OpenNetworkPrinterAsync(request.Payload, maySubmit, bytes);
            return outcome switch
            {
                NetworkPrintOutcome.Sent => PrintResult(request, true, null),
                NetworkPrintOutcome.Uncertain => PrintResult(request, false, "Print status is uncertain; check the printer before retrying."),
                _ => PrintResult(request, false, "Print cancelled.")
            };
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            return PrintResult(request, false, "Could not open printer; check the printer before retrying.");
        }
    }

    private static string PrintResult(NativeRequest request, bool ok, string? error)
    {
        request.Parameters.TryGetValue("session", out var session);
        return JsonSerializer.Serialize(new
        {
            protocol = request.Protocol,
            requestId = request.RequestId,
            ok,
            data = ok ? new { sent = true } : null,
            error,
            session
        });
    }
}
```

这是 `MainPage` 的部分实现，还需要配合 [Windows 桥](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/Platforms/Windows/MainPageBridge.cs)、[移动设备桥](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/MobileSpeechBridge.cs)、[网络打印页面](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/NetworkPrinterPage.xaml.cs)及主页的页面打开方法使用。发送前 `maySubmit` 再次检查网页是否仍然有效；成功、取消和不确定结果不能混为一谈。

## 5. 测试

核心测试使用本机临时 TCP 监听器接收字节，检查与生成器的输出完全一致；另覆盖私网范围、端口、空任务和取消。设备测试还应覆盖权限授予与撤销、连接超时、断线、缺纸、重复点击及打印机实际协议。

下一篇讨论 BLE 与网络传输的不同。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
