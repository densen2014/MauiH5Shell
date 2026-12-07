# 第 11 篇：连接网络打印机

## 让字节走出应用

上一篇把票据转换成 ESC/POS 字节。这次要把字节发送到局域网打印机。许多打印机提供原始 TCP 端口，但地址、端口与设备支持的协议仍要以打印机手册为准。

本篇先建立可复用的连接设计；当前工程尚未实现打印服务。

## 1. 分清三件事

```text
票据数据 → ESC/POS 字节 → 传输适配器 → 打印机
```

票据负责表达内容，ESC/POS 层负责生成指令，传输层只负责连接和发送。之后加入蓝牙时，不必重新写一套小票生成逻辑。

建议由用户在原生设置页选择并保存打印机地址和端口。测试按钮先连接，再发送明确的测试票据，避免打开设置时意外打印。

## 2. 最小 TCP 示例

以下独立方法展示带超时的 TCP 发送；调用方应先根据自己的设备策略验证地址、端口和数据大小：

```csharp
using System.Net.Sockets;

static async Task SendAsync(string host, int port, byte[] payload)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    using var client = new TcpClient();
    await client.ConnectAsync(host, port, timeout.Token);
    await using var stream = client.GetStream();
    await stream.WriteAsync(payload, timeout.Token);
}
```

连接失败和超时应向调用方返回明确错误。写入失败时可能已经发送部分数据；直接自动重试可能打印出两张票，必须让用户知道结果不确定。

## 3. 不要把局域网当作完全可信

不要让网页传入任意主机和端口，再让原生应用替它访问内网。优先让用户在原生设置中明确添加目标，网页只选择已授权打印机和提交有长度限制的任务。

即使目标是私网 IP，也要考虑它指向其他设备、配置被修改、DNS 解析结果变化等问题。打印机通常不加密原始 TCP 数据，敏感信息应根据网络环境和设备能力谨慎处理。

Android 17 对本地网络访问有新的权限和行为要求；实现时应核对发布时的 [Android 本地网络权限说明](https://developer.android.com/privacy-and-security/local-network-permission)，并按实际目标平台请求权限。

## 4. 测试与结果

测试配置错误、设备离线、连接超时、传输中断及纸尽。网络写入成功通常只表示数据已交给系统网络栈，不能宣称打印机已经打印完成；设备若支持状态查询，也需要单独实现和验证。

下一篇把传输方式换成蓝牙，同时保留同样的票据生成层。

[返回系列总序](00-foreword.md)
