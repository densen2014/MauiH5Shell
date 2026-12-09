# 第 6 篇：从设备信息完成第一次调用

第五篇定义了请求和结果，本篇在 Windows、Android 和 Apple 平台上把它们接起来，让网页查询实际支持的能力和设备信息。这里使用 `scheme://` 请求及 `mauih5shell:native-result` 事件，使用平台消息通道传输，不通过 `location.href` 导航。

## 1. 为什么选择消息通道？

网页发送：

```javascript
window.chrome.webview.postMessage("deviceinfo://?requestId=req-1");
```

WebView2 的主 WebView `WebMessageReceived` 提供消息文档的 `Source`。原生端只处理主 WebView 的事件并检查当前页面；Android 和 Apple 检查主框架与活动 WebView。桥接不限制来源，因此恶意页面或存在 XSS 的页面也能调用原生能力，应用只能加载可信内容。

`src/MauiH5Shell.Core/Bridge/TrustedOrigin.cs` 复用 HTTP/HTTPS 地址检查，并比较协议、规范化主机与有效端口：

```csharp
return WebAddress.TryParseWeb(source, out var sourceUri) &&
    WebAddress.TryParseWeb(configuredHome, out var homeUri) &&
    sourceUri!.Scheme == homeUri!.Scheme &&
    string.Equals(sourceUri!.IdnHost, homeUri!.IdnHost, StringComparison.OrdinalIgnoreCase) &&
    sourceUri.Port == homeUri.Port;
```

例如 `https://example.com:443/a` 与 `https://example.com/` 同源，而 `https://example.com:444/` 和 `https://example.com.evil.test/` 不同源。桥接不以首页来源授权，实际使用时应加载自己控制的 HTTPS 网站。

## 2. 管理导航生命周期

`Platforms/Windows/MainPageBridge.cs` 在 WebView handler 创建后订阅 `CoreWebView2`。主页面导航开始时关闭桥接，只有最新一次导航成功完成后才重新开放：

```csharp
private void OnBridgeNavigationStarting(
    CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
{
    InvalidateBridgeRequests();
    bridgeNavigation.Start(args.NavigationId);
}

private void OnBridgeNavigationCompleted(
    CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
{
    bridgeNavigation.Complete(args.NavigationId, args.IsSuccess);
}
```

`BridgeNavigationState` 实现并测试这些状态转换：新导航开始关闭通道，旧导航的迟到结果不改变状态。处理消息时检查是否来自当前页面，而不要求与首页同源。`InvalidateBridgeRequests` 使旧会话挑战失效并取消网页朗读；异步能力还需绑定文档会话。

`BridgeNavigationState.cs` 完整代码：

```csharp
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
```

Android 使用 AndroidX WebKit 的 `AddWebMessageListener` 注入 `window.MauiH5Shell`，允许所有来源，回调只处理活动 WebView 的主框架；结果通过 `JavaScriptReplyProxy` 返回。系统 WebView 不支持 `WEB_MESSAGE_LISTENER` 时显示通道不可用。

Apple 的 `WKWebView` 使用 `IWKScriptMessageHandlerWithReply` 接收消息并回复 JavaScript Promise。回调检查主框架、活动 WebView 及页面生命周期，不限制来源。

## 3. 注册两项真实能力

本篇先介绍 `getapis` 与 `deviceinfo`。前者返回当前平台实际注册的名称，后者使用 MAUI Essentials 读取平台、系统版本和应用版本；后续章节添加扫码、朗读及部分平台的提醒：

```csharp
new
{
    platform = DeviceInfo.Current.Platform.ToString(),
    osVersion = DeviceInfo.Current.VersionString,
    appVersion = AppInfo.Current.VersionString,
    appBuild = AppInfo.Current.BuildString
}
```

`osVersion` 与 `appVersion` 含义不同。这里不采集设备唯一标识，也不申请额外权限。原生端用 `NativeResult.ToJson()` 序列化后调用 `PostWebMessageAsJson`，不拼接执行 JavaScript；失败时以 `ok: false` 返回通用错误。

下面是 `NativeDeviceBridge.cs` 的完整处理器；平台传入自己的能力集合，因此不会把不支持的功能写进结果：

```csharp
using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.App;

internal static class NativeDeviceBridge
{
    internal static readonly IReadOnlySet<string> SupportedProtocols =
        new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo" };

    internal static NativeResult Handle(NativeRequest request, IReadOnlySet<string>? supportedProtocols = null)
    {
        try
        {
            object data = request.Protocol switch
            {
                "getapis" => new
                {
                    protocolVersion = 1,
                    platform = DeviceInfo.Current.Platform.ToString(),
                    features = (supportedProtocols ?? SupportedProtocols).OrderBy(name => name).ToArray()
                },
                "deviceinfo" => new
                {
                    platform = DeviceInfo.Current.Platform.ToString(),
                    osVersion = DeviceInfo.Current.VersionString,
                    appVersion = AppInfo.Current.VersionString,
                    appBuild = AppInfo.Current.BuildString
                },
                _ => throw new InvalidOperationException("Unsupported native protocol.")
            };
            return new NativeResult(request.Protocol, request.RequestId, true, data, null);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            return new NativeResult(request.Protocol, request.RequestId, false, null, "Native operation failed.");
        }
    }
}
```

## 4. 运行演示

将 `web/demo/device-info.html` 与 `web/shell-sdk/shell-sdk.mjs` 按原目录关系部署到自己的站点，并把应用首页设置为该页面。优先使用 HTTPS；HTTP 只在了解明文风险后使用。第十三篇的 SDK 会将平台消息转换为 DOM 事件。以下是直接使用 Windows 消息通道的独立示例：

```javascript
window.chrome.webview.addEventListener("message", event => {
  window.dispatchEvent(new CustomEvent("mauih5shell:native-result", {
    detail: event.data
  }));
});
window.addEventListener("mauih5shell:native-result", ({ detail }) => {
  console.log(detail.protocol, detail.requestId, detail.ok, detail.data, detail.error);
});
const bytes = crypto.getRandomValues(new Uint8Array(16));
const requestId = Array.from(bytes, byte => byte.toString(16).padStart(2, "0")).join("");
window.chrome.webview.postMessage(`deviceinfo://?requestId=${requestId}`);
```

Android 和 Apple 的调用方式可参考完整演示文件。普通浏览器没有原生消息通道。本地文件能否加载取决于平台权限及 WebView 限制；HTTP 不加密，生产环境应优先采用 HTTPS。

## 5. 检查安全边界

核心测试覆盖不同协议和导航状态。部署时还需用不同来源页面、iframe、重定向及导航重叠实际验证。开放桥接来源会让不可信页面获得原生能力；扫码、通知和打印仍需要适当授权、参数校验及用户确认。

本章实现各平台的低敏感设备信息通道；下一篇将复用桥接，让网页请求相机扫码并接收结果。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
