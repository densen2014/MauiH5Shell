# 第 14 篇：自动化测试与实机验证

上一章整理了网页 SDK 和演示入口。编译能发现类型错误，却不能证明摄像头获准、通知送达或打印机理解字节。把测试拆成不同层，才能知道每次通过到底证明了什么。

## 1. 核心逻辑测试

核心库不依赖 MAUI 页面。运行：

```powershell
dotnet test .\tests\MauiH5Shell.Core.Tests\MauiH5Shell.Core.Tests.csproj
```

仓库现有测试覆盖 HTTP/HTTPS 地址、来源比较、导航状态、协议解析和结果 JSON、语音文本约束、提醒时间和夏令时、ESC/POS 精确字节、BLE 分包，以及通过回环 TCP 监听器接收测试打印数据。

例如，ESC/POS 测试比较完整字节，而不是只断言不为空。下面是可放入 xUnit 测试工程的完整测试类：

```csharp
using MauiH5Shell.Core.Printing;
using Xunit;

public class ReceiptExampleTests
{
    [Fact]
    public void GeneratesExpectedReceipt()
    {
        var result = new EscPosReceipt()
            .Align(ReceiptAlignment.Center)
            .Line("TEST")
            .Feed(2)
            .Cut()
            .ToArray();

        Assert.Equal("1B401B6101544553540A1B64021D5600",
            Convert.ToHexString(result));
    }
}
```

BLE 测试用模拟写入函数验证分包顺序、取消、异常及并发串行。TCP 测试使用临时本地监听器，不需要打印机，也不会连接真实业务设备。

## 2. H5 SDK 测试

```powershell
node --test .\web\shell-sdk\shell-sdk.test.mjs
node --test .\web\demo\pos-model.test.mjs .\samples\demo-site\server.test.mjs
```

测试使用可替换的模拟通道，覆盖并发乱序、重复结果、超时、错误、参数编码、销毁及传输异常。模拟通道并不证明真实 WebView 的 iframe、来源和导航行为，必须分别验证。

销售模型测试覆盖价格转换、购物车快照、数量和金额上限、小票格式及长度上限；本机预览服务器测试覆盖资源路径和 MIME 类型。这些测试不处理真实支付或验证打印机出纸。

同一测试文件还将文章中标注为完整实现的代码块与对应源文件比较，忽略空行和每行首尾缩进；源码变更后如果忘记同步文章，测试会给出具体文章与源码路径。第三篇展示的是早期课程节点，不与最新主页比较。

## 3. 持续集成

`.github/workflows/core-tests.yml` 在 push 和 pull request 上运行两组测试，不使用商店证书：

```yaml
- uses: actions/setup-dotnet@v4
  with:
    dotnet-version: 11.0.x
- uses: actions/setup-node@v4
  with:
    node-version: "24"
- name: Test core
  run: dotnet test .\tests\MauiH5Shell.Core.Tests\MauiH5Shell.Core.Tests.csproj
- name: Test H5 SDK
  run: node --test .\web\shell-sdk\shell-sdk.test.mjs
- name: Test demo
  run: node --test .\web\demo\pos-model.test.mjs .\samples\demo-site\server.test.mjs
```

这个工作流只测试核心库和网页 SDK，**不构建 MAUI 应用、不签名、不发布，也不验证设备行为**。Apple 构建需要匹配的 macOS、Xcode 和 .NET Apple 工作负载，应另建受控作业。

## 4. 设备测试矩阵

| 场景 | 需要记录 |
|---|---|
| 扫码 | 系统版本、相机权限、码制、取消和重复识别 |
| 提醒 | 授权状态、系统省电、重启及时间变化 |
| 语音 | 系统语言、可用语音、停止和后台切换 |
| 打印 | 打印机型号、连接方式、编码、纸尽和断线 |
| 页面 | 主框架、iframe、站点导航、重定向与恢复 |

记录应用版本、系统、设备、操作步骤及预期与实际结果；不要把业务数据、凭据或完整小票记录到日志。构建通过、自动化测试通过和实机通过分别表达，不互相替代。

下一篇准备应用标识、签名、隐私资料与商店发布流程。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
