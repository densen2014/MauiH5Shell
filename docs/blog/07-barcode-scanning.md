# 第 7 篇：从原生页面开始扫码

上一章我们让网页获得设备信息。现在来接入相机：扫描商品条码或二维码，是工厂里最常见的设备操作之一。本篇使用 `BarcodeScanning.Native.Maui` 打开独立的原生相机页，再通过与网页文档会话绑定的消息通道回传结果。

## 1. 添加扫码插件

在 `src/MauiH5Shell.App/MauiH5Shell.App.csproj` 添加包引用：

```xml
<PackageReference Include="BarcodeScanning.Native.Maui" Version="3.0.3" />
```

插件声明 MIT 许可证，使用前仍应检查插件及其传递依赖的许可和平台兼容性。项目构建器中启用：

```csharp
using BarcodeScanning;

builder.UseMauiApp<App>()
    .UseBarcodeScanning();
```

Android 清单声明 `CAMERA`，并将相机硬件标为非必需，让没有相机的设备仍可安装应用；iOS 和 Mac Catalyst 的 `Info.plist` 说明使用相机的用途，Mac Catalyst entitlement 包含相机权限。Windows 打包清单声明 `webcam` 能力。

## 2. 创建页面

新增 `BarcodeScannerPage.xaml`，将插件的 `CameraView`、状态、手工输入和关闭按钮放入页面：

```xml
<?xml version="1.0" encoding="utf-8" ?>
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             xmlns:scanner="clr-namespace:BarcodeScanning;assembly=BarcodeScanning.Native.Maui"
             x:Class="MauiH5Shell.App.BarcodeScannerPage"
             Title="Scan">
    <Grid RowDefinitions="*,Auto,Auto,Auto" Padding="12" RowSpacing="8">
        <scanner:CameraView x:Name="CameraView"
                            OnDetectionFinished="OnDetectionFinished" />
        <Label x:Name="StatusLabel" Grid.Row="1" Text="Point the camera at a barcode." />
        <Entry x:Name="KeyboardInput" Grid.Row="2" Placeholder="Barcode or keyboard scanner input"
               ReturnType="Done" Completed="OnKeyboardInputCompleted" />
        <Button x:Name="CancelButton" Grid.Row="3" Text="Close" Clicked="OnCancelClicked" />
    </Grid>
</ContentPage>
```

主页的“扫码”按钮通过 `Navigation.PushModalAsync(new NavigationPage(new BarcodeScannerPage()))` 打开它。界面文字按中文、西班牙文和英文显示。第十六篇进一步介绍键盘模拟扫码枪输入。

页面后台 `BarcodeScannerPage.xaml.cs` 完整代码：

```csharp
using System.Globalization;
using BarcodeScanning;
using MauiH5Shell.Core.Scanning;

namespace MauiH5Shell.App;

public partial class BarcodeScannerPage : ContentPage
{
    private readonly string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    private readonly TaskCompletionSource<ScanInput?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool closing;
    private bool active;
    private bool cameraPermitted;
    private int detected;

    public Task<ScanInput?> Result => completion.Task;

    public BarcodeScannerPage()
    {
        InitializeComponent();
        Title = Text("扫码", "Escanear", "Scan");
        StatusLabel.Text = Text("请将相机对准条码。", "Apunte la cámara al código.", "Point the camera at a barcode.");
        CancelButton.Text = Text("关闭", "Cerrar", "Close");
        KeyboardInput.Placeholder = Text("条码或扫码枪输入", "Código o entrada de escáner", "Barcode or keyboard scanner input");
        CameraView.BarcodeSymbologies = BarcodeFormats.All;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        active = true;
        try
        {
            var permission = await Permissions.CheckStatusAsync<Permissions.Camera>();
            if (permission != PermissionStatus.Granted)
            {
                permission = await Permissions.RequestAsync<Permissions.Camera>();
            }

            cameraPermitted = permission == PermissionStatus.Granted;
            if (active && !closing)
            {
                if (cameraPermitted)
                {
                    CameraView.CameraEnabled = true;
                }
                else
                {
                    StatusLabel.Text = Text("相机权限未授予。", "No se ha concedido permiso para la cámara.", "Camera permission was not granted.");
                }
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            StatusLabel.Text = Text("无法使用相机，请检查设备和权限。", "No se puede usar la cámara; compruebe el dispositivo y el permiso.", "Cannot use the camera. Check the device and camera permission.");
        }
    }

    protected override void OnDisappearing()
    {
        active = false;
        CameraView.CameraEnabled = false;
        base.OnDisappearing();
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        if (!closing)
        {
            completion.TrySetResult(null);
        }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }

    private void OnDetectionFinished(object? sender, OnDetectionFinishedEventArg e)
    {
        var value = e.BarcodeResults.FirstOrDefault()?.RawValue;
        SubmitInput(value, ScanInputSource.Camera);
    }

    private void OnKeyboardInputCompleted(object? sender, EventArgs e)
    {
        SubmitInput(KeyboardInput.Text, ScanInputSource.KeyboardOrManual);
    }

    private void SubmitInput(string? value, ScanInputSource source)
    {
        if (!ScanInput.TryCreate(value, source, out var result))
        {
            if (source == ScanInputSource.KeyboardOrManual || !string.IsNullOrWhiteSpace(value))
            {
                MainThread.BeginInvokeOnMainThread(() =>
                    StatusLabel.Text = Text("请输入不超过 4096 字符的条码。", "Introduzca un código de hasta 4096 caracteres.", "Enter a barcode of at most 4096 characters."));
            }
            return;
        }

        if (Interlocked.Exchange(ref detected, 1) != 0)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (!active || closing)
            {
                Interlocked.Exchange(ref detected, 0);
                return;
            }

            try
            {
                CameraView.CameraEnabled = false;
                await DisplayAlertAsync(Text("扫码结果", "Resultado", "Scan result"), result!.Value, "OK");
                if (active)
                {
                    await CloseAsync(result);
                }
                else
                {
                    Interlocked.Exchange(ref detected, 0);
                }
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                StatusLabel.Text = Text("无法显示扫码结果。", "No se pudo mostrar el resultado.", "Could not show the scan result.");
                Interlocked.Exchange(ref detected, 0);
                CameraView.CameraEnabled = active && cameraPermitted;
            }
        });
    }

    private async void OnCancelClicked(object? sender, EventArgs e)
    {
        await CloseAsync();
    }

    private async Task CloseAsync(ScanInput? result = null)
    {
        if (closing)
        {
            return;
        }

        closing = true;
        CameraView.CameraEnabled = false;
        try
        {
            await Navigation.PopModalAsync();
            completion.TrySetResult(result);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            closing = false;
            Interlocked.Exchange(ref detected, 0);
            CameraView.CameraEnabled = active && cameraPermitted;
            StatusLabel.Text = Text("无法关闭扫码页面，请重试。", "No se pudo cerrar el escáner; inténtelo de nuevo.", "Could not close the scanner. Try again.");
        }
    }

    private string Text(string chinese, string spanish, string english)
    {
        return language switch
        {
            "zh" => chinese,
            "es" => spanish,
            _ => english
        };
    }
}
```

页面使用的 `ScanInput.cs` 同样需要放入核心项目：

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

第十六篇会继续说明键盘和扫码枪入口。

## 3. 按需请求权限并管理相机

页面出现后才请求相机权限，获准且页面仍在显示时启动相机；未授权则显示提示。页面离开时关闭相机：

```csharp
var permission = await Permissions.CheckStatusAsync<Permissions.Camera>();
if (permission != PermissionStatus.Granted)
{
    permission = await Permissions.RequestAsync<Permissions.Camera>();
}

if (active && !closing)
{
    if (permission == PermissionStatus.Granted)
    {
        CameraView.CameraEnabled = true;
    }
    else
    {
        StatusLabel.Text = "Camera permission was not granted.";
    }
}
```

`OnDisappearing` 中把 `active` 和 `CameraEnabled` 都设为 `false`。权限对话框结束时页面可能已经关闭，因此不能无条件重新启用相机。

## 4. 只处理一次识别

摄像头连续识别多帧，同一个条码可能多次到达。页面用 `Interlocked.Exchange(ref detected, 1)` 限制每次页面会话只处理第一个非空结果，切回主线程后停止相机、显示结果并关闭页面。

这里把扫码文本当作普通输入展示，不自动打开链接，也不自动执行自定义协议。页面提供异步 `Result`，供原生调用方获取扫描结果；用户关闭或返回时返回 `null`，相机权限未授予时仍可使用键盘输入：

```csharp
var scanner = new BarcodeScannerPage();
await Navigation.PushModalAsync(new NavigationPage(scanner));
ScanInput? result = await scanner.Result;
if (result is not null)
{
    // 由调用方决定如何处理 result.Value 与 result.Source。
}
```

连续帧只产生一个结果，页面关闭成功后才完成任务；如果关闭失败，页面保留并允许用户重试。

## 5. 从网页调用

使用第十三篇的 SDK，在应用内的主页面调用。桥接不限制来源，只应加载可信页面；建议使用 HTTPS，HTTP 有明文传输及内容被篡改的风险：

```javascript
const capabilities = await client.call("getapis");
if (capabilities.features.includes("scan")) {
  try {
    const result = await client.call("scan", { timeoutMs: 120000 });
    console.log(result.value, result.source);
  } catch (error) {
    console.error(error.code, error.message);
  }
}
```

`source` 为 `Camera` 或 `KeyboardOrManual`。用户关闭扫码页时返回错误 `Scan cancelled.`；权限未授予时仍可键盘输入。只允许一个扫码页面打开，并发请求得到忙碌错误。扫码请求先通过一次性挑战确认网页会话，导航后旧结果不会交给新页面；如果网页导航发生在扫码过程中，用户仍可关闭原扫码页，但结果会被丢弃。SDK 超时不等于页面已关闭；不能把扫描文本当成可信命令或 HTML。

## 6. 验证

点击主页扫码，分别尝试常见二维码和商品条码、拒绝权限、关闭页面以及没有相机的情况；不同机型支持的码制以插件和设备为准。还应检查返回后台、切回前台及重复识别时的相机释放。Android 构建目前会报告插件传递依赖中的重复原生库打包警告，发布前需检查解析到的依赖和实际设备行为，不能仅凭构建成功认定扫描可用。

下一篇接入系统语音。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
