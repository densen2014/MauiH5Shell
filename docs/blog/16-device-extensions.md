# 第 16 篇：扫码枪与厂商设备扩展

工厂里既有相机，也有模拟键盘输入的扫码枪、Android PDA 广播扫码器和带专用 SDK 的打印机。通用壳不可能假设所有设备都使用同一种协议。

本章先做一个可以运行的扩展：扫码页面增加键盘输入框。扫码枪向焦点输入文本并发送回车后，页面按普通输入处理；手工键盘同样可以使用。它不会因为输入很快就断言来源一定是扫码枪。

## 1. 统一输入模型

`src/MauiH5Shell.Core/Scanning/ScanInput.cs` 保留原始文本和入口，完整实现如下：

```csharp
namespace MauiH5Shell.Core.Scanning;

public enum ScanInputSource
{
    Camera,
    KeyboardOrManual
}

public sealed record ScanInput(string Value, ScanInputSource Source)
{
    public const int MaximumLength = 4096;

    public static bool TryCreate(string? value, ScanInputSource source, out ScanInput? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaximumLength ||
            source is not (ScanInputSource.Camera or ScanInputSource.KeyboardOrManual))
        {
            return false;
        }

        result = new ScanInput(value, source);
        return true;
    }
}
```

`TryCreate` 拒绝空白、超过 4096 字符和非法来源，不裁剪或自动解释文本；条码中的 GS 等分隔符也不应随意删除。

## 2. 接入键盘模拟设备

`BarcodeScannerPage.xaml` 增加输入框：

```xml
<Entry x:Name="KeyboardInput"
       ReturnType="Done"
       Completed="OnKeyboardInputCompleted" />
```

相机和输入框都调用同一处理方法。页面使用 `Interlocked.Exchange` 只接受一个结果，避免相机检测和键盘回车几乎同时发生时重复处理；结果由原生页面展示，并可通过第七篇的安全桥接返回发起扫码的网页，不会自动跳转或执行命令。

配置扫码枪发送回车并把焦点放在输入框；部分设备的前后缀和结束符可配置，需根据现场设备调整。没有回车的扫码枪不能假设一定触发 `Completed`。

## 3. 厂商设备的下一步

| 入口 | 接入方式 | 需要注意 |
|---|---|---|
| Android 广播 | 厂商扫描服务向应用发送广播 | 校验 action、字段和发送方，遵循广播导出规则 |
| 厂商扫码 SDK | 调用厂商提供的 API | 版本、权限、分发许可及型号兼容性 |
| 内置打印机 | 厂商 SDK 或系统服务 | 打印协议、状态返回与 64 位库 |

这些适配器目前**没有实现**。适配器不应把广播字符串自动作为换站或原生命令；可先转换为 `ScanInput`，再由业务层决定如何处理。引入 SDK 前还需检查许可、Android App Bundle、.NET 11 兼容性，以及没有该设备时应用能否正常启动。

## 4. 测试与总结

核心测试覆盖空值、长度、来源和原始文本保留；在设备上还要验证扫码枪焦点、结束符、普通输入、并发相机识别和断连。不同型号的结果应分别记录，不把一台设备的行为推广到整个系列。

从网页承载到原生设备能力，课程强调的是清晰边界：现有能力与计划能力分开描述，平台接口按实际实现和验证逐步开放。Android BLE 测试打印和移动平台消息桥已经接入；其他蓝牙连接方式和商店发布仍需继续完善。

[返回系列总序](00-foreword.md)
