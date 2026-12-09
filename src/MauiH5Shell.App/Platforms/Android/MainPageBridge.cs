using AndroidX.WebKit;
using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private Android.Webkit.WebView? androidBridgeView;

    private void InitializeAndroidBridge()
    {
        Browser.HandlerChanged += OnAndroidBridgeHandlerChanged;
    }

    private void OnAndroidBridgeHandlerChanged(object? sender, EventArgs e)
    {
        InvalidateMobileRequests();
        if (androidBridgeView is not null && WebViewFeature.IsFeatureSupported("WEB_MESSAGE_LISTENER"))
        {
            WebViewCompat.RemoveWebMessageListener(androidBridgeView, "MauiH5Shell");
        }

        androidBridgeView = Browser.Handler?.PlatformView as Android.Webkit.WebView;
        RefreshAndroidBridge();
        if (androidBridgeView is not null && Browser.Source is null)
        {
            Browser.Source = homeUrl;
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

        WebViewCompat.RemoveWebMessageListener(androidBridgeView, "MauiH5Shell");
        var origin = new Uri(homeUrl).GetLeftPart(UriPartial.Authority);
        WebViewCompat.AddWebMessageListener(androidBridgeView, "MauiH5Shell", new HashSet<string> { origin }, new AndroidMessageListener(this));
    }

    private sealed class AndroidMessageListener(MainPage owner) : Java.Lang.Object, WebViewCompat.IWebMessageListener
    {
        public void OnPostMessage(Android.Webkit.WebView? view, WebMessageCompat? message, Android.Net.Uri? sourceOrigin, bool isMainFrame, JavaScriptReplyProxy? replyProxy)
        {
            if (view is null || message is null || sourceOrigin is null || replyProxy is null)
            {
                System.Diagnostics.Debug.WriteLine("Android WebView delivered an incomplete native message.");
                return;
            }

            if (!isMainFrame || !TrustedOrigin.Matches(sourceOrigin.ToString(), owner.homeUrl) ||
                !TrustedOrigin.Matches(view.Url, owner.homeUrl))
            {
                return;
            }

            if (!NativeProtocol.TryParse(message.Data, MobileProtocols, out var request, out var error))
            {
                owner.ShowStatus(owner.Text("原生请求无效：", "Solicitud nativa no válida: ", "Invalid native request: ") + error);
                return;
            }

            if (request!.Protocol is "tts" or "scan" or "reminder" or "print" or "printble" or "bridgeack")
            {
                owner.HandleMobileOperation(request, replyProxy.PostMessage, () =>
                    owner.androidBridgeView == view && TrustedOrigin.Matches(view.Url, owner.homeUrl));
                return;
            }

            replyProxy.PostMessage(NativeDeviceBridge.Handle(request, MobileFeatures).ToJson());
        }
    }
}
