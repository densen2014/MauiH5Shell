# 第 16 篇：扫码枪与厂商设备扩展

上一章梳理了应用发布准备。回到工厂现场，既有相机，也有模拟键盘输入的扫码枪、Android PDA 广播扫码器和带专用 SDK 的打印机。通用壳不可能假设所有设备都使用同一种协议。

第七篇已经给扫码页面增加了键盘输入框。本章回顾这一扩展，并将扫码、商品、标签和小票组合成销售演示。扫码枪向焦点输入文本并发送回车后，页面按普通输入处理；手工键盘同样可以使用。它不会因为输入很快就断言来源一定是扫码枪。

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

`BarcodeScannerPage.xaml` 的完整布局把相机、状态、键盘输入和关闭按钮放在同一页面：

```xml
<?xml version="1.0" encoding="utf-8" ?>
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             xmlns:scanner="clr-namespace:BarcodeScanning;assembly=BarcodeScanning.Native.Maui"
             x:Class="MauiH5Shell.App.BarcodeScannerPage"
             Title="Scan">
    <Grid RowDefinitions="*,Auto,Auto,Auto" Padding="12" RowSpacing="8">
        <scanner:CameraView x:Name="CameraView" OnDetectionFinished="OnDetectionFinished" />
        <Label x:Name="StatusLabel" Grid.Row="1" Text="Point the camera at a barcode." />
        <Entry x:Name="KeyboardInput" Grid.Row="2" Placeholder="Barcode or keyboard scanner input"
               ReturnType="Done" Completed="OnKeyboardInputCompleted" />
        <Button x:Name="CancelButton" Grid.Row="3" Text="Close" Clicked="OnCancelClicked" />
    </Grid>
</ContentPage>
```

两个入口分别标记来源，再交给相同的验证和完成流程：

```csharp
private void OnDetectionFinished(object? sender, OnDetectionFinishedEventArg e)
{
    var value = e.BarcodeResults.FirstOrDefault()?.RawValue;
    SubmitInput(value, ScanInputSource.Camera);
}

private void OnKeyboardInputCompleted(object? sender, EventArgs e)
{
    SubmitInput(KeyboardInput.Text, ScanInputSource.KeyboardOrManual);
}
```

相机和输入框都调用同一处理方法。页面使用 `Interlocked.Exchange` 只接受一个结果，避免相机检测和键盘回车几乎同时发生时重复处理；结果由原生页面展示，并可通过第七篇的安全桥接返回发起扫码的网页。网页发起的扫码不会执行命令；主页工具栏发起的扫码还会识别下面介绍的配置命令，并要求用户确认。

`SubmitInput` 的完整代码、关闭流程和相机权限处理已在 [第 7 篇](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/07-barcode-scanning.md)展示；实际工程中的代码位于 [BarcodeScannerPage.xaml.cs](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/BarcodeScannerPage.xaml.cs)。上面的两个事件需要与该完整页面配合，不能单独作为完整页面运行。

配置扫码枪发送回车并把焦点放在输入框；部分设备的前后缀和结束符可配置，需根据现场设备调整。没有回车的扫码枪不能假设一定触发 `Completed`。

## 3. 扫码设置首页

在原生主页点击扫码，扫描下列格式的二维码即可提出修改首页的请求：

```text
mauih5shell://set-home?url=https%3A%2F%2Fexample.com%2F
```

使用 JavaScript 生成实际内容时，要对地址单独编码：

```javascript
const home = "https://example.com/app?mode=demo";
const qrText = `mauih5shell://set-home?url=${encodeURIComponent(home)}`;
console.log(qrText);
```

应用检查命令、参数和 HTTP/HTTPS 地址，再展示目标地址并等待用户确认；HTTP 地址会额外提示明文风险，取消不会更改首页。未知命令和无效地址会提示错误。普通条码仍按原来的方式展示；网页发起的扫码只返回结果，不会自行执行配置命令。命令解析见 [ScanCommand.cs](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Scanning/ScanCommand.cs)，调用和确认见 [MainPage.xaml.cs](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/MainPage.xaml.cs)。

同一白名单还支持两个无需参数的导航命令，都会先请求确认：

```text
mauih5shell://open-home
mauih5shell://refresh
```

第一个打开已保存的首页，第二个刷新当前页面。命令不允许额外参数或路径；扩展其他功能时要显式添加命令与参数校验，而不是执行任意扫码内容。

## 4. 综合销售演示

在演示首页打开“销售演示”，通过三个标签页分别维护商品、扫码或手工添加购物车，以及查看最近小票。商品及购物车保存在浏览器本地，结账只是演示，不处理支付或真实业务数据库。购物车保留加入时的名称和价格快照；标签与小票可通过网络或 BLE 打印，并由原生页面确认设备与内容。打印文本和商品名称目前限可打印 ASCII。

演示源码分别位于 [pos.html](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/web/demo/pos.html)、[pos.mjs](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/web/demo/pos.mjs) 和 [pos-model.mjs](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/web/demo/pos-model.mjs)。Windows 内置演示可使用扫码和网络打印；其他平台的内置预览不连接设备桥，需要将演示部署到配置的同源站点。

## 5. 厂商设备的下一步

| 入口 | 接入方式 | 需要注意 |
|---|---|---|
| Android 广播 | 厂商扫描服务向应用发送广播 | 校验 action、字段和发送方，遵循广播导出规则 |
| 厂商扫码 SDK | 调用厂商提供的 API | 版本、权限、分发许可及型号兼容性 |
| 内置打印机 | 厂商 SDK 或系统服务 | 打印协议、状态返回与 64 位库 |

这些适配器目前**没有实现**。适配器不应把广播字符串自动作为换站或原生命令；可先转换为 `ScanInput`，再由业务层决定如何处理。引入 SDK 前还需检查许可、Android App Bundle、.NET 11 兼容性，以及没有该设备时应用能否正常启动。

## 6. 测试与总结

核心测试覆盖空值、长度、来源和原始文本保留；在设备上还要验证扫码枪焦点、结束符、普通输入、并发相机识别和断连。不同型号的结果应分别记录，不把一台设备的行为推广到整个系列。

运行 `node --test .\web\demo\pos-model.test.mjs` 检查商品、价格、购物车快照和小票格式。

从网页承载到原生设备能力，课程强调的是清晰边界：现有能力与计划能力分开描述，平台接口按实际实现和验证逐步开放。Android BLE 测试打印和移动平台消息桥已经接入；其他蓝牙连接方式和商店发布仍需继续完善。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
