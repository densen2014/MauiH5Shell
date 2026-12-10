# 第 6 篇：从设备信息完成第一次调用

第五篇定义了请求和结果，本篇在 Windows、Android 和 Apple 平台接入消息通道，让网页查询实际支持的能力和设备信息。这里使用 `scheme://` 请求及 `mauih5shell:native-result` 结果事件，不通过 `location.href` 导航。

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

例如 `https://example.com:443/a` 与 `https://example.com/` 同源，而 `https://example.com:444/` 和 `https://example.com.evil.test/` 不同源。本章保留来源比较工具用于理解来源，但桥接不以首页来源授权。默认首页只是示例；实际使用时应加载自己控制的 HTTPS 网站。

## 2. 管理导航生命周期

`Platforms/Windows/MainPageBridge.cs` 在 WebView handler 创建后订阅 `CoreWebView2`。主页面导航开始时关闭桥接，只有最新一次导航成功完成后才重新开放：

```csharp
private void OnBridgeNavigationStarting(
    CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
{
    bridgeNavigation.Start(args.NavigationId);
}

private void OnBridgeNavigationCompleted(
    CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
{
    bridgeNavigation.Complete(args.NavigationId, args.IsSuccess);
}
```

`BridgeNavigationState` 实现并测试这些状态转换：新导航开始关闭通道，旧导航的迟到结果不改变状态。处理消息时检查是否来自当前页面，而不要求与首页同源。异步能力还需在返回前检查导航代次，并绑定文档会话。

## 3. 注册两项真实能力

白名单现在只有 `getapis` 与 `deviceinfo`。前者返回当前注册的名称，后者使用 MAUI Essentials 读取平台、系统版本和应用版本：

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

## 4. 运行演示

将 `web/demo/device-info.html` 部署到自己的 HTTPS 站点，并把应用首页设置为该页面。网页先监听 WebView2 消息，再把其结果转换为 DOM 事件：

```javascript
window.chrome.webview.addEventListener("message", event => {
  window.dispatchEvent(new CustomEvent("mauih5shell:native-result", {
    detail: event.data
  }));
});
window.addEventListener("mauih5shell:native-result", ({ detail }) => {
  console.log(detail.protocol, detail.requestId, detail.ok, detail.data, detail.error);
});
window.chrome.webview.postMessage(
  `deviceinfo://?requestId=${encodeURIComponent(crypto.randomUUID())}`
);
```

Android 和 Apple 的调用方式可参考完整演示文件。普通浏览器没有原生消息通道。本地文件能否加载取决于平台权限及 WebView 限制；HTTP 不加密，生产环境应优先采用 HTTPS。

## 5. 检查安全边界

核心测试覆盖不同协议和导航状态。部署时还需用不同来源页面、iframe、重定向及导航重叠实际验证。开放桥接来源会让不可信页面获得原生能力；扫码、通知和打印仍需要适当授权、参数校验及用户确认。

本章只实现低敏感设备信息通道。下一篇开始接入扫码，后续异步能力还需要文档会话保护和用户确认。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
