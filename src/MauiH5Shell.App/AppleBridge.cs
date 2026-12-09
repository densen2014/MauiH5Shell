#if IOS || MACCATALYST
using Foundation;
using MauiH5Shell.Core.Bridge;
using WebKit;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private WKUserContentController? appleBridgeController;

    private void InitializeAppleBridge()
    {
        Browser.HandlerChanged += OnAppleBridgeHandlerChanged;
    }

    private void OnAppleBridgeHandlerChanged(object? sender, EventArgs e)
    {
        InvalidateMobileRequests();
        if (appleBridgeController is not null)
        {
            appleBridgeController.RemoveScriptMessageHandler("MauiH5Shell", WKContentWorld.Page);
            appleBridgeController = null;
        }

        if (Browser.Handler?.PlatformView is not WKWebView webView)
        {
            return;
        }

        appleBridgeController = webView.Configuration.UserContentController;
        appleBridgeController.AddScriptMessageHandler(new AppleMessageHandler(this, webView), WKContentWorld.Page, "MauiH5Shell");
        if (Browser.Source is null)
        {
            Browser.Source = homeUrl;
        }
    }

    private sealed class AppleMessageHandler(MainPage owner, WKWebView view) : NSObject, IWKScriptMessageHandlerWithReply
    {
        [Export("userContentController:didReceiveScriptMessage:replyHandler:")]
        public void DidReceiveScriptMessage(WKUserContentController controller, WKScriptMessage message, Action<NSObject, NSString> replyHandler)
        {
            var origin = message.FrameInfo.SecurityOrigin;
            var host = origin.Host;
            var scheme = origin.Protocol;
            var port = origin.Port;
            if (!message.FrameInfo.MainFrame || message.WebView != view || owner.appleBridgeController != controller ||
                !(string.Equals(scheme, "https", StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(scheme, "http", StringComparison.OrdinalIgnoreCase)) ||
                !Uri.TryCreate($"{scheme}://{(host.Contains(':') ? $"[{host}]" : host)}:{(port == 0 ? (scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? 443 : 80) : port)}/", UriKind.Absolute, out var source) ||
                !TrustedOrigin.Matches(source.AbsoluteUri, owner.homeUrl) ||
                !TrustedOrigin.Matches(view.Url?.AbsoluteString, owner.homeUrl))
            {
                replyHandler(null!, new NSString("Untrusted native request."));
                return;
            }

            if (message.Body is not NSString body ||
                !NativeProtocol.TryParse(body.ToString(), MobileProtocols, out var request, out _))
            {
                replyHandler(null!, new NSString("Invalid native request."));
                return;
            }

            if (request!.Protocol is "tts" or "scan" or "reminder" or "bridgeack")
            {
                owner.HandleMobileOperation(request,
                    json => replyHandler(new NSString(json), null!),
                    () => owner.appleBridgeController == controller && TrustedOrigin.Matches(view.Url?.AbsoluteString, owner.homeUrl));
                return;
            }

            replyHandler(new NSString(NativeDeviceBridge.Handle(request, MobileFeatures).ToJson()), null!);
        }
    }
}
#endif
