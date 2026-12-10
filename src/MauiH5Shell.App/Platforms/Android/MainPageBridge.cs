using AndroidX.WebKit;
using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private Android.Webkit.WebView? androidBridgeView;
    private Android.Webkit.WebView? androidDemoBridgeView;

    private void InitializeAndroidBridge()
    {
        Browser.HandlerChanged += OnAndroidBridgeHandlerChanged;
        HomeDemoBrowser.HandlerChanged += OnAndroidDemoBridgeHandlerChanged;
    }

    private void OnAndroidBridgeHandlerChanged(object? sender, EventArgs e)
    {
        InvalidateMobileRequests();
        RemoveAndroidMessageListener(androidBridgeView);

        androidBridgeView = Browser.Handler?.PlatformView as Android.Webkit.WebView;
        if (androidBridgeView?.Settings is not null)
        {
            androidBridgeView.Settings.AllowFileAccess = true;
        }
        RefreshAndroidBridge();
        if (androidBridgeView is not null && Browser.Source is null && !string.IsNullOrEmpty(homeUrl))
        {
            Browser.Source = homeUrl;
        }
    }

    private void OnAndroidDemoBridgeHandlerChanged(object? sender, EventArgs e)
    {
        InvalidateMobileRequests();
        RemoveAndroidMessageListener(androidDemoBridgeView);
        androidDemoBridgeView = HomeDemoBrowser.Handler?.PlatformView as Android.Webkit.WebView;
        RefreshAndroidDemoBridge();
    }

    private static void RemoveAndroidMessageListener(Android.Webkit.WebView? view)
    {
        if (view is not null && WebViewFeature.IsFeatureSupported("WEB_MESSAGE_LISTENER"))
        {
            WebViewCompat.RemoveWebMessageListener(view, "MauiH5Shell");
        }
    }

    private void RefreshAndroidBridge()
    {
        if (androidBridgeView is null)
        {
            return;
        }

        if (!WebViewFeature.IsFeatureSupported("WEB_MESSAGE_LISTENER"))
        {
            ShowStatus(Text("此设备不支持原生消息通道。", "El canal nativo no está disponible en este dispositivo.", "The native message channel is unavailable on this device."));
            return;
        }

        RemoveAndroidMessageListener(androidBridgeView);
        WebViewCompat.AddWebMessageListener(androidBridgeView, "MauiH5Shell", new HashSet<string> { "*" }, new AndroidMessageListener(this, isDemo: false));
    }

    private void RefreshAndroidDemoBridge()
    {
        if (androidDemoBridgeView is null || !WebViewFeature.IsFeatureSupported("WEB_MESSAGE_LISTENER"))
        {
            return;
        }

        RemoveAndroidMessageListener(androidDemoBridgeView);
        WebViewCompat.AddWebMessageListener(androidDemoBridgeView, "MauiH5Shell", new HashSet<string> { "*" }, new AndroidMessageListener(this, isDemo: true));
    }

    private sealed class AndroidMessageListener(MainPage owner, bool isDemo) : Java.Lang.Object, WebViewCompat.IWebMessageListener
    {
        public void OnPostMessage(Android.Webkit.WebView? view, WebMessageCompat? message, Android.Net.Uri? sourceOrigin, bool isMainFrame, JavaScriptReplyProxy? replyProxy)
        {
            if (view is null || message is null || sourceOrigin is null || replyProxy is null)
            {
                System.Diagnostics.Debug.WriteLine("Android WebView delivered an incomplete native message.");
                return;
            }

            var pageUrl = view.Url;
            bool IsCurrent() => pageUrl is not null && string.Equals(view.Url, pageUrl, StringComparison.Ordinal) &&
                (isDemo ? owner.showingDemo && owner.androidDemoBridgeView == view
                    : !owner.showingDemo && owner.androidBridgeView == view);

            if (!isMainFrame || !IsCurrent())
            {
                return;
            }

            if (!NativeProtocol.TryParse(message.Data, MobileProtocols, out var request, out var error))
            {
                owner.ShowStatus(owner.Text("原生请求无效：", "Solicitud nativa no válida: ", "Invalid native request: ") + error);
                return;
            }

            if (request!.Protocol is "toolbar" or "theme")
            {
                var generation = owner.mobileGeneration;
                _ = owner.HandleAppearanceRequestAsync(request, replyProxy.PostMessage,
                    () => generation == owner.mobileGeneration && IsCurrent());
                return;
            }
            if (request.Protocol is "tts" or "scan" or "reminder" or "print" or "printble" or "bridgeack")
            {
                owner.HandleMobileOperation(request, replyProxy.PostMessage, IsCurrent);
                return;
            }

            replyProxy.PostMessage(NativeDeviceBridge.Handle(request, MobileFeatures).ToJson());
        }
    }
}
