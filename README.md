# MauiH5Shell

**DensenDock** 是面向多业务场景的 MAUI Hybrid Application Shell，提供 H5 页面容器与 Native / JavaScript Bridge，让网页调用扫码、设备信息、朗读、提醒、打印等原生设备能力。支持 Android PDA 的相机及键盘式扫码输入，可作为多个 H5 业务模块的统一入口；具体能力因平台和设备而异。

请阅读[功能与网页对接指南](docs/integration-guide.md)：包含平台能力、SDK/API 示例、限制、安全与发布前注意事项。

**原生桥不限制网页来源**，不可信页面或存在 XSS 的页面可调用原生能力；只加载可信内容并优先使用 HTTPS。商店上架和生产安全尚需进一步验证。

## 按章节获取代码

课程分支为 `course/v2/chapter-01` 至 `course/v2/chapter-16`，按顺序形成一条线性历史。`main` 初始指向第一章；每个分支在上一章基础上增加一个提交。切换前请先保存自己的修改。

```powershell
git fetch origin
git switch main
git merge --ff-only origin/course/v2/chapter-02
```

随后依次合并第三章及之后的分支，再按自己的发布计划推送 `main`。`--ff-only` 要求本地 `main` 仍处于上一章节且没有额外提交；如果存在其他提交，先检查历史。样机也可以直接拉取对应章节分支。

每章文章对应当时可运行的代码；第十三章整合网页 SDK 和设备桥，第十六章增加综合销售演示。完整开发快照保存在 `archive/pre-course-20261209`。
目录中的 `.gitkeep` 仅用于保留空目录，不代表功能已经实现。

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
node --test .\web\demo\pos-model.test.mjs
node --test .\samples\demo-site\server.test.mjs
```

本机预览网页可运行 `node .\samples\demo-site\server.mjs`，然后打开
`http://127.0.0.1:8080/demo/index.html`；按 Ctrl+C 停止。该服务器仅用于本机开发，
不是生产服务；其他设备的 `127.0.0.1` 指向设备自身，无法通过它访问开发机。

默认构建商店版 `DensenDock`（`es.densen.densendock`）；增加 `-p:AppVariant=Course` 构建课程版 `DensenDock Course`（`es.densen.densendock.course`）。两版的构建和安装身份说明见[对接指南](docs/integration-guide.md#应用版本与构建)。签名及 Windows 商店身份尚未配置，商店发布尚未提交。构建通过不等于上架通过。

## 许可证

本项目采用 [MIT](LICENSE-MIT) 或 [Apache-2.0](LICENSE-APACHE) 双许可（`MIT OR Apache-2.0`），可任选其一；商业使用免费且无需申请。请遵守所选许可证并单独核查第三方依赖许可。
