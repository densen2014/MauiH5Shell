#if ANDROID || IOS || MACCATALYST
using System.Text.Json;
using MauiH5Shell.Core.Bridge;
using MauiH5Shell.Core.Scanning;
using MauiH5Shell.Core.Speech;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private static readonly IReadOnlySet<string> MobileFeatures = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan" };
    private static readonly IReadOnlySet<string> MobileProtocols = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan", "bridgeack" };
    private readonly BridgeChallengeStore mobileChallenges = new();
    private long mobileGeneration;
    private CancellationTokenSource? mobileSpeechCancellation;

    private void InvalidateMobileRequests()
    {
        mobileGeneration++;
        mobileChallenges.Clear();
        mobileSpeechCancellation?.Cancel();
    }

    private void HandleMobileOperation(NativeRequest request, Action<string> reply, Func<bool> isTrusted)
    {
        if (request.Protocol is "tts" or "scan")
        {
            if (request.Protocol == "tts" && !BridgeSpeechRequest.IsValid(request))
            {
                reply(MobileSpeechResult(request, false, "Invalid speech request."));
                return;
            }
            if (request.Protocol == "scan" && !BridgeScanRequest.IsValid(request))
            {
                reply(ScanResult(request, null, "Invalid scan request."));
                return;
            }
            var session = request.Parameters["session"];

            try
            {
                var token = mobileChallenges.Create(request, mobileGeneration, DateTimeOffset.UtcNow);
                reply(JsonSerializer.Serialize(new
                {
                    type = "bridge-challenge",
                    protocol = request.Protocol,
                    requestId = request.RequestId,
                    session,
                    challenge = token
                }));
            }
            catch (InvalidOperationException exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                reply(request.Protocol == "scan"
                    ? ScanResult(request, null, "Too many pending native requests.")
                    : MobileSpeechResult(request, false, "Too many pending native requests."));
            }
            return;
        }

        var original = mobileChallenges.Consume(request.Payload, request.RequestId, mobileGeneration, DateTimeOffset.UtcNow);
        if (original is null)
        {
            reply(new NativeResult("bridgeack", request.RequestId, false, null, "Challenge expired or invalid.").ToJson());
            return;
        }
        if (original.Protocol == "scan")
        {
            _ = ScanFromMobileBridgeAsync(original, mobileGeneration, reply, isTrusted);
        }
        else
        {
            _ = SpeakFromMobileBridgeAsync(original, mobileGeneration, reply, isTrusted);
        }
    }

    private async Task ScanFromMobileBridgeAsync(NativeRequest request, long generation, Action<string> reply, Func<bool> isTrusted)
    {
        var result = await ScanFromBridgeAsync(request);
        try
        {
            reply(generation == mobileGeneration && isTrusted()
                ? result
                : new NativeResult("bridgeack", request.RequestId, false, null, "Document changed.").ToJson());
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            if (generation == mobileGeneration)
            {
                ShowStatus(Text("无法发送扫码结果。", "No se pudo enviar el resultado.", "Could not deliver the scan result."));
            }
        }
    }

    private async Task SpeakFromMobileBridgeAsync(NativeRequest request, long generation, Action<string> reply, Func<bool> isTrusted)
    {
        if (!SpeakButton.IsEnabled || speechCancellation is not null || mobileSpeechCancellation is not null)
        {
            reply(MobileSpeechResult(request, false, "Speech is busy."));
            return;
        }

        using var cancellation = new CancellationTokenSource();
        mobileSpeechCancellation = cancellation;
        SpeakButton.IsEnabled = false;
        StopSpeechButton.IsEnabled = true;
        var succeeded = false;
        var error = "Speech failed.";
        try
        {
            request.Parameters.TryGetValue("voice", out var voice);
            var options = new SpeechOptions();
            if (!string.IsNullOrWhiteSpace(voice))
            {
                var locales = await TextToSpeech.Default.GetLocalesAsync();
                cancellation.Token.ThrowIfCancellationRequested();
                options.Locale = locales.FirstOrDefault(locale =>
                    locale.Language.StartsWith(voice, StringComparison.OrdinalIgnoreCase));
                if (options.Locale is null)
                {
                    error = "Requested voice is unavailable.";
                    throw new InvalidOperationException(error);
                }
            }
            await TextToSpeech.Default.SpeakAsync(request.Payload, options, cancellation.Token);
            succeeded = true;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            error = "Speech cancelled.";
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
        }
        finally
        {
            mobileSpeechCancellation = null;
            SpeakButton.IsEnabled = true;
            StopSpeechButton.IsEnabled = false;
        }

        try
        {
            if (generation == mobileGeneration && isTrusted())
            {
                reply(MobileSpeechResult(request, succeeded, succeeded ? null : error));
            }
            else
            {
                reply(new NativeResult("bridgeack", request.RequestId, false, null, "Document changed.").ToJson());
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            if (generation == mobileGeneration)
            {
                ShowStatus(Text("无法发送朗读结果。", "No se pudo enviar el resultado de lectura.", "Could not deliver the speech result."));
            }
        }
    }

    private static string MobileSpeechResult(NativeRequest request, bool ok, string? error)
    {
        request.Parameters.TryGetValue("session", out var session);
        request.Parameters.TryGetValue("voice", out var voice);
        return JsonSerializer.Serialize(new
        {
            protocol = request.Protocol,
            requestId = request.RequestId,
            ok,
            data = ok ? new { text = request.Payload, voice } : null,
            error,
            session
        });
    }
}
#endif
