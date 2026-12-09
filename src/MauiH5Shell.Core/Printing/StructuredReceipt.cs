using System.Text;
using System.Text.Json;

namespace MauiH5Shell.Core.Printing;

public static class StructuredReceipt
{
    public static byte[] Build(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload) || payload.Length > PrintableReceipt.MaximumTextLength)
        {
            throw new ArgumentException("Invalid receipt.", nameof(payload));
        }

        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("Invalid receipt.", nameof(payload));
            }

            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
            {
                if (!keys.Add(property.Name) || property.Name is not ("text" or "barcode" or "qr" or "cut"))
                {
                    throw new ArgumentException("Invalid receipt field.", nameof(payload));
                }
            }
            if (!root.TryGetProperty("text", out var textElement) || textElement.ValueKind != JsonValueKind.String)
            {
                throw new ArgumentException("Receipt text is required.", nameof(payload));
            }
            var text = textElement.GetString();
            PrintableReceipt.Build(text);
            var receipt = new EscPosReceipt();
            foreach (var line in text!.Replace("\r\n", "\n").Split('\n'))
            {
                receipt.Line(line);
            }
            if (root.TryGetProperty("barcode", out var barcode))
            {
                if (barcode.ValueKind != JsonValueKind.String)
                {
                    throw new ArgumentException("Invalid barcode.", nameof(payload));
                }
                receipt.Barcode128(barcode.GetString()!);
            }
            if (root.TryGetProperty("qr", out var qr))
            {
                if (qr.ValueKind != JsonValueKind.String)
                {
                    throw new ArgumentException("Invalid QR code.", nameof(payload));
                }
                var value = qr.GetString()!;
                if (string.IsNullOrWhiteSpace(value) || value.Any(character => char.IsControl(character)))
                {
                    throw new ArgumentException("Invalid QR code.", nameof(payload));
                }
                receipt.QrCode(Encoding.UTF8.GetBytes(value));
            }
            receipt.Feed(3);
            if (root.TryGetProperty("cut", out var cut))
            {
                if (cut.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    throw new ArgumentException("Invalid cut option.", nameof(payload));
                }
                if (cut.GetBoolean())
                {
                    receipt.Cut();
                }
            }
            return receipt.ToArray();
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Invalid receipt JSON.", nameof(payload), exception);
        }
    }
}
