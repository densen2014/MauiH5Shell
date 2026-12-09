using System.Text.Json;
using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private async Task<string> ScanFromBridgeAsync(NativeRequest request)
    {
        try
        {
            var result = await OpenScannerAsync();
            return result is null
                ? ScanResult(request, null, "Scan cancelled.")
                : ScanResult(request, new { value = result.Value, source = result.Source.ToString() }, null);
        }
        catch (InvalidOperationException exception) when (scanning)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            return ScanResult(request, null, "Scanner is busy.");
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            return ScanResult(request, null, "Could not open scanner.");
        }
    }

    private static string ScanResult(NativeRequest request, object? data, string? error)
    {
        request.Parameters.TryGetValue("session", out var session);
        return JsonSerializer.Serialize(new
        {
            protocol = request.Protocol,
            requestId = request.RequestId,
            ok = error is null,
            data,
            error,
            session
        });
    }
}
