# 第 12 篇：蓝牙打印先解决分包

JovenUno 同时处理 BLE、蓝牙经典和厂商打印路径。蓝牙不是一种统一的打印协议：本章先把 BLE 写入过程中与平台无关的**分包和顺序控制**提取出来，暂不假装已经完成设备发现与连接。

## 1. 为什么需要分包

BLE 特征值单次写入的有效数据长度由连接、操作系统、MTU 和设备协议决定，不能假设所有打印机都接受相同大小。平台适配器需要在连接并发现写入特征后，确定实际允许的最大长度，再传入核心层。

`src/MauiH5Shell.Core/Printing/BleChunkWriter.cs` 接受完整数据、最大分包长度和平台提供的写入函数：

```csharp
await writer.SendAsync(bytes, maximumChunkSize, async (chunk, token) =>
{
    await characteristicWriter.WriteAsync(chunk, token);
}, cancellationToken);
```

上面 `characteristicWriter` 是未来平台适配器的示意对象，不是目前工程中已有的类。数据一次只发一包，等待当前写入完成再发送下一包：

```csharp
for (var offset = 0; offset < payload.Length; offset += maximumChunkSize)
{
    cancellationToken.ThrowIfCancellationRequested();
    var count = Math.Min(maximumChunkSize, payload.Length - offset);
    await writeAsync(payload.Slice(offset, count), cancellationToken);
}
```

同一 `BleChunkWriter` 实例用信号量串行化任务；写入失败或取消会立即停止，不自动重发。若发送中断，打印机可能已经收到部分数据，结果不确定。

## 2. 平台适配器还需要什么

真正连接 BLE 打印机还需要扫描、权限、用户选择、连接、服务与特征发现、协商数据长度、选择写入类型、断线处理和资源释放。不同设备的服务 UUID 与特征 UUID 不能一概而论；无响应写入还需要按设备和平台处理流控。

蓝牙经典串口与 BLE 不同，Apple 平台的经典蓝牙接入也有额外约束。不能把本章分包器当成已经实现的完整蓝牙打印。

## 3. 测试

`BleChunkWriterTests` 检查分包边界、顺序、写入异常、取消、异常后的锁释放和参数校验。这些测试不连接蓝牙设备。完整适配器接入后，还需验证扫描与授权、特征支持、长票、断线和真实设备的流控行为。

下一篇整理 H5 SDK。

[返回系列总序](00-foreword.md)
