using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.App;

internal static class NativeDeviceBridge
{
    internal static readonly IReadOnlySet<string> SupportedProtocols =
        new HashSet<string>(StringComparer.Ordinal) { "getapis", "deviceinfo" };

    internal static NativeResult Handle(NativeRequest request, IReadOnlySet<string>? supportedProtocols = null)
    {
        try
        {
            object data = request.Protocol switch
            {
                "getapis" => new
                {
                    protocolVersion = 1,
                    platform = DeviceInfo.Current.Platform.ToString(),
                    features = (supportedProtocols ?? SupportedProtocols).OrderBy(name => name).ToArray()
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
            return new NativeResult(request.Protocol, request.RequestId, true, data, null);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            return new NativeResult(request.Protocol, request.RequestId, false, null, "Native operation failed.");
        }
    }
}
