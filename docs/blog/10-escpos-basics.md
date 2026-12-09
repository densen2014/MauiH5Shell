# 第 10 篇：认识 ESC/POS 和小票打印

上一章完成了一次性本地提醒。接下来进入打印：网页画面不能直接等同于打印机的数据。我们先把**构造指令**独立出来，后面再连接网络和蓝牙传输层。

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

这不是完整 ESC/POS 实现，也不能直接打印中文。实际使用必须结合打印机字库和代码页，或者增加位图渲染及图像命令。不要仅把 `Encoding.UTF8` 换进去就声称中文可打印。

## 3. 打印二维码

支持 ESC/POS 二维码命令的机型可以自行生成二维码。先由业务决定内容与编码，再把字节传给生成器：

```csharp
var receipt = new EscPosReceipt()
    .Align(ReceiptAlignment.Center)
    .QrCode("https://example.com/order/123"u8, moduleSize: 5,
        correction: QrErrorCorrection.Medium)
    .Feed(2);
```

`QrCode` 依次设置 Model 2、模块大小和纠错级别，发送存储数据及打印命令。数据长度以低字节在前的两个字节表示；本示例最多接受 1273 字节，方便在四种纠错级别下使用。实际可用长度和模块大小仍取决于打印机型号、纸宽和固件。调用者提供的是二维码原始字节，非 ASCII 内容的编码和扫码端兼容性需要自行约定；该命令不自动添加 ECI。机型不支持内置二维码时，需要改用位图方案。

## 4. 把图像转换为栅格数据

当打印机不支持所需字库时，可以先在应用侧将文字或图片渲染为 RGBA 像素，再转换为黑白点阵，最后发送 `GS v 0` 栅格图像命令。转换器将透明像素合成到白色背景，按亮度和阈值决定黑白：

```csharp
// 2 × 1 像素：黑色和白色，按 R、G、B、A 顺序排列。
int width = 2;
int height = 1;
byte[] rgba = [0, 0, 0, 255, 255, 255, 255, 255];
byte[] packed = MonochromeRaster.FromRgba(rgba, width, height, threshold: 128);
byte[] printData = new EscPosReceipt()
    .RasterImage(width, height, packed)
    .Feed(2)
    .ToArray();
```

应用仍需自行完成字体渲染、图片解码和缩放；简单阈值转换没有抖动效果。转换后的每行位图也可以直接提供：

```csharp
// 9 × 2 像素，每行两字节，最高位是行内最左边的点。
byte[] pixels = [0x80, 0x80, 0x55, 0x00];
var receipt = new EscPosReceipt().RasterImage(9, 2, pixels).Feed(2);
```

每位的 1 表示黑点、0 表示白点；不足一字节的行尾低位必须补 0。方法验证宽高、数据长度和补位，并在写入前检查总字节限制。打印前应按设备纸宽缩放图片；命令支持情况和可打印的单幅高度取决于具体机型。对于长图，可由调用方切成多幅再逐幅发送。

`MonochromeRaster.cs` 完整代码：

```csharp
namespace MauiH5Shell.Core.Printing;

public static class MonochromeRaster
{
    public static byte[] FromRgba(ReadOnlySpan<byte> rgba, int width, int height, byte threshold = 128)
    {
        if (width is < 1 or > 524280)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }
        if (height is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        var pixelCount = (long)width * height;
        if (rgba.Length != pixelCount * 4)
        {
            throw new ArgumentException("RGBA data must contain exactly four bytes per pixel.", nameof(rgba));
        }

        var rowBytes = (width + 7) / 8;
        var outputLength = (long)rowBytes * height;
        if (outputLength > EscPosReceipt.MaximumBytes - 10)
        {
            throw new ArgumentException("The raster image exceeds the maximum receipt size.", nameof(rgba));
        }

        var output = new byte[(int)outputLength];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var source = (y * width + x) * 4;
                var alpha = rgba[source + 3];
                var luminance = (299 * rgba[source] + 587 * rgba[source + 1] + 114 * rgba[source + 2] + 500) / 1000;
                var composited = (luminance * alpha + 255 * (255 - alpha) + 127) / 255;
                if (composited < threshold)
                {
                    output[y * rowBytes + x / 8] |= (byte)(0x80 >> (x % 8));
                }
            }
        }
        return output;
    }
}
```

## 5. 完整小票生成器

下面是 `EscPosReceipt.cs`，放在核心项目的 `Printing` 目录：

```csharp
using System.Text;

namespace MauiH5Shell.Core.Printing;

public enum ReceiptAlignment : byte
{
    Left = 0,
    Center = 1,
    Right = 2
}

public enum QrErrorCorrection : byte
{
    Low = 48,
    Medium = 49,
    Quartile = 50,
    High = 51
}

public sealed class EscPosReceipt
{
    public const int MaximumBytes = 65536;
    public const int MaximumQrBytes = 1273;
    private readonly List<byte> bytes = [0x1b, 0x40];

    public EscPosReceipt Align(ReceiptAlignment alignment)
    {
        if (alignment is not (ReceiptAlignment.Left or ReceiptAlignment.Center or ReceiptAlignment.Right))
        {
            throw new ArgumentOutOfRangeException(nameof(alignment));
        }

        Append([0x1b, 0x61, (byte)alignment]);
        return this;
    }

    public EscPosReceipt Line(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Any(character => character < ' ' || character > '~'))
        {
            throw new ArgumentException("Only printable ASCII text is supported.", nameof(text));
        }

        if (text.Length + 1 > MaximumBytes - bytes.Count)
        {
            throw new InvalidOperationException("Receipt exceeds the maximum size.");
        }

        bytes.AddRange(Encoding.ASCII.GetBytes(text));
        bytes.Add(0x0a);
        return this;
    }

    public EscPosReceipt Feed(byte lines)
    {
        Append([0x1b, 0x64, lines]);
        return this;
    }

    public EscPosReceipt Barcode128(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length is < 1 or > 120 || value.Any(character => character < ' ' || character > '~'))
        {
            throw new ArgumentException("Code 128 requires 1 to 120 printable ASCII characters.", nameof(value));
        }

        var data = Encoding.ASCII.GetBytes("{B" + value.Replace("{", "{{"));
        if (data.Length > 255 || data.Length + 4 > MaximumBytes - bytes.Count)
        {
            throw new InvalidOperationException("Barcode exceeds the maximum size.");
        }
        bytes.AddRange([0x1d, 0x6b, 0x49, (byte)data.Length]);
        bytes.AddRange(data);
        return this;
    }

    public EscPosReceipt QrCode(ReadOnlySpan<byte> payload, byte moduleSize = 4, QrErrorCorrection correction = QrErrorCorrection.Medium)
    {
        if (payload.IsEmpty || payload.Length > MaximumQrBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(payload));
        }

        if (moduleSize is < 1 or > 16)
        {
            throw new ArgumentOutOfRangeException(nameof(moduleSize));
        }

        if (correction is < QrErrorCorrection.Low or > QrErrorCorrection.High)
        {
            throw new ArgumentOutOfRangeException(nameof(correction));
        }

        const int commandBytes = 41;
        if (payload.Length + commandBytes > MaximumBytes - bytes.Count)
        {
            throw new InvalidOperationException("Receipt exceeds the maximum size.");
        }

        var storedLength = payload.Length + 3;
        bytes.AddRange([0x1d, 0x28, 0x6b, 0x04, 0x00, 0x31, 0x41, 0x32, 0x00]);
        bytes.AddRange([0x1d, 0x28, 0x6b, 0x03, 0x00, 0x31, 0x43, moduleSize]);
        bytes.AddRange([0x1d, 0x28, 0x6b, 0x03, 0x00, 0x31, 0x45, (byte)correction]);
        bytes.AddRange([0x1d, 0x28, 0x6b, (byte)(storedLength & 0xff), (byte)(storedLength >> 8), 0x31, 0x50, 0x30]);
        foreach (var value in payload)
        {
            bytes.Add(value);
        }
        bytes.AddRange([0x1d, 0x28, 0x6b, 0x03, 0x00, 0x31, 0x51, 0x30]);
        return this;
    }

    public EscPosReceipt RasterImage(int widthPixels, int heightPixels, ReadOnlySpan<byte> packedPixels)
    {
        if (widthPixels is < 1 or > 524280)
        {
            throw new ArgumentOutOfRangeException(nameof(widthPixels));
        }

        if (heightPixels is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(heightPixels));
        }

        var widthBytes = (widthPixels + 7) / 8;
        var expectedLength = (long)widthBytes * heightPixels;
        if (packedPixels.Length != expectedLength)
        {
            throw new ArgumentException("Raster data must contain exactly one packed row per image row.", nameof(packedPixels));
        }

        var paddingBits = (8 - widthPixels % 8) % 8;
        if (paddingBits != 0)
        {
            var paddingMask = (1 << paddingBits) - 1;
            for (var row = 0; row < heightPixels; row++)
            {
                if ((packedPixels[(row + 1) * widthBytes - 1] & paddingMask) != 0)
                {
                    throw new ArgumentException("Unused pixels at the end of each row must be white.", nameof(packedPixels));
                }
            }
        }

        if (packedPixels.Length + 8 > MaximumBytes - bytes.Count)
        {
            throw new InvalidOperationException("Receipt exceeds the maximum size.");
        }

        bytes.AddRange([0x1d, 0x76, 0x30, 0x00, (byte)(widthBytes & 0xff), (byte)(widthBytes >> 8), (byte)(heightPixels & 0xff), (byte)(heightPixels >> 8)]);
        foreach (var value in packedPixels)
        {
            bytes.Add(value);
        }
        return this;
    }

    public EscPosReceipt Cut()
    {
        Append([0x1d, 0x56, 0x00]);
        return this;
    }

    public byte[] ToArray() => bytes.ToArray();

    private void Append(byte[] command)
    {
        if (command.Length > MaximumBytes - bytes.Count)
        {
            throw new InvalidOperationException("Receipt exceeds the maximum size.");
        }

        bytes.AddRange(command);
    }
}
```

## 6. 测试字节，而不是猜测

`EscPosReceiptTests` 验证初始化、对齐、文本、换行、走纸、切纸、二维码及栅格图像命令的准确顺序，另外覆盖参数、补位、双字节长度、总长度边界、非法对齐值、控制字符、中文及返回数组隔离。`MonochromeRasterTests` 验证阈值、透明度合成、逐行打包和无效输入。生成器不打开网络或蓝牙连接，因此不用连接设备即可测试。

字节测试通过不代表纸已经打印：设备型号、固件、纸张和切刀都会影响结果。下一篇处理传输，并把“写入网络”与“实际出纸”分开描述。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
