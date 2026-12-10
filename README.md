# MauiH5Shell

面向现有 H5 系统的 .NET MAUI 通用壳项目，计划配合系列博客从零逐步构建，兼顾教学与实际使用，最终以发布到 Apple App Store 和 Google Play 为目标。

## 当前状态

目前已有基础 WebView 页面、首页地址设置、HTTP/HTTPS 导航限制和加载失败提示；未配置首页时显示内置本地演示，已配置的首页地址会继续保留。
已增加协议解析和结果模型，并为 Windows、Android、iOS 和 Mac Catalyst 实现消息通道，支持 `getapis`、`deviceinfo`、`tts` 和 `scan`；Android 需要支持 Web Message Listener 的系统 WebView。Android/iOS 还支持经用户确认的 H5 一次性提醒，Windows/Android 支持经用户确认的 H5 网络小票打印，Android 支持经用户确认的 H5 BLE 小票打印。H5 朗读、扫码、提醒和打印使用文档会话挑战。原生界面提供相机及键盘输入扫码、朗读和 Android/iOS 多条一次性提醒；ESC/POS 核心支持 ASCII 文本、内置二维码、RGBA 转黑白点阵及栅格图像命令，Windows 和 Android 原生界面可向用户确认的 IP 地址或域名发送自定义 ASCII 小票。原始 TCP 不加密，不应直接暴露公网打印端口，应使用 VPN 或其他安全通道。Android 打印页面由用户选择 BLE 设备及带响应写入特征；不支持蓝牙经典或仅无响应写入的设备。示例不适合生产使用。

原生扫码按钮支持通过 `mauih5shell://set-home?url=https%3A%2F%2Fexample.com%2F` 设置 HTTP 或 HTTPS 首页，也支持 `mauih5shell://open-home` 和 `mauih5shell://refresh`；这些命令均须用户确认，未知命令不会执行。网页发起的扫码仍只返回识别结果，不执行配置命令。HTTP 未加密，网络中的攻击者可能读取或篡改页面并调用同源桥接；仅在理解风险后使用，优先使用 HTTPS。

网页结果事件名称为 `mauih5shell:native-result`；此前使用旧事件名称的网页需要更新监听器。`ShellClient.call()` 的 Promise 用法不变。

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

## 结构

- `src/MauiH5Shell.App`：MAUI 应用、界面和平台相关实现。
- `src/MauiH5Shell.Core`：协议模型、解析规则和其他平台无关的逻辑。
- `tests/MauiH5Shell.Core.Tests`：核心逻辑测试项目，覆盖 HTTPS 地址校验和协议解析。
- `web/shell-sdk`：Windows WebView2、Android WebKit 和 Apple WebKit 消息通道 SDK 与 Node.js 测试。
- `web/demo`：`index.html` 提供演示页入口及明暗主题；打印页支持文本、Code 128、二维码和切纸；销售演示包含本地商品、扫码、购物车、标签及演示小票，不处理真实支付。未设置首页时显示本地演示；设置菜单可临时打开演示或将其重新设为首页。Windows 内置演示可使用该平台支持的原生桥能力；其他平台的内置预览尚不开放桥，需部署到已配置的 HTTP/HTTPS 首页同源站点。打印文本和商品名称目前只支持可打印 ASCII；实际出纸、条码和切纸取决于打印机型号。
- `samples/demo-site`：仅监听本机回环地址的网页演示预览服务器，不是应用内离线桥接。
- `docs/blog`：系列博客总序及各章正文，见[系列总序](docs/blog/00-foreword.md)。各章介绍现有实现，也说明尚待实现及发布前需要补充的部分。
- `.github/workflows`：核心库和 H5 SDK 自动化测试；尚未配置应用构建及签名发布。

## 应用外观

应用显示名为 **Maui H5 Shell**。图标和启动屏幕使用深蓝背景与网页窗口标识；MAUI 根据 `src/MauiH5Shell.App/Resources/AppIcon` 和 `Resources/Splash` 中的 SVG 生成各平台资源。修改标识时应同时更新图标前景和启动屏幕，并在目标设备上检查实际显示效果。

首页工具栏可通过把手点击展开或拖动到左右边缘，位置保存在本机；展开后闲置 5 秒收起，收起时半透明。网页可将后台取得的配置传给原生桥：

```javascript
const capabilities = await client.call("getapis");
if (capabilities.features.includes("toolbar")) {
  await client.call("toolbar", { parameters: {
    background: "#102A43", foreground: "#FFFFFF", idleOpacity: "0.65",
    buttonWidth: "110", buttonHeight: "44", collapseDelayMs: "5000"
  }});
}
```

颜色必须为 `#RRGGBB`；透明度为 0.3–1，按钮宽度为 88–200、高度为 44–100（设备无关单位），收起延迟为 1000–30000 毫秒。参数均为字符串；遗漏项使用默认值，空参数可恢复默认外观。无效或未知参数返回错误，不修改当前外观；外观仅在当前应用运行期间生效，不会保存到本机。桥不限制网页来源，应只加载可信页面；不允许网页隐藏工具入口。Apple 内置演示尚未接入桥。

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

应用标识和签名配置目前为模板占位值，发布前需按自己的应用修改。商店发布尚未提交，能否上架以届时的审核结果为准。
开源许可证尚未选定，在确定许可证及检查第三方依赖许可前不应视为已完成开源发布。
