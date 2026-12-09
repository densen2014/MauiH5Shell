# 第 12 篇：连接 BLE 打印机并解决分包

上一章通过 TCP 发送小票。蓝牙不是一种统一的打印协议：本章先把 BLE 写入过程中与平台无关的**分包和顺序控制**提取出来，再在 Android 原生界面接入设备搜索、连接及测试票。

## 1. 为什么需要分包

BLE 特征值单次写入的有效数据长度由连接、操作系统、MTU 和设备协议决定，不能假设所有打印机都接受相同大小。平台适配器需要在连接并发现写入特征后，确定实际允许的最大长度，再传入核心层。

`src/MauiH5Shell.Core/Printing/BleChunkWriter.cs` 接受完整数据、最大分包长度和平台提供的写入函数。先不连接设备，可以用下面的完整示例观察分包结果：

```csharp
using MauiH5Shell.Core.Printing;

var bytes = new EscPosReceipt().Line("BLE TEST").Feed(2).ToArray();
var writer = new BleChunkWriter();
var chunks = new List<byte[]>();

await writer.SendAsync(bytes, 8, (chunk, cancellationToken) =>
{
    cancellationToken.ThrowIfCancellationRequested();
    chunks.Add(chunk.ToArray());
    return Task.CompletedTask;
});

foreach (var chunk in chunks)
{
    Console.WriteLine(Convert.ToHexString(chunk));
}
```

这里用列表代替蓝牙设备，仅用于观察分包；实际传输函数见下面的 Android 代码。数据一次只发一包，等待当前写入完成再发送下一包：

```csharp
for (var offset = 0; offset < payload.Length; offset += maximumChunkSize)
{
    cancellationToken.ThrowIfCancellationRequested();
    var count = Math.Min(maximumChunkSize, payload.Length - offset);
    await writeAsync(payload.Slice(offset, count), cancellationToken);
}
```

同一 `BleChunkWriter` 实例用信号量串行化任务；写入失败或取消会立即停止，不自动重发。若发送中断，打印机可能已经收到部分数据，结果不确定。

完整的 `BleChunkWriter.cs`：

```csharp
namespace MauiH5Shell.Core.Printing;

public sealed class BleChunkWriter
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task SendAsync(
        ReadOnlyMemory<byte> payload,
        int maximumChunkSize,
        Func<ReadOnlyMemory<byte>, CancellationToken, Task> writeAsync,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(writeAsync);
        if (payload.IsEmpty || payload.Length > EscPosReceipt.MaximumBytes)
        {
            throw new ArgumentException("The print job has an invalid size.", nameof(payload));
        }

        if (maximumChunkSize is < 1 or > 512)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumChunkSize));
        }

        await gate.WaitAsync(cancellationToken);
        try
        {
            for (var offset = 0; offset < payload.Length; offset += maximumChunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(maximumChunkSize, payload.Length - offset);
                await writeAsync(payload.Slice(offset, count), cancellationToken);
            }
        }
        finally
        {
            gate.Release();
        }
    }
}
```

## 2. 搜索并连接设备

Android 版本使用 `Plugin.BLE`。Android 12 及以上请求附近设备的扫描和连接权限，旧版本请求位置权限；应用仅在用户点击搜索后扫描。搜索结果显示设备名称和 ID，选择设备后连接，枚举服务及其可响应写入的特征。用户需要对照打印机文档选择服务 UUID 和特征 UUID，并确认发送小票，不能把任意可写特征都当作打印机。页面允许输入最多 4096 字符的可打印 ASCII；它使用第十一篇的 `PrintableReceipt.Build` 生成数据，不支持中文或直接输入控制命令。

```csharp
characteristic.WriteType = CharacteristicWriteType.WithResponse;
await writer.SendAsync(receipt, 20, async (chunk, token) =>
{
    var status = await MainThread.InvokeOnMainThreadAsync(
        () => characteristic.WriteAsync(chunk.ToArray(), token));
    if (status != 0)
    {
        throw new InvalidOperationException($"Bluetooth write failed: {status}.");
    }
}, cancellationToken);
```

使用 20 字节兼容默认 ATT MTU，不尝试自动协商较大的数据包；逐包等待写入响应，失败不自动重试。连接、发送和退出都需要处理异常，发送结束后主动断开。响应成功表示 GATT 写入被确认，不代表打印机已经出纸。Android 的 `neverForLocation` 扫描声明可能会过滤部分设备，应针对目标设备验证。

此示例仅支持具有带响应写入特征且接受 ESC/POS 数据的 BLE 设备，不支持仅无响应写入、蓝牙经典串口或厂商私有协议。Apple 和 Windows 的 BLE 接入需单独实现。

## 3. 从网页调用

Android 的 `getapis` 返回 `printble` 时，网页可以提交小票文本：

```javascript
const capabilities = await client.call("getapis");
if (capabilities.features.includes("printble")) {
  const result = await client.call("printble", {
    payload: "ORDER 123\nITEM A  2.00\nTOTAL   2.00",
    timeoutMs: 120000
  });
  console.log(result.sent);
}
```

应用使用会话挑战验证请求，并在原生页面预填文本。用户自行搜索和选择设备、选择写入特征并确认发送；网页不能指定设备或写入特征。发送前网页已切换时不执行打印。发送失败可能只写入部分数据，必须先检查打印机再决定是否重试；`sent` 只表示所有 GATT 写入得到响应，不代表已经出纸。网页超时也不能证明打印未发生。完整示例见 `web/demo/print.html`。网页请求校验和页面结果的完整代码见[第十一篇](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/11-network-printing.md)，设备扫描、特征选择与关闭流程则见 [BlePrinterPage.xaml.cs](https://github.com/densen2014/MauiH5Shell/tree/course/v2/chapter-16/src/MauiH5Shell.App/BlePrinterPage.xaml.cs)。

## 4. 测试

`BleChunkWriterTests` 检查分包边界、顺序、写入异常、取消、异常后的锁释放和参数校验。这些测试不连接蓝牙设备；实际接入还需验证扫描与授权、特征支持、断线和真实设备的行为。

下一篇整理 H5 SDK。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
