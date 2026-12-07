# 第 10 篇：认识 ESC/POS 和小票打印

网页画面不能直接等同于打印机的数据。JovenUno 的打印实现将生成的指令或字节交给网络、蓝牙及厂商打印路径。我们先把**构造指令**独立出来，后面再连接传输层。

## 1. 一张票是一串字节

`src/MauiH5Shell.Core/Printing/EscPosReceipt.cs` 从常见的初始化命令 `1B 40` 开始，支持对齐、文本行、走纸和切纸：

```csharp
var bytes = new EscPosReceipt()
    .Align(ReceiptAlignment.Center)
    .Line("TEST")
    .Feed(2)
    .Cut()
    .ToArray();

Console.WriteLine(Convert.ToHexString(bytes));
// 1B401B6101544553540A1B64021D5600
```

其中 `1B 61 01` 设置居中，`0A` 换行，`1B 64 02` 走两行，`1D 56 00` 是常见切纸指令。不同设备对这些命令的支持不同，不支持切纸的设备应省略 `Cut()`。

## 2. 把文本和指令分开

本章 `Line` 只接受可打印 ASCII，不接受控制字符或 ESC 字节；不支持的字符会明确抛出异常，而不是静默替换成问号。构造器最多生成 65536 字节，调用 `ToArray()` 得到独立的副本。

```csharp
if (text.Any(character => character < ' ' || character > '~'))
{
    throw new ArgumentException("Only printable ASCII text is supported.", nameof(text));
}
```

这不是完整 ESC/POS 实现，也不能直接打印中文。JovenUno 的不同打印路径会使用 GB2312 或 GB18030；实际使用必须结合打印机字库和代码页，或者增加位图渲染及图像命令。不要仅把 `Encoding.UTF8` 换进去就声称中文可打印。

## 3. 测试字节，而不是猜测

`EscPosReceiptTests` 验证初始化、对齐、文本、换行、走纸和切纸的准确顺序，另外覆盖非法对齐值、控制字符、中文、长度上限及返回数组隔离。生成器不打开网络或蓝牙连接，因此不用连接设备即可测试。

字节测试通过不代表纸已经打印：设备型号、固件、纸张和切刀都会影响结果。下一篇处理传输，并把“写入网络”与“实际出纸”分开描述。

[返回系列总序](00-foreword.md)
