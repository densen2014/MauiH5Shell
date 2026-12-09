using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.Core.Tests;

public class StructuredReceiptTests
{
    [Fact]
    public void GeneratesBarcodeQrFeedAndCut()
    {
        var bytes = StructuredReceipt.Build("""{"text":"TEST","barcode":"A{B","qr":"OK","cut":true}""");
        var expected = new EscPosReceipt().Line("TEST").Barcode128("A{B").QrCode("OK"u8).Feed(3).Cut().ToArray();
        Assert.Equal(expected, bytes);
        Assert.Contains("1D6B49067B42417B7B42", Convert.ToHexString(bytes));
        Assert.EndsWith("1D5600", Convert.ToHexString(bytes));
    }

    [Fact]
    public void OptionalCutIsNotEmitted()
    {
        var bytes = StructuredReceipt.Build("""{"text":"TEST","cut":false}""");
        Assert.Equal("1B40544553540A1B6403", Convert.ToHexString(bytes));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"text":"TEST","text":"OTHER"}""")]
    [InlineData("""{"text":"TEST","raw":"1B40"}""")]
    [InlineData("""{"text":"TEST","barcode":"\u001b"}""")]
    [InlineData("""{"text":"TEST","barcode":""}""")]
    [InlineData("""{"text":"TEST","qr":""}""")]
    [InlineData("""{"text":"TEST","cut":1}""")]
    [InlineData("""{"text":"中文"}""")]
    public void RejectsInvalidJobs(string payload)
    {
        Assert.ThrowsAny<ArgumentException>(() => StructuredReceipt.Build(payload));
    }

    [Fact]
    public void BarcodeValidationDoesNotMutateReceipt()
    {
        var receipt = new EscPosReceipt();
        Assert.Throws<ArgumentException>(() => receipt.Barcode128("中文"));
        Assert.Throws<ArgumentException>(() => receipt.Barcode128(new string('x', 121)));
        Assert.Equal("1B40", Convert.ToHexString(receipt.ToArray()));
    }
}
