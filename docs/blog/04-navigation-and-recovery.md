# 第 4 篇：让壳应对断网与加载错误

## 网页打不开，接下来怎么办？

一个应用不能只考虑页面正常加载的情况。工厂网络可能断开，地址可能输错，站点也可能暂时不可用。

这一篇让首页可以修改，并为加载失败提供恢复入口。

## 1. 首页地址不是随便一段字符串

在核心项目中增加 `WebAddress.TryParseHttps`。它要求绝对 HTTPS 地址、非空主机，且不允许在 URL 中包含用户名或密码。地址无效时，设置页面明确提示，不保存、不导航。

```csharp
public static bool TryParseHttps(string? value, out Uri? address)
{
    address = null;
    if (string.IsNullOrWhiteSpace(value)
        || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var candidate)
        || candidate.Scheme != Uri.UriSchemeHttps
        || string.IsNullOrEmpty(candidate.Host)
        || !string.IsNullOrEmpty(candidate.UserInfo))
    {
        return false;
    }

    address = candidate;
    return true;
}
```

调用方在输入无效时保留当前设置：

```csharp
if (!WebAddress.TryParseHttps(value, out var address))
{
    // 显示输入错误，不改变当前首页
    return;
}
```

使用 `Uri.TryCreate` 可以避免把字符串简单拼接当作 URL 验证。测试覆盖空值、相对地址、HTTP、文件地址和 URL 凭据等情况。

## 2. 保存首页

点击设置，输入 HTTPS 首页并保存。应用通过 MAUI Preferences 保存地址，重新启动时读取；用户取消或输入错误时保留原设置。

如果保存值不符合当前校验规则，应用使用默认首页并提示用户。生产环境中仍应考虑配置迁移、存储异常和企业管理策略。

## 3. 拦截不支持的导航

WebView 的 `Navigating` 事件检查目标 URL：不是有效 HTTPS 地址时取消导航并显示提示。此阶段不绕过 TLS 证书验证，也不将其他协议交给外部应用。

这只是页面导航的基础限制，**不是完整的网页来源隔离机制**。iframe、重定向及各平台回调行为需要分别验证；下一篇设计原生桥接时不能仅凭本事件判断请求是否可信。

## 4. 失败后如何恢复

当当前导航报告失败或超时，页面显示提示；用户可以刷新或返回首页。导航结束后也会更新返回按钮状态。通过记录最近的导航 URL，避免不同 URL 的旧结果直接覆盖当前状态；同一 URL 的重叠请求仍需要更精细的跨平台处理。

随着扫码、朗读和提醒入口增加，工具栏采用横向滚动，而不是不断增加按钮行。这样在窄屏上仍可滑动访问所有操作，并给网页保留主要空间。

## 5. 验证

1. 在设置中输入有效 HTTPS 地址，确认保存后加载，重启应用后仍可使用。
2. 输入 HTTP、相对地址和包含凭据的地址，确认被拒绝。
3. 暂时断网或使用不可访问地址，确认能看到提示并通过首页恢复。
4. 在不同平台验证导航、重定向和错误回调；不能只依赖一次构建结果。

执行核心规则测试：

```powershell
dotnet test .\tests\MauiH5Shell.Core.Tests\MauiH5Shell.Core.Tests.csproj
```

## 下一篇

页面能显示之后，如何让它安全地请求设备功能？下一篇先讨论桥接的信任边界与请求协议。

[返回系列总序](00-foreword.md)
