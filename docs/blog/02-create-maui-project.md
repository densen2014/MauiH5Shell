# 第 2 篇：创建第一个 MAUI 项目

## 先让应用运行起来

上一篇明确了 H5 壳的职责和上架目标。本篇先准备工具链并建立工程，为后续网页和设备能力打好基础。

在加入 WebView、扫码和打印之前，先确认开发环境和工程基础正常。

本篇使用 **.NET 11 和 .NET MAUI 11**，从一开始考虑 2027 年商店提交要求。不同平台需要各自的工具链：Windows 可用于构建 Windows 和 Android 应用；本机编译 iOS 和 Mac Catalyst 则需要 macOS、Xcode 和相应工作负载。

## 商店目标与最低运行版本

截至 2026 年 12 月 7 日，参考官方已公布的信息：

- **Apple：** 自 2027 年 4 月起，上传到 App Store Connect 的 iOS/iPadOS 应用需使用 iOS/iPadOS 27 SDK 或更高版本构建，最低支持 iOS 15 或更高版本。项目保持 iOS 15 和 Mac Catalyst 17 的最低运行版本，已有 MAUI scene 配置。详见 [Apple 提交说明](https://developer.apple.com/app-store/submitting/)。
- **Google Play：** Android Developers 官方博客说明，2027 年 8 月起新应用和更新需面向 Android 17，即 API 37；项目显式选择 `net11.0-android37.0`。当前最低运行版本是 Android API 24，这是 MAUI 11 的设备支持下限，不是商店的 target SDK 要求。详见 [Android 官方说明](https://android-developers.googleblog.com/2026/02/prepare-your-app-for-resizability-and.html)。

**编译 SDK / target SDK 与最低运行版本不是同一个概念。** 选择 API 37 不代表放弃 API 24 至 36 的设备；具体兼容性仍需测试。商店规则可能变化，提交前必须再次核对。

Android 17 大屏适配及 2027 年 Google Play 的内存、代码优化和适用时的登录恢复要求，需要随功能开发与发布流程逐项验证；不能仅靠更改目标版本就声称符合要求。参考 [Google Play 技术质量要求](https://support.google.com/googleplay/android-developer/answer/17492799?hl=en)。

## 1. 检查 SDK

在项目根目录执行：

```powershell
dotnet --list-sdks
dotnet --version
```

仓库中的 `global.json` 指定 .NET 11.0.100，并允许选择更新的 .NET 11 功能区段。`dotnet --version` 应显示选中的 .NET 11 SDK。如果没有匹配版本，先按官方说明安装 SDK，再重新打开终端。

## 2. 准备 MAUI 工作负载

SDK 与 MAUI 工作负载是两回事。安装好 SDK 后，在项目根目录执行：

```powershell
dotnet workload restore .\src\MauiH5Shell.App\MauiH5Shell.App.csproj
dotnet workload list
```

根据目标平台准备 Android 17 SDK、模拟器或设备；Apple 平台还需要匹配版本的 Xcode。例如，已发布的 .NET 11 Apple 工作负载 27.2.11039 需要 Xcode 27.2 和 macOS 26.6 或更高版本；不要假定不同 Xcode 和工作负载版本可以混用。具体工作负载安装和配套版本见 [.NET Apple 发行说明](https://github.com/dotnet/macios/releases/tag/dotnet-11.0.1xx-xcode27.2.11039) 和 [.NET MAUI 安装文档](https://learn.microsoft.com/dotnet/maui/get-started/installation)。

## 从空目录创建工程

如果想亲自从头建立工程，先进入一个**新的空目录**，再执行以下命令；已有仓库不要重复运行，以免覆盖现有文件：

```powershell
dotnet new sln -n MauiH5Shell --format sln
dotnet new maui -n MauiH5Shell.App -o .\src\MauiH5Shell.App -f net11.0
dotnet new classlib -n MauiH5Shell.Core -o .\src\MauiH5Shell.Core -f net11.0
dotnet new xunit -n MauiH5Shell.Core.Tests -o .\tests\MauiH5Shell.Core.Tests -f net11.0
dotnet sln .\MauiH5Shell.sln add .\src\MauiH5Shell.App\MauiH5Shell.App.csproj .\src\MauiH5Shell.Core\MauiH5Shell.Core.csproj .\tests\MauiH5Shell.Core.Tests\MauiH5Shell.Core.Tests.csproj
dotnet add .\src\MauiH5Shell.App\MauiH5Shell.App.csproj reference .\src\MauiH5Shell.Core\MauiH5Shell.Core.csproj
dotnet add .\tests\MauiH5Shell.Core.Tests\MauiH5Shell.Core.Tests.csproj reference .\src\MauiH5Shell.Core\MauiH5Shell.Core.csproj
```

模板只是起点，生成的包版本及目标框架可能随 SDK 改变；以仓库中的 `global.json` 和工程文件为准，按本文前面的目标 SDK 与最低版本调整。后续章节再添加插件，不要一开始就安装所有设备依赖。

## 3. 认识工程

打开 `MauiH5Shell.sln`：

```text
src/
  MauiH5Shell.App/        MAUI 应用、界面和平台代码
  MauiH5Shell.Core/       不依赖 MAUI UI 的核心逻辑
tests/
  MauiH5Shell.Core.Tests/ 核心逻辑测试工程
docs/blog/                系列文章
web/                      未来的网页 SDK 和调试页面
```

应用工程的 `MauiProgram.cs` 负责构造 MAUI 应用；`App.xaml`、`AppShell.xaml` 和 `MainPage.xaml` 组成当前模板页面；`Platforms` 存放平台入口。

此时核心库和测试工程只是起点，扫码、提醒、打印和桥接还没有实现。

## 4. 构建项目

Windows：

```powershell
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-windows10.0.19041.0
```

Android：

```powershell
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-android37.0
```

构建成功后，在 IDE 中选择目标模拟器或设备并运行；首次运行仍需要平台工具、设备授权和模拟器配置。

在 macOS 上，准备好 Xcode 和工作负载后，可分别构建 Apple 目标：

```bash
dotnet build ./src/MauiH5Shell.App/MauiH5Shell.App.csproj -f net11.0-ios
dotnet build ./src/MauiH5Shell.App/MauiH5Shell.App.csproj -f net11.0-maccatalyst
```

Apple 构建及签名依赖实际使用的工具链和设备；这里的命令不代表已经完成 Apple 平台实机验证。

## 5. 看到什么才算成功

运行后应看到 MAUI 模板的欢迎页面和计数按钮。点击按钮可以看到计数变化。这说明应用已启动，但还不是 H5 壳。

在本篇的初始阶段，测试项目用于承载后续测试；完整仓库已包含核心和网页 SDK 测试。Windows 与 Android 构建不等同于设备实测，商店打包和审核也需要单独完成。

## 下一篇

接下来将把网页放进应用，从最基本的 WebView 页面开始。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
