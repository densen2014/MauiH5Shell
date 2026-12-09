# 第 8 篇：让应用开口说话

上一章让网页能够取得扫码结果。操作员双手忙碌时，系统语音也可以补充视觉提示。本篇使用 MAUI 的 `TextToSpeech.Default.SpeakAsync`，先从原生按钮演示朗读和停止，再通过各平台消息桥接入 H5 朗读。

## 1. 约束输入

`src/MauiH5Shell.Core/Speech/SpeechText.cs` 把输入规则放在与平台无关的核心库：

```csharp
public const int MaximumLength = 1000;

public static bool IsValid(string? text)
{
    return !string.IsNullOrWhiteSpace(text) && text.Length <= MaximumLength;
}
```

不要默认朗读密码、个人资料或完整订单；声音可能被周围的人听到。本例由用户主动输入。

## 2. 使用系统语音

主页新增“朗读”和“停止朗读”按钮。用户输入后，检查内容，创建取消令牌并调用系统语音：

```csharp
using var cancellation = new CancellationTokenSource();
speechCancellation = cancellation;
StopSpeechButton.IsEnabled = true;
try
{
    await TextToSpeech.Default.SpeakAsync(value, cancelToken: cancellation.Token);
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
}
finally
{
    speechCancellation = null;
    StopSpeechButton.IsEnabled = false;
}
```

朗读按钮在一次请求期间禁用，避免并发语音交叠；用户点击停止时调用 `speechCancellation?.Cancel()`。页面离开时同样请求取消。取消是对系统引擎发出的请求，并不保证每个引擎都立即停止。

Android 清单增加 `android.intent.action.TTS_SERVICE` 的包可见性声明。语音引擎、语音包和音频路由由系统决定，失败时应用显示错误。原生按钮使用系统默认语言。

## 3. 从网页安全调用

能力列表包含 `tts`。网页使用第十三篇的 SDK，先检查能力，再发送要朗读的短句：

```javascript
const capabilities = await client.call("getapis");
if (capabilities.features.includes("tts")) {
  await client.call("tts", {
    payload: "Ready to work",
    parameters: { voice: "en" },
    timeoutMs: 120000
  });
}
```

`voice` 可省略；指定后使用 `GetLocalesAsync()` 查找语言，找不到时返回错误而不静默改用其他语言。成功结果包含 `text` 和 `voice`。原生界面与网页朗读互斥；按原生停止按钮可以请求取消。

为了避免同源页面导航后排队的旧请求触发朗读，SDK 为每次朗读生成随机会话标识。原生端生成一次性随机挑战并发回网页，只有仍持有原请求和会话标识的 SDK 才确认挑战；原生端绑定导航代次、校验时限并只接受一次确认。导航开始时清除挑战、取消正在进行的网页朗读，也不向新页面发送旧结果。这些检查并不能防止受信站点本身的 XSS；网页应避免朗读敏感内容，并自行限制调用频率。

`BridgeChallengeStore.cs` 的完整实现如下，扫码和提醒也复用它：

```csharp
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
```

挑战仓库由各平台桥在 UI 线程使用；它不是跨线程共享的并发集合。平台桥还要验证消息来源并在使用结果时重新检查导航状态，仅复制这一类不足以完成授权。

`web/demo/speech.html` 展示能力检查和调用。SDK 默认 15 秒超时，较长朗读示例显式使用 120 秒；超时并不保证系统语音已停止。Android 和 Apple 分别通过框架绑定的消息回复通道传递挑战及结果。

## 4. 验证

核心测试覆盖空值、空白、中文、最大长度及超长输入，以及挑战过期、导航变更和重放；SDK 测试覆盖错误会话和重复挑战。运行应用后，还需分别测试停止、连续调用、导航切换以及系统没有可用语音引擎的情况。

下一篇研究本地提醒的调度和权限。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
