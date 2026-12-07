namespace MauiH5Shell.Core.Speech;

public static class SpeechText
{
    public const int MaximumLength = 1000;

    public static bool IsValid(string? text)
    {
        return !string.IsNullOrWhiteSpace(text) && text.Length <= MaximumLength;
    }
}
