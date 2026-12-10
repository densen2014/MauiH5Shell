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
            if (!message.FrameInfo.MainFrame || message.WebView != view || owner.appleBridgeController != controller ||
                view.Url?.AbsoluteString is null)
            {
                replyHandler(null!, new NSString("Inactive native request."));
                return;
            }

            if (message.Body is not NSString body ||
                !NativeProtocol.TryParse(body.ToString(), NativeDeviceBridge.SupportedProtocols, out var request, out _))
            {
                replyHandler(null!, new NSString("Invalid native request."));
                return;
            }

            replyHandler(new NSString(NativeDeviceBridge.Handle(request!).ToJson()), null!);
        }
    }
}
#endif
