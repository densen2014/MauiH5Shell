# 第 15 篇：打包、签名与商店发布

## 从开发应用到用户安装

上一篇区分了自动化测试和设备验证，本篇继续走向交付：准备应用身份、签名和商店资料。

我们希望这不仅是一套教学代码，也是一款能解决实际问题的应用。本篇整理发布所需的环境、签名、隐私和审核准备。项目尚未完成商店提交，以下是发布流程，不代表已经上架。

## 1. 发布前先确定应用身份

为每个商店确定唯一应用标识、应用名称、版本号和递增构建号；把模板中的 `com.companyname.mauih5shell.app` 换成自己控制的标识。标识一旦用于正式发布，后续变更会影响应用身份和升级路径。

准备应用图标、截图、介绍、隐私政策、支持联系方式和审核所需的测试账号。审核人员需要能够体验应用的实际功能；单纯将网页包装成应用不保证满足商店对价值和体验的要求。

## 2. Apple App Store

Apple 要求发行证书、匹配应用标识的描述文件和 App Store Connect 应用记录。使用匹配的 macOS、Xcode 和 .NET Apple 工作负载构建签名 IPA，再上传到 App Store Connect，通过 TestFlight 测试后提交审核。

截至 2026 年 12 月 7 日，Apple 已公布自 2027 年 4 月起，iOS/iPadOS 应用须使用 SDK 27 或更新版本构建，最低支持 iOS 15。请在提交前重新核对 [Apple 提交要求](https://developer.apple.com/app-store/submitting/) 及所用工作负载的 Xcode 配套版本。

配置相机、蓝牙等真实使用的权限说明，检查应用和依赖的隐私清单；不得凭模板默认内容断言所有第三方 SDK 已合规。

本项目使用 MAUI `Preferences` 保存首页，因此在 `Platforms/iOS/Resources/PrivacyInfo.xcprivacy` 启用 UserDefaults 的声明：

```xml
<dict>
    <key>NSPrivacyAccessedAPIType</key>
    <string>NSPrivacyAccessedAPICategoryUserDefaults</string>
    <key>NSPrivacyAccessedAPITypeReasons</key>
    <array>
        <string>CA92.1</string>
    </array>
</dict>
```

这条声明只覆盖应用自有的对应用途，仍需逐项审查实际 API、依赖和 Apple 的原因代码要求，不能把它当作完整隐私合规证明。macOS 上使用匹配的 Xcode 和工作负载后，才可针对应用工程构建：

```powershell
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-ios -c Release
```

正式 IPA 的签名身份、描述文件和上传须在受控的 Apple 构建环境中配置；不要把证书和密码提交到仓库。

## 3. Google Play

建立 Play Console 应用，配置应用签名、发布轨道、内容分级、数据安全和隐私资料。通过 Android App Bundle 分发，并先使用内部测试轨道验证安装和升级。

Google 已说明 2027 年 8 月新应用及更新需面向 Android 17 / API 37；本项目已显式选择该目标，最低运行 API 仍为 24。发布时还需检查大屏适配、质量指标及适用的优化和登录恢复要求：[目标 API](https://developer.android.com/google/play/requirements/target-sdk)、[2027 质量要求](https://support.google.com/googleplay/android-developer/answer/17492799?hl=en)。

先编译应用项目的 Release 目标：

```powershell
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-android37.0 -c Release
```

发布 AAB 还需要自己的 keystore、签名配置和应用标识；请按照 [.NET MAUI Android 发布文档](https://learn.microsoft.com/dotnet/maui/android/deployment/publish-cli)在安全环境执行 `dotnet publish`。密码不要硬编码进项目或命令日志。当前扫码依赖存在 Android 原生库重复打包警告，发布之前必须进一步检查最终包和设备表现。

## 4. 自动化与密钥

CI 分开处理普通构建和正式签名。证书、密码、API 密钥与签名文件应存放在受保护的环境和密钥库中，不提交到 Git，也不输出到日志。使用最小权限、人工审批和独立发布环境；发布失败要保留错误，不应显示成功。

上架前核对 Release 包的权限、目标 SDK、应用标识和实际内容。构建通过不等于商店审核通过。

## 5. 代码公开与应用上架是两件事

确定开源许可证，核对图片、字体、插件和复用代码的许可证及分发条件，准备贡献指南、安全漏洞报告渠道和第三方声明。不要把已有商业项目的证书、业务地址或私有数据一起公开。

最终按商店届时的要求提交；实际审核结果、地区可用性和发布进度应单独记录。

下一篇回到工厂现场，讨论键盘扫码枪和厂商设备的扩展方式。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
