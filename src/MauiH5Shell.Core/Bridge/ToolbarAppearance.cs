using System.Globalization;

namespace MauiH5Shell.Core.Bridge;

public sealed record ToolbarAppearance(string Background, string Foreground, double IdleOpacity, double ButtonWidth, double ButtonHeight, int CollapseDelayMs)
{
    public static ToolbarAppearance Default { get; } = new("#102A43", "#FFFFFF", 0.65, 110, 44, 5000);

    public static bool TryParse(NativeRequest request, out ToolbarAppearance appearance)
    {
        appearance = Default;
        if (request.Payload.Length != 0 || request.Parameters.Keys.Any(key =>
            !new[] { "requestId", "background", "foreground", "idleOpacity", "buttonWidth", "buttonHeight", "collapseDelayMs" }
                .Contains(key, StringComparer.OrdinalIgnoreCase)))
        {
            return false;
        }

        var background = Get(request, "background", Default.Background);
        var foreground = Get(request, "foreground", Default.Foreground);
        if (!IsColor(background) || !IsColor(foreground) ||
            !TryNumber(request, "idleOpacity", Default.IdleOpacity, 0.3, 1, out var opacity) ||
            !TryNumber(request, "buttonWidth", Default.ButtonWidth, 88, 200, out var width) ||
            !TryNumber(request, "buttonHeight", Default.ButtonHeight, 44, 100, out var height) ||
            !int.TryParse(Get(request, "collapseDelayMs", Default.CollapseDelayMs.ToString(CultureInfo.InvariantCulture)),
                NumberStyles.None, CultureInfo.InvariantCulture, out var delay) || delay < 1000 || delay > 30000)
        {
            return false;
        }

        appearance = new ToolbarAppearance(background, foreground, opacity, width, height, delay);
        return true;
    }

    private static string Get(NativeRequest request, string key, string fallback) =>
        request.Parameters.TryGetValue(key, out var value) ? value : fallback;

    private static bool IsColor(string value) => value.Length == 7 && value[0] == '#' && value[1..].All(Uri.IsHexDigit);

    private static bool TryNumber(NativeRequest request, string key, double fallback, double min, double max, out double result) =>
        double.TryParse(Get(request, key, fallback.ToString(CultureInfo.InvariantCulture)), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out result) && double.IsFinite(result) && result >= min && result <= max;
}
