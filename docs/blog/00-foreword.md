# 《从零构建 MAUI 通用 H5 壳》总序

## 让现有网页，走进设备世界

工厂里已经有了生产管理页面、库存系统或打印页面，操作员也习惯了现有的业务流程。

但当这些页面需要调用相机、播放语音、设置提醒，或者把一张小票送到打印机时，浏览器和设备之间往往还隔着一层距离。

是不是每增加一种设备，就要重新开发一套 App？

能不能保留已有 H5 系统，让跨平台应用只负责承载页面和连接设备？

能不能把学习过程中的每一步，最终积累成一个真正能交付、能上架的 App？

这个系列尝试用 **.NET 11 MAUI + WebView** 回答这些问题。

我们会从一个普通的 MAUI 模板开始，逐步建立一个通用 H5 壳：

```text
MAUI 模板
    ↓
打开 H5 页面
    ↓
安全的 H5 / 原生通信
    ↓
扫码、语音和提醒
    ↓
ESC/POS 与打印机
    ↓
实机测试、商店发布
    ↓
交付使用与持续演进
```

目标不是把工厂业务全部搬进原生应用，而是划清职责：

> H5 负责业务交互；MAUI 壳负责页面承载和经过授权的设备能力。

---

# 我们准备做什么

系列项目暂定名称为 **MauiH5Shell**。它面向已有 H5 系统、希望逐步接入设备能力的开发者和团队。

它既是一个循序渐进的教学项目，也是一款面向实际使用的应用。最终目标是完成 Apple App Store 和 Google Play 的发布，让读者不仅能看懂代码、跟着动手，还能了解一款应用从开发到交付的完整过程。

计划提供：

- 可配置的 HTTP/HTTPS 首页、页面加载状态和错误恢复；
- 受信任来源才能使用的 H5 原生桥接；
- 相机扫码、文本转语音、本地提醒；
- ESC/POS 指令生成、网络打印和蓝牙打印适配；
- 简单的 H5 调用 SDK、示例页面和测试；
- 面向不同平台的构建说明及真实设备验证记录；
- 面向 Apple App Store 和 Google Play 的打包、签名与发布实践。

课程从模板项目开始，上述功能会随着章节逐步加入；各章节分支只包含该阶段已经完成的代码。完整开发快照还包括各平台同源消息通道、扫码、朗读、提醒及部分平台的网络与 BLE 打印；其他平台蓝牙设备连接尚未实现。开源许可证尚未选定，也尚未完成开源发布准备。

本系列参考已有应用的实践，但不会要求读者拥有原有项目的业务系统。示例尽量独立，能力按章节逐项引入。

---

# 从第一天开始，按真实应用来设计

教学可以从一个简单页面开始，但产品目标不必等到最后一篇才考虑。

我们希望逐步做出的，不只是一个打开网页的演示壳，而是一个能让使用者完成实际任务、能清楚反馈错误、也能在设备和网络条件不理想时继续使用或恢复的应用。

因此，从前期的架构和功能设计开始，就会持续关注：

- **用户价值：** 围绕扫码、提醒、打印等实际任务设计体验，不把功能堆砌当成目标；
- **安全与隐私：** 限制原生能力的调用来源，按需申请权限，说明数据使用方式；
- **稳定与兼容：** 关注异常处理、平台差异、真实设备测试和版本维护；
- **发布与合规：** 提前规划应用标识、签名、隐私说明、商店资料和审核准备。

最终计划向两个商店提交应用，但**提交不等于通过审核或已经上架**。应用需要具备实际价值，并在发布时根据 Apple 和 Google 当时的规则检查功能、内容、权限与隐私要求；审核结果以商店实际审核为准。

---

# 系列目录

## 第一阶段：从空项目到可恢复的壳

### [第 1 篇：为什么做一个通用 H5 壳](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/01-why-h5-shell.md)

从工厂里的实际使用场景出发，认识 H5、MAUI 和设备各自的职责，明确教学、实战与商店发布的目标。

**目标：** 确定项目要解决的问题和总体路线。

### [第 2 篇：创建第一个 MAUI 项目](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/02-create-maui-project.md)

认识 SDK、工作负载、解决方案、应用工程和平台目录，在开发环境中启动模板应用。

**目标：** 得到一个可以继续开发的跨平台工程。

### [第 3 篇：用 WebView 加载 H5 网站](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/03-webview-basics.md)

建立第一个网页承载页面，理解首页地址、导航、返回与刷新，并认识 WebView 的平台差异。

**目标：** 在应用中打开指定的 H5 页面。

### [第 4 篇：让壳应对断网与加载错误](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/04-navigation-and-recovery.md)

增加首页配置、加载状态和错误恢复，讨论 HTTPS、外部链接和无网络时的处理。

**目标：** 出现问题时，用户可以重试或返回，而不是被困在空白页。

## 第二阶段：建立 H5 与原生之间的桥

### [第 5 篇：设计安全的原生桥接](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/05-secure-native-bridge.md)

讨论通信方式、受信任来源、请求标识、返回结构和错误处理，并为导航切换与并发调用设计边界。

**目标：** 建立可测试、可扩展的通信基础。

### [第 6 篇：从设备信息完成第一次调用](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/06-device-info.md)

通过能力查询和设备信息演示 H5 请求、原生处理和异步返回，建立第一个端到端示例。

**目标：** 让网页可靠地取得一项原生能力的结果。

## 第三阶段：常用设备能力

### [第 7 篇：让 H5 使用相机扫码](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/07-barcode-scanning.md)

接入相机扫码，处理权限、取消、重复识别和常见扫码失败场景。

**目标：** 在 H5 中发起扫码并收到结果。

### [第 8 篇：让应用开口说话](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/08-text-to-speech.md)

使用系统文本转语音能力，讨论语言选择、播放停止和设备语音资源差异。

**目标：** 从网页触发一段语音提示。

### [第 9 篇：给应用添加本地提醒](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/09-local-reminders.md)

设计提醒的创建、查询、取消和重复规则，说明通知授权、时区及系统调度限制。

**目标：** 用户能管理本机提醒，并了解送达条件。

## 第四阶段：从指令到打印机

### [第 10 篇：认识 ESC/POS 和小票打印](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/10-escpos-basics.md)

从文本、对齐、走纸和切纸等指令入手，认识字节、编码和打印机差异。

**目标：** 生成可检查、可测试的基础打印数据。

### [第 11 篇：连接网络打印机](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/11-network-printing.md)

为 ESC/POS 增加网络传输、打印机配置和连接错误反馈。

**目标：** 向指定网络打印机发送一张测试小票。

### [第 12 篇：连接蓝牙打印机](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/12-bluetooth-printing.md)

区分 BLE 和蓝牙经典，围绕指定设备实现扫描、连接和发送，并记录平台差异。

**目标：** 在经过验证的设备组合上完成蓝牙打印。

## 第五阶段：完善、发布与扩展

### [第 13 篇：整理 H5 SDK 和演示页面](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/13-web-sdk-and-demo.md)

封装网页端调用方式，补充能力发现、超时处理及可运行的接入示例。

**目标：** 让业务页面更容易接入原生功能。

### [第 14 篇：自动化测试与实机验证](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/14-testing.md)

分别验证平台无关规则、网页 SDK 和设备功能，建立支持矩阵与回归清单。

**目标：** 用测试和实机记录说明功能的实际支持范围。

### [第 15 篇：打包、签名与商店发布](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/15-release-and-open-source.md)

整理构建环境、Apple App Store 和 Google Play 的发布准备、密钥管理、许可证与第三方依赖清单。

**目标：** 完成可复现的发布准备，按实际审核要求向两个商店提交应用，并同步做好开源准备。

### [第 16 篇：扫码枪与厂商设备扩展](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/16-device-extensions.md)

讨论键盘扫码枪、广播扫码和厂商打印 SDK，设计与通用核心解耦的扩展方式。

**目标：** 在不强制所有使用者依赖厂商 SDK 的前提下接入特定设备。

---

# 预计架构

```text
          业务 H5 / 示例页面
                  │
             H5 调用 SDK
                  │
       受信任来源 + 原生桥接
                  │
        MAUI 页面与设备服务
          │       │       │
        扫码    提醒/TTS   打印
                          │
                    ESC/POS 内容
                          │
                  网络 / 蓝牙适配器
```

这是目标架构，不是当前实现。桥接需要结合各平台 WebView 的实际能力验证来源和导航行为；打印结果也应区分“数据已发送”和“设备确认完成”。

---

# 平台与边界

项目计划覆盖 Android、iOS、Windows 和 Mac Catalyst，但不同平台的相机、通知、蓝牙及打印能力并不完全相同。每篇文章应记录实际测试的系统版本、设备和结果，不能把编译通过等同于功能可用。

本地提醒受通知权限、省电策略及操作系统调度影响，不承诺准时送达。蓝牙打印需要以具体打印机协议和设备实测为准。壳本身也不替代业务系统的认证、权限控制或服务器。

---

# 适合哪些读者

- 已有 H5 系统，希望逐步接入原生设备能力的开发者；
- 想了解 MAUI WebView 和跨平台应用开发的初学者；
- 正在为工厂、仓储或门店制作设备端应用的团队；
- 希望从一个小工程逐步理解扫码、提醒和打印集成的人。

---

# 如何阅读

建议按章节顺序阅读：先把壳运行起来，再理解桥接，最后逐项连接设备。各篇的代码以仓库对应实现为准，同时说明哪些平台或功能还需扩展。

## 课程代码节点

每章对应 `course/v2/chapter-01` 至 `course/v2/chapter-16` 中的一个分支，这些分支依次组成线性历史。以下分支名是对应章节的代码节点；如需固定当前提交代号，先执行 `git fetch origin`，再使用 `git rev-parse --short origin/course/v2/chapter-13`（替换章节编号）。

| 章节 | 课程代码节点 | 对照内容 |
|---|---|---|
| 1 | [chapter-01](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-01) | 定义目标和工程基线 |
| 2 | [chapter-02](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-02) | MAUI 工程和目标平台 |
| 3 | [chapter-03](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-03) | WebView 基础页面 |
| 4 | [chapter-04](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-04) | 首页设置及恢复 |
| 5 | [chapter-05](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-05) | 协议解析与结果 |
| 6 | [chapter-06](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-06) | Windows 消息与导航状态 |
| 7 | [chapter-07](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-07) | 原生相机扫码 |
| 8 | [chapter-08](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-08) | 原生朗读 |
| 9 | [chapter-09](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-09) | 一次性提醒 |
| 10 | [chapter-10](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-10) | ESC/POS 字节生成 |
| 11 | [chapter-11](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-11) | 网络测试打印 |
| 12 | [chapter-12](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-12) | BLE 分包 |
| 13 | [chapter-13](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-13) | H5 SDK 与本地演示 |
| 14 | [chapter-14](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-14) | 自动化测试 |
| 15 | [chapter-15](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-15) | 发布准备 |
| 16 | [chapter-16](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16) | 键盘扫码与销售演示 |

课程分支每章一个提交；后续章节在上一章的基础上累积改进。分支可能因修复而更新，记录的具体提交代号则指向更新前的版本。查看某一章而不切换工作目录，可使用 `git show origin/course/v2/chapter-13`；跟随课程更新 `main` 时，可按顺序使用 `git merge --ff-only origin/course/v2/chapter-02`，再合并后续章节。

## 当前源码索引

| 章节 | 完整源码入口 |
|---|---|
| 1–2 | [应用工程](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/MauiH5Shell.App.csproj)、[SDK 配置](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/global.json) |
| 3–4 | [主页 XAML](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/MainPage.xaml)、[主页逻辑](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/MainPage.xaml.cs)、[地址校验](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Navigation/WebAddress.cs) |
| 5–6 | [协议解析](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Bridge/NativeProtocol.cs)、[Windows 桥](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/Platforms/Windows/MainPageBridge.cs)、[Android 桥](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/Platforms/Android/MainPageBridge.cs)、[Apple 桥](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/AppleBridge.cs) |
| 7–8 | [扫码页面](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/BarcodeScannerPage.xaml.cs)、[语音文本校验](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Speech/SpeechText.cs)、[移动设备桥](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/MobileSpeechBridge.cs) |
| 9 | [提醒页面](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/ReminderPage.xaml.cs)、[提醒调度](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/ReminderScheduler.cs)、[网页请求校验](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Reminders/BridgeReminderRequest.cs) |
| 10 | [ESC/POS 小票](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Printing/EscPosReceipt.cs)、[黑白点阵](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Printing/MonochromeRaster.cs) |
| 11–12 | [网络打印页面](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/NetworkPrinterPage.xaml.cs)、[TCP 传输](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Printing/TcpReceiptPrinter.cs)、[BLE 页面](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/BlePrinterPage.xaml.cs)、[BLE 分包](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Printing/BleChunkWriter.cs) |
| 13 | [网页 SDK](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/web/shell-sdk/shell-sdk.mjs)、[网页演示](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/web/demo/) |
| 14–15 | [核心测试](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/tests/MauiH5Shell.Core.Tests/)、[自动化测试](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/.github/workflows/core-tests.yml)、[iOS 隐私声明](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/Platforms/iOS/Resources/PrivacyInfo.xcprivacy) |
| 16 | [扫码输入模型](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.Core/Scanning/ScanInput.cs)、[扫码页面](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/BarcodeScannerPage.xaml) |

项目尚未提交或上架。平台限制、设备验证及商店发布进展应随项目演进同步更新。
