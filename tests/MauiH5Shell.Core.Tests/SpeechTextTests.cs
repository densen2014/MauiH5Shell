using MauiH5Shell.Core.Speech;

namespace MauiH5Shell.Core.Tests;

public class SpeechTextTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("扫码成功", true)]
    public void ValidatesText(string? text, bool expected)
    {
        Assert.Equal(expected, SpeechText.IsValid(text));
    }

    [Fact]
    public void EnforcesMaximumLength()
    {
        Assert.True(SpeechText.IsValid(new string('x', SpeechText.MaximumLength)));
        Assert.False(SpeechText.IsValid(new string('x', SpeechText.MaximumLength + 1)));
    }
}
