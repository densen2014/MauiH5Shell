namespace MauiH5Shell.Core.Scanning;

public enum ScanInputSource
{
    Camera,
    KeyboardOrManual
}

public sealed record ScanInput(string Value, ScanInputSource Source)
{
    public const int MaximumLength = 4096;

    public static bool TryCreate(string? value, ScanInputSource source, out ScanInput? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaximumLength ||
            source is not (ScanInputSource.Camera or ScanInputSource.KeyboardOrManual))
        {
            return false;
        }

        result = new ScanInput(value, source);
        return true;
    }
}
