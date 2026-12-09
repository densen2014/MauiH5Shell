namespace MauiH5Shell.Core.Printing;

public static class PrintableReceipt
{
    public const int MaximumTextLength = 4096;

    public static byte[] Build(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumTextLength)
        {
            throw new ArgumentException("Receipt text must contain at most 4096 characters.", nameof(text));
        }

        var normalized = text.Replace("\r\n", "\n");
        if (normalized.Any(character => character != '\n' && (character < ' ' || character > '~')))
        {
            throw new ArgumentException("Receipt text must contain printable ASCII and line breaks only.", nameof(text));
        }

        var receipt = new EscPosReceipt();
        foreach (var line in normalized.Split('\n'))
        {
            receipt.Line(line);
        }
        return receipt.Feed(3).ToArray();
    }
}
