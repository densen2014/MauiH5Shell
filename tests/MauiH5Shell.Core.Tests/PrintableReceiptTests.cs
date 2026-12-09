using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.Core.Tests;

public class PrintableReceiptTests
{
    [Fact]
    public void ConvertsLinesToCommands()
    {
        var result = PrintableReceipt.Build("ABC\r\nDEF");
        Assert.Equal("1B404142430A4445460A1B6403", Convert.ToHexString(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("line\rline")]
    [InlineData("tab\tvalue")]
    [InlineData("中文")]
    [InlineData("hello\u001b")]
    public void RejectsUnsupportedInput(string? text)
    {
        Assert.Throws<ArgumentException>(() => PrintableReceipt.Build(text));
    }

    [Fact]
    public void EnforcesMaximumLength()
    {
        Assert.NotEmpty(PrintableReceipt.Build(new string('x', PrintableReceipt.MaximumTextLength)));
        Assert.Throws<ArgumentException>(() => PrintableReceipt.Build(new string('x', PrintableReceipt.MaximumTextLength + 1)));
    }
}
