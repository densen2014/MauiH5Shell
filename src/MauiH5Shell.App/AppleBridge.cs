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
        if (Browser.Source is null && !string.IsNullOrEmpty(homeUrl))
        {
            Browser.Source = homeUrl;
        }
    }

    private sealed class AppleMessageHandler(MainPage owner, WKWebView view) : NSObject, IWKScriptMessageHandlerWithReply
    {
        [Export("userContentController:didReceiveScriptMessage:replyHandler:")]
        public void DidReceiveScriptMessage(WKUserContentController controller, WKScriptMessage message, Action<NSObject, NSString> replyHandler)
        {
            var pageUrl = view.Url?.AbsoluteString;
            bool IsCurrent() => pageUrl is not null && !owner.showingDemo && owner.appleBridgeController == controller &&
                string.Equals(view.Url?.AbsoluteString, pageUrl, StringComparison.Ordinal);
            if (!message.FrameInfo.MainFrame || message.WebView != view || !IsCurrent())
            {
                replyHandler(null!, new NSString("Inactive native request."));
                return;
            }

            if (message.Body is not NSString body ||
                !NativeProtocol.TryParse(body.ToString(), MobileProtocols, out var request, out _))
            {
                replyHandler(null!, new NSString("Invalid native request."));
                return;
            }

            if (request!.Protocol is "toolbar" or "theme")
            {
                var generation = owner.mobileGeneration;
                _ = owner.HandleAppearanceRequestAsync(request,
                    json => replyHandler(new NSString(json), null!),
                    () => generation == owner.mobileGeneration && IsCurrent());
                return;
            }
            if (request.Protocol is "tts" or "scan" or "reminder" or "bridgeack")
            {
                owner.HandleMobileOperation(request,
                    json => replyHandler(new NSString(json), null!),
                    IsCurrent);
                return;
            }

            replyHandler(new NSString(NativeDeviceBridge.Handle(request, MobileFeatures).ToJson()), null!);
        }
    }
}
#endif
