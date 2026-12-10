using MauiH5Shell.Core.Bridge;
using MauiH5Shell.Core.Scanning;
using MauiH5Shell.Core.Printing;
using MauiH5Shell.Core.Speech;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private WebView2? bridgeView;
    private CoreWebView2? bridgeCore;
    private readonly BridgeNavigationState bridgeNavigation = new();
    private readonly BridgeChallengeStore bridgeChallenges = new();
    private static readonly IReadOnlySet<string> WindowsFeatures = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan", "print", "structuredprint", "toolbar", "theme" };
    private static readonly IReadOnlySet<string> WindowsProtocols = new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo", "tts", "scan", "print", "bridgeack", "toolbar", "theme" };
    private long bridgeGeneration;
    private ulong? demoNavigationInProgress;
    private readonly List<(NativeRequest Request, string Source)> pendingDemoCapabilities = [];
    private CancellationTokenSource? bridgeSpeechCancellation;

    private void InitializeWindowsBridge()
    {
        Browser.HandlerChanged += OnBridgeHandlerChanged;
    }

    private void OnBridgeHandlerChanged(object? sender, EventArgs e)
    {
        if (bridgeView is not null)
        {
            bridgeView.CoreWebView2Initialized -= OnBridgeInitialized;
        }

        DetachBridgeCore();
        bridgeView = Browser.Handler?.PlatformView as WebView2;
        if (bridgeView is null)
        {
            return;
        }

        bridgeView.CoreWebView2Initialized += OnBridgeInitialized;
        if (bridgeView.CoreWebView2 is not null)
        {
            AttachBridgeCore(bridgeView.CoreWebView2);
        }
    }

    private void OnBridgeInitialized(WebView2 sender, CoreWebView2InitializedEventArgs args)
    {
        if (sender.CoreWebView2 is not null)
        {
            AttachBridgeCore(sender.CoreWebView2);
        }
        else
        {
            ShowStatus(Text("原生消息通道初始化失败。", "No se pudo iniciar el canal nativo.", "The native message channel could not be initialized."));
        }
    }

    private void AttachBridgeCore(CoreWebView2 core)
    {
        if (ReferenceEquals(bridgeCore, core))
        {
            return;
        }

        DetachBridgeCore();
        bridgeCore = core;
        core.SetVirtualHostNameToFolderMapping("mauih5shell.invalid",
            Path.Combine(AppContext.BaseDirectory, "wwwroot"), CoreWebView2HostResourceAccessKind.DenyCors);
        core.NavigationStarting += OnBridgeNavigationStarting;
        core.NavigationCompleted += OnBridgeNavigationCompleted;
        core.WebMessageReceived += OnBridgeMessageReceived;
    }

    private void DetachBridgeCore()
    {
        InvalidateBridgeRequests();
        bridgeNavigation.Reset();
        if (bridgeCore is null)
        {
            return;
        }

        bridgeCore.NavigationStarting -= OnBridgeNavigationStarting;
        bridgeCore.NavigationCompleted -= OnBridgeNavigationCompleted;
        bridgeCore.WebMessageReceived -= OnBridgeMessageReceived;
        bridgeCore = null;
    }

    private void OnBridgeNavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        InvalidateBridgeRequests();
        bridgeNavigation.Start(args.NavigationId);
        if (showingDemo)
        {
            demoNavigationInProgress = args.NavigationId;
        }
    }

    private void InvalidateBridgeRequests()
    {
        bridgeGeneration++;
        bridgeChallenges.Clear();
        bridgeSpeechCancellation?.Cancel();
        demoNavigationInProgress = null;
        pendingDemoCapabilities.Clear();
    }

    private void OnBridgeNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        bridgeNavigation.Complete(args.NavigationId, args.IsSuccess);
        if (demoNavigationInProgress == args.NavigationId)
        {
            demoNavigationInProgress = null;
            foreach (var pending in pendingDemoCapabilities)
            {
                if (CanReceiveWindowsBridge(pending.Source))
                {
                    sender.PostWebMessageAsJson(NativeDeviceBridge.Handle(pending.Request, WindowsFeatures).ToJson());
                }
            }
            pendingDemoCapabilities.Clear();
        }
    }

    private void OnBridgeMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        var canReceive = CanReceiveWindowsBridge(args.Source);
        var canQueueCapability = showingDemo && demoNavigationInProgress.HasValue &&
            bridgeCore is not null && BridgeNavigationState.IsCurrentPage(args.Source, bridgeCore.Source);
        if (!canReceive && !canQueueCapability)
        {
            return;
        }

        if (args.WebMessageAsJson.Length > NativeProtocol.MaximumRequestLength * 6 + 2)
        {
            ShowStatus(Text("原生请求过长。", "La solicitud nativa es demasiado larga.", "Native request is too long."));
            return;
        }

        string? value;
        try
        {
            value = JsonSerializer.Deserialize<string>(args.WebMessageAsJson);
        }
        catch (JsonException)
        {
            ShowStatus(Text("原生请求必须是字符串。", "La solicitud nativa debe ser texto.", "Native requests must be strings."));
            return;
        }

        if (!NativeProtocol.TryParse(value, WindowsProtocols, out var request, out var error))
        {
            ShowStatus(Text("原生请求无效：", "Solicitud nativa no válida: ", "Invalid native request: ") + error);
            return;
        }

        if (!canReceive)
        {
            if (request!.Protocol == "getapis" && pendingDemoCapabilities.Count < 32)
            {
                pendingDemoCapabilities.Add((request, args.Source));
            }
            else
            {
                ShowStatus(Text("页面尚未就绪，请重试。", "La página no está lista; inténtelo de nuevo.", "The page is not ready. Please retry."));
            }
            return;
        }

        if (request!.Protocol is "toolbar" or "theme")
        {
            var generation = bridgeGeneration;
            _ = HandleAppearanceRequestAsync(request, sender.PostWebMessageAsJson,
                () => bridgeGeneration == generation && CanReceiveWindowsBridge(args.Source));
            return;
        }
        if (request.Protocol is "tts" or "scan" or "print")
        {
            StartOperationChallenge(sender, request);
            return;
        }
        if (request.Protocol == "bridgeack")
        {
            var original = bridgeChallenges.Consume(request.Payload, request.RequestId, bridgeGeneration, DateTimeOffset.UtcNow);
            if (original is not null)
            {
                if (original.Protocol == "print")
                {
                    _ = PrintFromWindowsBridgeAsync(sender, original, bridgeGeneration);
                }
                else if (original.Protocol == "scan")
                {
                    _ = ScanFromWindowsBridgeAsync(sender, original, bridgeGeneration);
                }
                else
                {
                    _ = SpeakFromBridgeAsync(sender, original, bridgeGeneration);
                }
            }
            return;
        }

        sender.PostWebMessageAsJson(NativeDeviceBridge.Handle(request, WindowsFeatures).ToJson());
    }

    private bool CanReceiveWindowsBridge(string? source)
    {
        // WebView2 event senders may be different managed wrappers for the same COM object.
        return bridgeCore is not null && bridgeNavigation.CanReceive(source, bridgeCore.Source);
    }

    private void StartOperationChallenge(CoreWebView2 sender, NativeRequest request)
    {
        if (request.Protocol == "tts" && !BridgeSpeechRequest.IsValid(request))
        {
            SendSpeechResult(sender, request, false, "Invalid speech request.");
            return;
        }
        if (request.Protocol == "scan" && !BridgeScanRequest.IsValid(request))
        {
            sender.PostWebMessageAsJson(ScanResult(request, null, "Invalid scan request."));
            return;
        }
        if (request.Protocol == "print" && !BridgePrintRequest.IsValid(request))
        {
            sender.PostWebMessageAsJson(PrintResult(request, false, "Invalid print request."));
            return;
        }
        var session = request.Parameters["session"];
        try
        {
            var challenge = bridgeChallenges.Create(request, bridgeGeneration, DateTimeOffset.UtcNow);
            sender.PostWebMessageAsJson(JsonSerializer.Serialize(new
            {
                type = "bridge-challenge",
                protocol = request.Protocol,
                requestId = request.RequestId,
                session,
                challenge
            }));
        }
        catch (InvalidOperationException exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            if (request.Protocol == "print")
            {
                sender.PostWebMessageAsJson(PrintResult(request, false, "Too many pending native requests."));
            }
            else if (request.Protocol == "scan")
            {
                sender.PostWebMessageAsJson(ScanResult(request, null, "Too many pending native requests."));
            }
            else
            {
                SendSpeechResult(sender, request, false, "Too many pending native requests.");
            }
        }
    }

    private async Task PrintFromWindowsBridgeAsync(CoreWebView2 sender, NativeRequest request, long generation)
    {
        bool IsCurrent() => bridgeGeneration == generation && CanReceiveWindowsBridge(sender.Source);
        var result = await PrintFromBridgeAsync(request, IsCurrent);
        try
        {
            if (IsCurrent())
            {
                sender.PostWebMessageAsJson(result);
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            if (bridgeGeneration == generation)
            {
                ShowStatus(Text("无法发送打印结果。", "No se pudo enviar el resultado.", "Could not deliver the print result."));
            }
        }
    }

    private async Task ScanFromWindowsBridgeAsync(CoreWebView2 sender, NativeRequest request, long generation)
    {
        var result = await ScanFromBridgeAsync(request);
        try
        {
            if (bridgeGeneration == generation && CanReceiveWindowsBridge(sender.Source))
            {
                sender.PostWebMessageAsJson(result);
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            if (bridgeGeneration == generation)
            {
                ShowStatus(Text("无法发送扫码结果。", "No se pudo enviar el resultado.", "Could not deliver the scan result."));
            }
        }
    }

    private async Task SpeakFromBridgeAsync(CoreWebView2 sender, NativeRequest request, long generation)
    {
        if (speaking || speechCancellation is not null || bridgeSpeechCancellation is not null)
        {
            SendSpeechResult(sender, request, false, "Speech is busy.");
            return;
        }

        using var cancellation = new CancellationTokenSource();
        bridgeSpeechCancellation = cancellation;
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
            bridgeSpeechCancellation = null;
            speaking = false;
        }

        if (bridgeGeneration == generation && CanReceiveWindowsBridge(sender.Source))
        {
            SendSpeechResult(sender, request, succeeded, succeeded ? null : error);
        }
    }

    private static void SendSpeechResult(CoreWebView2 sender, NativeRequest request, bool ok, string? error)
    {
        request.Parameters.TryGetValue("session", out var session);
        request.Parameters.TryGetValue("voice", out var voice);
        sender.PostWebMessageAsJson(JsonSerializer.Serialize(new
        {
            protocol = request.Protocol,
            requestId = request.RequestId,
            ok,
            data = ok ? new { text = request.Payload, voice } : null,
            error,
            session
        }));
    }
}
