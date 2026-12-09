# 第 8 篇：让应用开口说话

上一章实现了原生扫码页面。操作员双手忙碌时，系统语音可以补充视觉提示；这一篇先从原生按钮演示 MAUI 的 `TextToSpeech.Default.SpeakAsync` 和停止操作，暂不让 H5 触发语音。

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

Android 清单增加 `android.intent.action.TTS_SERVICE` 的包可见性声明。语音引擎、语音包和音频路由由系统决定，失败时应用显示错误。这里使用系统默认语言；后续开放 H5 时可以通过 `GetLocalesAsync()` 选择匹配语言，并明确找不到语言的行为，不能假装所有语言都已安装。

## 3. 验证

核心测试覆盖空值、空白、中文、最大长度及超长输入。运行应用后，点击朗读，输入短句，再分别测试停止、连续调用、切换页面以及系统没有可用语音引擎的情况。当前实现没有 `tts://` 桥接；能力列表也不宣称网页可使用它。

下一篇研究本地提醒的调度和权限。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
