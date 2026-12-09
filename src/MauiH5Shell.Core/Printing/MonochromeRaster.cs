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
