#if ANDROID || IOS || MACCATALYST
using System.Text.Json;
using MauiH5Shell.Core.Bridge;
using MauiH5Shell.Core.Scanning;
using MauiH5Shell.Core.Speech;
#if ANDROID
using MauiH5Shell.Core.Printing;
#endif
#if ANDROID || IOS
using MauiH5Shell.Core.Reminders;
#endif

namespace MauiH5Shell.App;

public partial class MainPage
{
#if ANDROID
    private static readonly IReadOnlySet<string> MobileFeatures = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan", "reminder", "print", "printble", "structuredprint", "toolbar", "theme" };
    private static readonly IReadOnlySet<string> MobileProtocols = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan", "reminder", "print", "printble", "bridgeack", "toolbar", "theme" };
    private bool reminderPromptActive;
#elif IOS
    private static readonly IReadOnlySet<string> MobileFeatures = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan", "reminder", "toolbar", "theme" };
    private static readonly IReadOnlySet<string> MobileProtocols = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan", "reminder", "bridgeack", "toolbar", "theme" };
    private bool reminderPromptActive;
#else
    private static readonly IReadOnlySet<string> MobileFeatures = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan", "toolbar", "theme" };
    private static readonly IReadOnlySet<string> MobileProtocols = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan", "bridgeack", "toolbar", "theme" };
#endif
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
        if (request.Protocol is "tts" or "scan" or "reminder" or "print" or "printble")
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
#if ANDROID || IOS
            if (request.Protocol == "reminder" &&
                !BridgeReminderRequest.TryParse(request, DateTimeOffset.Now, TimeZoneInfo.Local, out _))
            {
                reply(ReminderResult(request, null, "Invalid reminder request."));
                return;
            }
#endif
#if ANDROID
            if (request.Protocol is "print" or "printble" && !BridgePrintRequest.IsValid(request))
            {
                reply(PrintResult(request, false, "Invalid print request."));
                return;
            }
#endif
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
                reply(request.Protocol switch
                {
                    "scan" => ScanResult(request, null, "Too many pending native requests."),
#if ANDROID
                    "print" or "printble" => PrintResult(request, false, "Too many pending native requests."),
#endif
#if ANDROID || IOS
                    "reminder" => ReminderResult(request, null, "Too many pending native requests."),
#endif
                    _ => MobileSpeechResult(request, false, "Too many pending native requests.")
                });
            }
            return;
        }

        var original = mobileChallenges.Consume(request.Payload, request.RequestId, mobileGeneration, DateTimeOffset.UtcNow);
        if (original is null)
        {
            reply(new NativeResult("bridgeack", request.RequestId, false, null, "Challenge expired or invalid.").ToJson());
            return;
        }
#if ANDROID
        if (original.Protocol is "print" or "printble")
        {
            _ = PrintFromMobileBridgeAsync(original, mobileGeneration, reply, isTrusted);
        }
        else
#endif
#if ANDROID || IOS
        if (original.Protocol == "reminder")
        {
            _ = ScheduleFromMobileBridgeAsync(original, mobileGeneration, reply, isTrusted);
        }
        else
#endif
        if (original.Protocol == "scan")
        {
            _ = ScanFromMobileBridgeAsync(original, mobileGeneration, reply, isTrusted);
        }
        else
        {
            _ = SpeakFromMobileBridgeAsync(original, mobileGeneration, reply, isTrusted);
        }
    }

#if ANDROID
    private async Task PrintFromMobileBridgeAsync(NativeRequest request, long generation, Action<string> reply, Func<bool> isTrusted)
    {
        bool IsCurrent() => generation == mobileGeneration && isTrusted();
        var result = await PrintFromBridgeAsync(request, IsCurrent);
        try
        {
            reply(IsCurrent() ? result : new NativeResult("bridgeack", request.RequestId, false, null, "Document changed.").ToJson());
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            if (generation == mobileGeneration)
            {
                ShowStatus(Text("无法发送打印结果。", "No se pudo enviar el resultado.", "Could not deliver the print result."));
            }
        }
    }
#endif

#if ANDROID || IOS
    private async Task ScheduleFromMobileBridgeAsync(NativeRequest request, long generation, Action<string> reply, Func<bool> isTrusted)
    {
        string result;
        if (reminderPromptActive)
        {
            result = ReminderResult(request, null, "Reminder request is busy.");
        }
        else
        {
            reminderPromptActive = true;
            try
            {
                var zone = TimeZoneInfo.Local;
                if (!BridgeReminderRequest.TryParse(request, DateTimeOffset.Now, zone, out var notifyTime))
                {
                    result = ReminderResult(request, null, "Invalid reminder request.");
                }
                else
                {
                    var message = request.Parameters["message"];
                    var confirmed = await DisplayAlertAsync(
                        Text("添加提醒", "Añadir recordatorio", "Add reminder"),
                        $"{request.Parameters["time"]}\n{message}",
                        Text("添加", "Añadir", "Add"),
                        Text("取消", "Cancelar", "Cancel"));
                    if (!confirmed)
                    {
                        result = ReminderResult(request, null, "Reminder cancelled.");
                    }
                    else
                    {
                        bool MaySubmit() => generation == mobileGeneration && isTrusted() &&
                            BridgeReminderRequest.TryParse(request, DateTimeOffset.Now, TimeZoneInfo.Local, out var currentTime) &&
                            currentTime == notifyTime;
                        var title = Text("提醒", "Recordatorio", "Reminder");
                        var id = await ReminderScheduler.ScheduleAsync(title, message, notifyTime, MaySubmit);
                        result = ReminderResult(request, new { id, notifyTime }, null);
                    }
                }
            }
            catch (PermissionException)
            {
                result = ReminderResult(request, null, "Notification permission was not granted.");
            }
            catch (OperationCanceledException)
            {
                result = ReminderResult(request, null, "Reminder request expired.");
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                result = ReminderResult(request, null, "Could not schedule reminder; check existing reminders before retrying.");
            }
            finally
            {
                reminderPromptActive = false;
            }
        }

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
                ShowStatus(Text("无法发送提醒结果。", "No se pudo enviar el resultado.", "Could not deliver the reminder result."));
            }
        }
    }

    private static string ReminderResult(NativeRequest request, object? data, string? error)
    {
        request.Parameters.TryGetValue("session", out var session);
        return JsonSerializer.Serialize(new { protocol = request.Protocol, requestId = request.RequestId, ok = error is null, data, error, session });
    }
#endif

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
        if (speaking || speechCancellation is not null || mobileSpeechCancellation is not null)
        {
            reply(MobileSpeechResult(request, false, "Speech is busy."));
            return;
        }

        using var cancellation = new CancellationTokenSource();
        mobileSpeechCancellation = cancellation;
        speaking = true;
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
            speaking = false;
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
