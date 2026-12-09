# 第 4 篇：让壳应对断网与加载错误

## 网页打不开，接下来怎么办？

上一篇已经在 WebView 中打开网页，并实现返回和刷新。本篇继续处理用户配置地址以及加载失败后的恢复。

一个应用不能只考虑页面正常加载的情况。工厂网络可能断开，地址可能输错，站点也可能暂时不可用。

这一篇让首页可以修改，并为加载失败提供恢复入口。

## 1. 首页地址不是随便一段字符串

在核心项目中增加 `WebAddress.TryParseWeb`，用于验证无用户名和密码的 HTTP 或 HTTPS 地址。页面首页和导航使用 `TryParsePage`，另外接受本地 `file:///` 地址；无效地址不会保存或导航。

```csharp
public static bool TryParseWeb(string? value, out Uri? address)
{
    address = null;
    if (string.IsNullOrWhiteSpace(value) ||
        !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var candidate) ||
        (candidate.Scheme != Uri.UriSchemeHttps && candidate.Scheme != Uri.UriSchemeHttp) ||
        string.IsNullOrEmpty(candidate.Host) || !string.IsNullOrEmpty(candidate.UserInfo))
    {
        return false;
    }

    address = candidate;
    return true;
}
```

调用方在输入无效时保留当前设置：

```csharp
if (!WebAddress.TryParsePage(value, out var address))
{
    // 显示输入错误，不改变当前首页
    return;
}
```

使用 `Uri.TryCreate` 可以避免把字符串简单拼接当作 URL 验证。测试覆盖空值、相对地址、HTTP、文件地址和 URL 凭据等情况。HTTP 不加密，内网攻击者可读取或篡改页面和桥接请求；只有用户确认后才保存 HTTP 首页，生产环境应优先采用 HTTPS。

## 2. 保存首页

点击设置，输入 HTTP、HTTPS 或本地 `file:///` 首页并保存。应用通过 MAUI Preferences 保存地址，重新启动时读取；用户取消或输入错误时保留原设置。本地文件需要应用具有读取权限。

如果保存值不符合当前校验规则，应用使用默认首页并提示用户。从第十三篇起默认首页是内置演示。生产环境中仍应考虑配置迁移、存储异常和企业管理策略。

当前工程的设置处理方法如下；其中 `Text` 负责选择中、英、西文，`InvalidateMobileRequests` 和 `RefreshAndroidBridge` 是后续桥接章节加入的安全处理。如果正在按第四篇初始节点练习，还没有桥接实现，可先不加入对应的条件编译块，随后再补上：

```csharp
private async void OnSettingsClicked(object? sender, EventArgs e)
{
    var value = await DisplayPromptAsync(
        Text("首页地址", "Dirección de inicio", "Home address"),
        Text("请输入 HTTP、HTTPS 或 file:/// 地址", "Introduzca una dirección HTTP, HTTPS o file:///", "Enter an HTTP, HTTPS or file:/// address"),
        Text("保存", "Guardar", "Save"),
        Text("取消", "Cancelar", "Cancel"),
        initialValue: homeUrl,
        keyboard: Keyboard.Url);
    if (value is null)
    {
        return;
    }

    if (!WebAddress.TryParsePage(value, out var address))
    {
        await DisplayAlertAsync(
            Text("地址无效", "Dirección no válida", "Invalid address"),
            Text("请输入不含用户名和密码的 HTTP、HTTPS 或本地 file:/// 地址。", "Introduzca una dirección HTTP, HTTPS o file:/// local sin credenciales.", "Enter an HTTP, HTTPS or local file:/// address without credentials."),
            "OK");
        return;
    }

    if (address!.Scheme == Uri.UriSchemeHttp &&
        !await DisplayAlertAsync(Text("不安全的连接", "Conexión insegura", "Insecure connection"),
            Text("HTTP 未加密，内容可能被篡改。仍要使用吗？", "HTTP no está cifrado y puede ser modificado. ¿Continuar?", "HTTP is unencrypted and may be altered. Continue?"),
            Text("继续", "Continuar", "Continue"), Text("取消", "Cancelar", "Cancel")))
    {
        return;
    }
    Preferences.Default.Set(HomePreferenceKey, address.AbsoluteUri);
    homeUrl = address.AbsoluteUri;
#if ANDROID || IOS || MACCATALYST
    InvalidateMobileRequests();
#endif
    invalidSavedHome = false;
#if ANDROID
    RefreshAndroidBridge();
#endif
    ShowWebsite();
    Browser.Source = homeUrl;
}
```

完整字段、读取保存值和辅助方法位于 [MainPage.xaml.cs](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/MainPage.xaml.cs)；设置按钮与事件在 [MainPage.xaml](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/MainPage.xaml) 中连接。这里展示的是当前工程的方法，不要将它误认为第四篇初始节点的完整页面。

## 3. 拦截不支持的导航

WebView 的 `Navigating` 事件允许 HTTP、HTTPS 和本地 `file:///` 地址，其他协议会被取消并显示提示。不绕过 TLS 证书验证，也不将其他协议交给外部应用。

这只是页面导航的基础限制，**不是完整的网页来源隔离机制**。iframe、重定向及各平台回调行为需要分别验证；下一篇设计原生桥接时不能仅凭本事件判断请求是否可信。

对应的当前事件处理器先使移动端旧网页请求失效，再检查新地址：

```csharp
private void OnNavigating(object? sender, WebNavigatingEventArgs e)
{
    if (showingDemo && (!Browser.IsVisible || string.Equals(e.Url, "about:blank", StringComparison.OrdinalIgnoreCase)))
    {
        return;
    }
#if ANDROID || IOS || MACCATALYST
    InvalidateMobileRequests();
#endif
    if (!WebAddress.TryParsePage(e.Url, out _))
    {
        e.Cancel = true;
        ShowStatus(Text("页面地址无效。", "La dirección de la página no es válida.", "Invalid page address."));
        return;
    }

    pendingUrl = e.Url;
    StatusLabel.IsVisible = false;
}
```

## 4. 失败后如何恢复

当当前导航报告失败或超时，页面显示提示；用户可以刷新或在设置中返回首页。通过记录最近的导航 URL，避免不同 URL 的旧结果直接覆盖当前状态；同一 URL 的重叠请求仍需要更精细的跨平台处理。

当前页面默认只显示悬浮的“工具”按钮。点击可展开刷新、设置和扫码，闲置五秒后自动收起；其余原生操作仍在设置菜单中。

导航完成时，检查结果是否对应最近一次地址，再更新状态：

```csharp
private void OnNavigated(object? sender, WebNavigatedEventArgs e)
{
    if (!string.Equals(pendingUrl, e.Url, StringComparison.Ordinal))
    {
        return;
    }

    pendingUrl = null;
    if (e.Result != WebNavigationResult.Success)
    {
        ShowStatus(Text("页面加载失败，请刷新或返回首页。", "No se pudo cargar la página. Actualice o vuelva al inicio.", "Page load failed. Refresh or return home."));
    }
    else if (invalidSavedHome)
    {
        invalidSavedHome = false;
        ShowStatus(Text("保存的地址无效，请在设置中重新保存。", "La dirección guardada no es válida; vuelva a guardarla en ajustes.", "The saved address is invalid; save a new one in settings."));
    }
}
```

## 5. 验证

1. 在设置中输入有效 HTTPS 地址，确认保存后加载，重启应用后仍可使用。
2. 输入 HTTP 地址确认先出现风险提示；输入相对地址或包含凭据的地址确认被拒绝。
3. 暂时断网或使用不可访问地址，确认能看到提示并通过首页恢复。
4. 在不同平台验证导航、重定向和错误回调；不能只依赖一次构建结果。

执行核心规则测试：

```powershell
dotnet test .\tests\MauiH5Shell.Core.Tests\MauiH5Shell.Core.Tests.csproj
```

## 下一篇

页面能显示之后，如何让它安全地请求设备功能？下一篇先讨论桥接的信任边界与请求协议。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
