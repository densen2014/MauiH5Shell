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
