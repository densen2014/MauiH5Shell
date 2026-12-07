# MauiH5Shell

面向现有 H5 系统的 .NET MAUI 通用壳项目，计划配合系列博客从零逐步构建。

## 当前状态

目前仅创建了解决方案、MAUI 模板应用、核心类库、测试项目和功能占位目录。
应用首页仍是 MAUI 模板示例；WebView 壳、H5 桥接、扫码、提醒、语音和打印均尚未实现。
目录中的 `.gitkeep` 仅用于保留空目录，不代表功能已经实现。

## 结构

- `src/MauiH5Shell.App`：MAUI 应用、界面和平台相关实现。
- `src/MauiH5Shell.Core`：计划存放协议模型、规则和平台无关的逻辑。
- `tests/MauiH5Shell.Core.Tests`：核心逻辑测试项目，目前没有测试用例。
- `web/shell-sdk`：预留的 H5 桥接 SDK。
- `web/demo`：预留的开发调试页面。
- `samples/demo-site`：预留的第三方 H5 接入示例。
- `docs/blog`：预留的系列博客。
- `.github/workflows`：预留的自动化构建和发布流程。

## 构建

项目目标为 .NET 10。`global.json` 优先选择 .NET 10.0.400 同一功能区段的 SDK；
未安装时允许回退到较新的主版本。构建 MAUI 应用还需要所选 SDK 的对应 MAUI 工作负载，
以及目标平台的开发工具。iOS 和 Mac Catalyst 的本机编译需要 macOS 和 Xcode。

```powershell
dotnet workload restore .\src\MauiH5Shell.App\MauiH5Shell.App.csproj
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net10.0-windows10.0.19041.0
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net10.0-android
dotnet test .\tests\MauiH5Shell.Core.Tests\MauiH5Shell.Core.Tests.csproj
```

应用标识和签名配置目前为模板占位值，发布前需按自己的应用修改。
开源许可证尚未选定，在确定许可证及检查第三方依赖许可前不应视为已完成开源发布。
