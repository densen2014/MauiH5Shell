# 第 11 篇：连接网络打印机

上一篇得到 ESC/POS 字节，这一篇把小票交给 TCP 网络连接；直接发送打印机字节与调用 HTTP API 是不同的协议。

本章在 Windows 和 Android 原生界面开放打印，用户自己输入目标并确认；网页不能指定打印目标或直接发送打印任务。

## 1. 验证目标和任务

`TcpReceiptPrinter` 接受有效的 IPv4、IPv6 地址或域名，包括内网和公网目标；拒绝未指定地址、广播和多播地址、无效端口以及空或超过 65536 字节的任务。地址有效不代表设备可信。

```csharp
if (!IsValidHost(host))
{
    throw new ArgumentException("A valid printer IP address or hostname is required.", nameof(host));
}
```

不要把这个方法直接作为任意网页的网络代理。原始 TCP 不提供加密或身份认证，不应将打印端口直接暴露到公网；远程访问应使用 VPN 或其他安全通道。

## 2. 发送字节

生成器和网络传输保持独立。传输器使用一个信号量避免同一实例的任务并发，连接及写入的总等待时间为十秒：

```csharp
using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
timeout.CancelAfter(TimeSpan.FromSeconds(10));
await gate.WaitAsync(timeout.Token);
try
{
    using var client = new TcpClient();
    await client.ConnectAsync(host, port, timeout.Token);
    await using var stream = client.GetStream();
    await stream.WriteAsync(payload, timeout.Token);
}
finally
{
    gate.Release();
}
```

异常和取消向调用方传播，不自动重试。超时或断线时，设备可能已经收到部分或全部数据，结果不确定；重试前应检查打印机。

## 3. 原生测试页面

主页“网络打印机”打开 `NetworkPrinterPage`，输入 IP 地址或域名、端口与可打印 ASCII 小票内容，确认目标后发送。页面不会在打开时打印；不支持的系统明确显示不可用。

成功提示是“数据已发送，请检查打印机”，因为写入网络不等于打印机确认出纸。示例不发送切纸命令，避免假设设备有切刀。

## 4. 测试

核心测试使用本机临时 TCP 监听器接收字节，检查与生成器的输出完全一致；另覆盖地址、域名、端口、空任务和取消。设备测试还应覆盖连接超时、断线、缺纸、重复点击及打印机实际协议。Android 17 请求局域网权限，发布前需按届时的平台规则验证。

下一篇讨论 BLE 与网络传输的不同。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
