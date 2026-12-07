using MauiH5Shell.Core.Bridge;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private static readonly IReadOnlySet<string> SupportedProtocols =
        new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo" };

    private WebView2? bridgeView;
    private CoreWebView2? bridgeCore;
    private readonly BridgeNavigationState bridgeNavigation = new();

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
        core.NavigationStarting += OnBridgeNavigationStarting;
        core.NavigationCompleted += OnBridgeNavigationCompleted;
        core.WebMessageReceived += OnBridgeMessageReceived;
    }

    private void DetachBridgeCore()
    {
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
        bridgeNavigation.Start(args.NavigationId);
    }

    private void OnBridgeNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        bridgeNavigation.Complete(args.NavigationId, args.IsSuccess, sender.Source, homeUrl);
    }

    private void OnBridgeMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (!bridgeNavigation.CanReceive(args.Source, sender.Source, homeUrl))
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

        if (!NativeProtocol.TryParse(value, SupportedProtocols, out var request, out var error))
        {
            ShowStatus(Text("原生请求无效：", "Solicitud nativa no válida: ", "Invalid native request: ") + error);
            return;
        }

        NativeResult result;
        try
        {
            object data = request!.Protocol switch
            {
                "getapis" => new
                {
                    protocolVersion = 1,
                    platform = DeviceInfo.Current.Platform.ToString(),
                    features = SupportedProtocols.OrderBy(name => name).ToArray()
                },
                "deviceinfo" => new
                {
                    platform = DeviceInfo.Current.Platform.ToString(),
                    osVersion = DeviceInfo.Current.VersionString,
                    appVersion = AppInfo.Current.VersionString,
                    appBuild = AppInfo.Current.BuildString
                },
                _ => throw new InvalidOperationException("Unsupported native protocol.")
            };
            result = new NativeResult(request.Protocol, request.RequestId, true, data, null);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            result = new NativeResult(request!.Protocol, request.RequestId, false, null, "Native operation failed.");
        }

        sender.PostWebMessageAsJson(result.ToJson());
    }
}
