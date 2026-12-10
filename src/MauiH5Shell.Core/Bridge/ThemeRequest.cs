namespace MauiH5Shell.Core.Bridge;

public enum ThemeMode
{
    System,
    Light,
    Dark
}

public static class ThemeRequest
{
    public static bool TryParse(NativeRequest request, out ThemeMode mode)
    {
        mode = default;
        if (request.Payload.Length != 0 || !request.Parameters.TryGetValue("mode", out var value) ||
            !request.Parameters.Keys.All(key => key.Equals("requestId", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("mode", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        switch (value)
        {
            case "system": mode = ThemeMode.System; return true;
            case "light": mode = ThemeMode.Light; return true;
            case "dark": mode = ThemeMode.Dark; return true;
            default: return false;
        }
    }
}
