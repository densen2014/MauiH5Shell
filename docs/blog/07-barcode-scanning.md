# 第 7 篇：从原生页面开始扫码

扫描商品条码或二维码，是工厂里最常见的设备操作之一。FichUp 使用 `BarcodeScanning.Native.Maui` 打开原生相机页。本篇先把同一个插件接到独立的原生页面，让用户主动打开扫码器；**本章还没有把扫码开放给 H5**。在异步结果与网页文档会话绑定完成之前，不会把识别结果发送给网页。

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

新增 `BarcodeScannerPage.xaml`，将插件的 `CameraView` 放入页面：

```xml
<scanner:CameraView x:Name="CameraView"
                    OnDetectionFinished="OnDetectionFinished" />
```

页面还有状态提示和关闭按钮。主页的“扫码”按钮通过 `Navigation.PushModalAsync(new NavigationPage(new BarcodeScannerPage()))` 打开它。界面文字按中文、西班牙文和英文显示。第十六篇在这一页面增加键盘模拟扫码枪输入。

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

这里把扫码文本当作普通输入展示，不自动打开链接，也不自动执行自定义协议。未来向 H5 回传时应区分取消、权限拒绝和错误，并在异步操作完成后验证原请求仍属于当前文档；不能把扫描文本当成可信命令。

## 5. 验证

点击主页扫码，分别尝试常见二维码和商品条码、拒绝权限、关闭页面以及没有相机的情况；不同机型支持的码制以插件和设备为准。还应检查返回后台、切回前台及重复识别时的相机释放。Android 构建目前会报告插件传递依赖中的重复原生库打包警告，发布前需检查解析到的依赖和实际设备行为，不能仅凭构建成功认定扫描可用。

下一篇接入系统语音。

[返回系列总序](00-foreword.md)
