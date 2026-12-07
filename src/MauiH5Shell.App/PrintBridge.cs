using System.Text.Json;
using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private async Task<string> PrintFromBridgeAsync(NativeRequest request, Func<bool> maySubmit)
    {
        if (printerOpen)
        {
            return PrintResult(request, false, "Printer is busy.");
        }
        try
        {
            var outcome = request.Protocol == "printble"
                ? await OpenBlePrinterAsync(request.Payload, maySubmit)
                : await OpenNetworkPrinterAsync(request.Payload, maySubmit);
            return outcome switch
            {
                NetworkPrintOutcome.Sent => PrintResult(request, true, null),
                NetworkPrintOutcome.Uncertain => PrintResult(request, false, "Print status is uncertain; check the printer before retrying."),
                _ => PrintResult(request, false, "Print cancelled.")
            };
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            return PrintResult(request, false, "Could not open printer; check the printer before retrying.");
        }
    }

    private static string PrintResult(NativeRequest request, bool ok, string? error)
    {
        request.Parameters.TryGetValue("session", out var session);
        return JsonSerializer.Serialize(new
        {
            protocol = request.Protocol,
            requestId = request.RequestId,
            ok,
            data = ok ? new { sent = true } : null,
            error,
            session
        });
    }
}
