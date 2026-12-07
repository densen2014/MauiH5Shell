# MauiH5Shell

面向现有 H5 系统的 .NET MAUI 通用壳项目，计划配合系列博客从零逐步构建，兼顾教学与实际使用，最终以发布到 Apple App Store 和 Google Play 为目标。

## 当前状态

目前已有基础 WebView 页面、首页地址设置、HTTPS 导航限制和加载失败提示，默认首页为 `https://example.com/`。
已增加 FichUp 风格的协议解析和结果模型，并为 Windows、Android、iOS 和 Mac Catalyst 实现消息通道，支持 `getapis`、`deviceinfo`、`tts` 和 `scan`；Android 需要支持 Web Message Listener 的系统 WebView。Android/iOS 还支持经用户确认的 H5 一次性提醒，Windows/Android 支持经用户确认的 H5 网络小票打印，Android 支持经用户确认的 H5 BLE 小票打印。H5 朗读、扫码、提醒和打印使用文档会话挑战。原生界面提供相机及键盘输入扫码、朗读和 Android/iOS 多条一次性提醒；ESC/POS 核心支持 ASCII 文本、内置二维码、RGBA 转黑白点阵及栅格图像命令，Windows 和 Android 原生界面可向用户确认的本地 IPv4 目标发送自定义 ASCII 小票。Android 打印页面由用户选择 BLE 设备及带响应写入特征；不支持蓝牙经典或仅无响应写入的设备。示例不适合生产使用。

## 按章节获取代码

课程快照分支名为 `course/chapter-01` 至 `course/chapter-16`。它们按顺序形成一条历史：每个分支包含上一章的代码，并增加一个该章节的提交。远程 `main` 从课程起点开始，按博客进度每天合并一个章节。例如第一天：

```powershell
git fetch origin
git switch main
git pull --ff-only origin main
git merge --ff-only origin/course/chapter-01
git push origin main
```

第二天同样先更新 `main`，再依次合并 `origin/course/chapter-02`，后续章节以此类推。`--ff-only` 要求主线仍处于上一章节；如果主线上有其他提交，先检查差异，不要强制推送。可在 GitHub 上以 `main` 为目标建立当天的拉取请求；若通过合并提交而不是快进合并，后续可继续按顺序创建拉取请求，但本地的 `--ff-only` 命令不再适用。样机只需在当天合并后拉取 `main`，或单独检出某个章节分支进行预览。切换或拉取前请先保存自己的修改。

当前开发工作区的本地 `main` 保留了原有完整历史，不能直接用上面的快进命令当作课程起点；请在新克隆中操作，或先核对本地和远程分支状态。

前 15 个分支重现各章原始教学节点；它们的文章和代码是当时的版本，**不包含后续增强**。第 16 章分支收录最新代码和完整修订文章，因此除了键盘扫码枪，还集中包含后续跨平台桥接、H5 能力和打印等完善，变更比单篇大。不能把最新文章里的所有功能当作前面节点已实现。各设备能力和商店发布仍需在目标环境验证，见[系列总序](docs/blog/00-foreword.md)。
目录中的 `.gitkeep` 仅用于保留空目录，不代表功能已经实现。

## 结构

- `src/MauiH5Shell.App`：MAUI 应用、界面和平台相关实现。
- `src/MauiH5Shell.Core`：协议模型、解析规则和其他平台无关的逻辑。
- `tests/MauiH5Shell.Core.Tests`：核心逻辑测试项目，覆盖 HTTPS 地址校验和协议解析。
- `web/shell-sdk`：Windows WebView2、Android WebKit 和 Apple WebKit 消息通道 SDK 与 Node.js 测试。
- `web/demo`：设备信息、朗读、扫码、提醒和打印演示页，需要部署在已配置的 HTTPS 首页同源站点。
- `samples/demo-site`：预留的第三方 H5 接入示例。
- `docs/blog`：系列博客总序及各章正文，见[系列总序](docs/blog/00-foreword.md)。各章介绍现有实现，也说明尚待实现及发布前需要补充的部分。
- `.github/workflows`：核心库和 H5 SDK 自动化测试；尚未配置应用构建及签名发布。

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
node --test .\web\shell-sdk\shell-sdk.test.mjs
```

应用标识和签名配置目前为模板占位值，发布前需按自己的应用修改。商店发布尚未提交，能否上架以届时的审核结果为准。
开源许可证尚未选定，在确定许可证及检查第三方依赖许可前不应视为已完成开源发布。
