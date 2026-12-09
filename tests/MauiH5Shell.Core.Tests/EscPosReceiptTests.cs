using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.Core.Tests;

public class EscPosReceiptTests
{
    [Fact]
    public void ProducesExpectedCommandsInOrder()
    {
        var result = new EscPosReceipt()
            .Align(ReceiptAlignment.Center)
            .Line("TEST")
            .Feed(2)
            .Cut()
            .ToArray();

        Assert.Equal("1B401B6101544553540A1B64021D5600", Convert.ToHexString(result));
    }

    [Fact]
    public void ProducesQrModelSizeCorrectionStoreAndPrintCommands()
    {
        var result = new EscPosReceipt().QrCode("OK"u8, 5, QrErrorCorrection.High).ToArray();
        Assert.Equal("1B401D286B0400314132001D286B03003143051D286B03003145331D286B05003150304F4B1D286B0300315130", Convert.ToHexString(result));
    }

    [Fact]
    public void EncodesQrLengthAcrossTwoBytes()
    {
        var result = new EscPosReceipt().QrCode(new byte[253]).ToArray();
        Assert.Equal(new byte[] { 0x00, 0x01 }, result[30..32]);
    }

    [Fact]
    public void AcceptsMaximumQrPayloadAndExactReceiptLimit()
    {
        var maximumQr = new EscPosReceipt().QrCode(new byte[EscPosReceipt.MaximumQrBytes], correction: QrErrorCorrection.High);
        Assert.Equal(2 + 41 + EscPosReceipt.MaximumQrBytes, maximumQr.ToArray().Length);

        var receipt = new EscPosReceipt().Line(new string('x', EscPosReceipt.MaximumBytes - 45)).QrCode([1]);
        Assert.Equal(EscPosReceipt.MaximumBytes, receipt.ToArray().Length);
    }

    [Fact]
    public void RejectsInvalidQrInputsWithoutModifyingReceipt()
    {
        var receipt = new EscPosReceipt();
        Assert.Throws<ArgumentOutOfRangeException>(() => receipt.QrCode([]));
        Assert.Throws<ArgumentOutOfRangeException>(() => receipt.QrCode(new byte[EscPosReceipt.MaximumQrBytes + 1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => receipt.QrCode([1], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => receipt.QrCode([1], 17));
        Assert.Throws<ArgumentOutOfRangeException>(() => receipt.QrCode([1], correction: (QrErrorCorrection)52));
        Assert.Equal("1B40", Convert.ToHexString(receipt.ToArray()));
    }

    [Fact]
    public void DoesNotModifyReceiptOnOversizeQr()
    {
        var receipt = new EscPosReceipt().Line(new string('x', EscPosReceipt.MaximumBytes - 5));
        var before = receipt.ToArray();
        Assert.Throws<InvalidOperationException>(() => receipt.QrCode([1]));
        Assert.Equal(before, receipt.ToArray());
    }

    [Fact]
    public void ProducesRasterCommandWithPaddedRows()
    {
        var receipt = new EscPosReceipt().RasterImage(9, 2, [0x80, 0x80, 0x55, 0x00]);
        Assert.Equal("1B401D7630000200020080805500", Convert.ToHexString(receipt.ToArray()));
    }

    [Fact]
    public void RejectsInvalidRasterWithoutModifyingReceipt()
    {
        var receipt = new EscPosReceipt();
        Assert.Throws<ArgumentOutOfRangeException>(() => receipt.RasterImage(0, 1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => receipt.RasterImage(524281, 1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => receipt.RasterImage(8, 0, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => receipt.RasterImage(8, 65536, []));
        Assert.Throws<ArgumentException>(() => receipt.RasterImage(9, 2, [0, 0]));
        Assert.Throws<ArgumentException>(() => receipt.RasterImage(9, 1, [0, 1]));
        Assert.Equal("1B40", Convert.ToHexString(receipt.ToArray()));
    }

    [Fact]
    public void EnforcesRasterReceiptSizeAtomically()
    {
        var receipt = new EscPosReceipt().RasterImage(8, EscPosReceipt.MaximumBytes - 10, new byte[EscPosReceipt.MaximumBytes - 10]);
        Assert.Equal(EscPosReceipt.MaximumBytes, receipt.ToArray().Length);
        var before = receipt.ToArray();
        Assert.Throws<InvalidOperationException>(() => receipt.RasterImage(8, 1, [0]));
        Assert.Equal(before, receipt.ToArray());
    }

    [Theory]
    [InlineData("中文")]
    [InlineData("line\nnext")]
    [InlineData("\u001b@")]
    public void RejectsUnsupportedCharactersAndCommands(string value)
    {
        Assert.Throws<ArgumentException>(() => new EscPosReceipt().Line(value));
    }

    [Fact]
    public void RejectsInvalidAlignment()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EscPosReceipt().Align((ReceiptAlignment)3));
    }

    [Fact]
    public void DoesNotModifyReceiptOnOversizeLine()
    {
        var receipt = new EscPosReceipt();
        Assert.Throws<InvalidOperationException>(() => receipt.Line(new string('x', EscPosReceipt.MaximumBytes)));
        Assert.Equal("1B40", Convert.ToHexString(receipt.ToArray()));
    }

    [Fact]
    public void ReturnsIndependentByteArrays()
    {
        var receipt = new EscPosReceipt();
        var first = receipt.ToArray();
        first[0] = 0;
        Assert.Equal(0x1b, receipt.ToArray()[0]);
    }
}
