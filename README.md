# MauiH5Shell

面向现有 H5 系统的 .NET MAUI 通用壳项目，计划配合系列博客从零逐步构建，兼顾教学与实际使用，最终以发布到 Apple App Store 和 Google Play 为目标。

## 当前状态

目前已有基础 WebView 页面、首页地址设置、HTTP/HTTPS 导航限制和加载失败提示，默认首页为 `https://example.com/`。HTTP 未加密，仅在用户确认后保存，应优先使用 HTTPS。
已定义原生桥协议和结果模型，Windows、Android 和 Apple 平台提供同源设备信息消息通道；原生扫码页面支持相机和手工输入，主页提供语音朗读，Android 和 iOS 支持原生一次性提醒。核心库可生成 ESC/POS 指令，Windows 和 Android 支持原生网络打印，Android 支持 BLE 打印；网页设备操作尚未实现。示例不适合生产使用。
目录中的 `.gitkeep` 仅用于保留空目录，不代表功能已经实现。

## 结构

- `src/MauiH5Shell.App`：MAUI 应用、界面和平台相关实现。
- `src/MauiH5Shell.Core`：计划存放协议模型、规则和平台无关的逻辑。
- `tests/MauiH5Shell.Core.Tests`：首页地址校验测试。
- `web/shell-sdk`：预留的 H5 桥接 SDK。
- `web/demo`：预留的开发调试页面。
- `samples/demo-site`：预留的第三方 H5 接入示例。
- `docs/blog`：系列博客总序、章节概要及文章占位文件，见[系列总序](docs/blog/00-foreword.md)。
- `.github/workflows`：预留的自动化构建和发布流程。

## 构建

项目目标为 .NET 11。`global.json` 选择 .NET 11.0.100 或更新的 .NET 11 功能区段；
不会自动选择 .NET 12。构建 MAUI 应用还需要所选 SDK 的对应 MAUI 工作负载，
以及目标平台的开发工具。iOS 和 Mac Catalyst 的本机编译需要 macOS 和 Xcode。
Android 编译目标为 API 37，最低运行版本为 API 24；iOS 最低运行版本为 15.0，
Mac Catalyst 最低运行版本为 17.0。
Apple 平台应使用与所安装的 .NET Apple 工作负载匹配的 Xcode；目前验证到的
27.2.11039 工作负载需要 Xcode 27.2。商店要求和验证范围见[第二篇](docs/blog/02-create-maui-project.md)。

```powershell
dotnet workload restore .\src\MauiH5Shell.App\MauiH5Shell.App.csproj
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-windows10.0.19041.0
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-android37.0
dotnet test .\tests\MauiH5Shell.Core.Tests\MauiH5Shell.Core.Tests.csproj
```

应用标识和签名配置目前为模板占位值，发布前需按自己的应用修改。商店发布尚未提交，能否上架以届时的审核结果为准。
开源许可证尚未选定，在确定许可证及检查第三方依赖许可前不应视为已完成开源发布。


## 按章节获取代码

课程分支为 `course/v2/chapter-01` 至 `course/v2/chapter-16`，每章基于上一章增加一个提交。远程 `main` 初始指向第一章；切换前请保存自己的修改。

```powershell
git fetch origin
git switch main
git merge --ff-only origin/course/v2/chapter-02
git push origin main
```

后续按顺序快进合并各章。如果本地或远程已有其他提交，先检查历史；不要覆盖他人修改。样机也可以直接检出某一章节分支。完整开发快照保存在 `archive/pre-course-20261209`。
