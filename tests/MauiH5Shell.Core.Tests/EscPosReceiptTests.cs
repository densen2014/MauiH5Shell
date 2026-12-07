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
