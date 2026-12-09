using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.Core.Tests;

public class MonochromeRasterTests
{
    [Fact]
    public void ConvertsRgbaToHighBitFirstRowsAndPadsWhite()
    {
        byte[] rgba =
        [
            0, 0, 0, 255, 255, 255, 255, 255, 0, 0, 0, 255,
            255, 255, 255, 255, 0, 0, 0, 255, 255, 255, 255, 255
        ];
        var raster = MonochromeRaster.FromRgba(rgba, 3, 2);
        Assert.Equal(new byte[] { 0xa0, 0x40 }, raster);
        Assert.Equal("1B401D76300001000200A040", Convert.ToHexString(new EscPosReceipt().RasterImage(3, 2, raster).ToArray()));
    }

    [Fact]
    public void CompositesTransparencyAgainstWhite()
    {
        byte[] rgba = [0, 0, 0, 0, 0, 0, 0, 128, 0, 0, 0, 255];
        Assert.Equal(new byte[] { 0x60 }, MonochromeRaster.FromRgba(rgba, 3, 1));
    }

    [Fact]
    public void AppliesLuminanceAndThreshold()
    {
        byte[] rgba = [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255];
        Assert.Equal(new byte[] { 0xa0 }, MonochromeRaster.FromRgba(rgba, 3, 1));
        Assert.Equal(new byte[] { 0x20 }, MonochromeRaster.FromRgba(rgba, 3, 1, 50));
    }

    [Fact]
    public void RejectsInvalidDimensionsAndBufferLength()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MonochromeRaster.FromRgba([], 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MonochromeRaster.FromRgba([], 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MonochromeRaster.FromRgba([], 524281, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MonochromeRaster.FromRgba([], 1, 65536));
        Assert.Throws<ArgumentException>(() => MonochromeRaster.FromRgba([1, 2, 3], 1, 1));
        Assert.Throws<ArgumentException>(() => MonochromeRaster.FromRgba(new byte[4 * 524280], 524280, 1));
    }
}
