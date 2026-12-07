using System.Text;

namespace MauiH5Shell.Core.Printing;

public enum ReceiptAlignment : byte
{
    Left = 0,
    Center = 1,
    Right = 2
}

public sealed class EscPosReceipt
{
    public const int MaximumBytes = 65536;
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
