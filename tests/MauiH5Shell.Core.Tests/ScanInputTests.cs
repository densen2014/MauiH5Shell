using MauiH5Shell.Core.Scanning;

namespace MauiH5Shell.Core.Tests;

public class ScanInputTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void RejectsEmptyInput(string? value)
    {
        Assert.False(ScanInput.TryCreate(value, ScanInputSource.Camera, out _));
    }

    [Fact]
    public void PreservesDataAndSource()
    {
        Assert.True(ScanInput.TryCreate(" 123\u001d45 ", ScanInputSource.KeyboardOrManual, out var result));
        Assert.Equal(" 123\u001d45 ", result!.Value);
        Assert.Equal(ScanInputSource.KeyboardOrManual, result.Source);
    }

    [Fact]
    public void EnforcesLengthAndSource()
    {
        Assert.True(ScanInput.TryCreate(new string('x', ScanInput.MaximumLength), ScanInputSource.Camera, out _));
        Assert.False(ScanInput.TryCreate(new string('x', ScanInput.MaximumLength + 1), ScanInputSource.Camera, out _));
        Assert.False(ScanInput.TryCreate("123", (ScanInputSource)100, out _));
    }
}
