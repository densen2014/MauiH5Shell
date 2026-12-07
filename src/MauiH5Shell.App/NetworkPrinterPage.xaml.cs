using System.Globalization;
using System.Net;
using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.App;

public partial class NetworkPrinterPage : ContentPage
{
    private static readonly TcpReceiptPrinter Printer = new();
    private readonly string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public NetworkPrinterPage()
    {
        InitializeComponent();
        Title = Text("网络打印机", "Impresora de red", "Network printer");
        AddressLabel.Text = Text("局域网 IPv4 地址", "Dirección IPv4 local", "Local IPv4 address");
        PortLabel.Text = Text("端口", "Puerto", "Port");
        PrintButton.Text = Text("打印测试小票", "Imprimir prueba", "Print test receipt");
        CloseButton.Text = Text("关闭", "Cerrar", "Close");
#if !WINDOWS && !ANDROID
        PrintButton.IsEnabled = false;
        StatusLabel.Text = Text("此平台暂不支持网络打印。", "La impresión de red no está disponible en esta plataforma.", "Network printing is not available on this platform.");
        StatusLabel.IsVisible = true;
#endif
    }

    private async void OnPrintClicked(object? sender, EventArgs e)
    {
        if (!IPAddress.TryParse(AddressEntry.Text, out var address) ||
            !TcpReceiptPrinter.IsLocalAddress(address) ||
            !int.TryParse(PortEntry.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var port) ||
            port is < 1 or > 65535)
        {
            await DisplayAlertAsync(Title, Text("请输入有效的局域网 IPv4 地址和端口。", "Introduzca una dirección IPv4 local y un puerto válidos.", "Enter a valid local IPv4 address and port."), "OK");
            return;
        }

        PrintButton.IsEnabled = false;
        try
        {
            var confirmed = await DisplayAlertAsync(
                Title,
                Text($"向 {address}:{port} 发送测试小票？", $"¿Enviar una prueba a {address}:{port}?", $"Send a test receipt to {address}:{port}?"),
                Text("发送", "Enviar", "Send"),
                Text("取消", "Cancelar", "Cancel"));
            if (!confirmed)
            {
                return;
            }

#if ANDROID
            if (OperatingSystem.IsAndroidVersionAtLeast(37) &&
                await Permissions.RequestAsync<LocalNetworkPermission>() != PermissionStatus.Granted)
            {
                await DisplayAlertAsync(Title, Text("请允许局域网访问后重试。", "Permita el acceso a la red local y vuelva a intentarlo.", "Allow local network access and try again."), "OK");
                return;
            }
#endif
            var bytes = new EscPosReceipt()
                .Align(ReceiptAlignment.Center)
                .Line("TEST RECEIPT")
                .Feed(3)
                .ToArray();
            await Printer.SendAsync(address, port, bytes);
            await DisplayAlertAsync(Title, Text("数据已发送，请检查打印机。", "Datos enviados. Compruebe la impresora.", "Data sent. Check the printer."), "OK");
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("发送失败；打印状态可能不确定，请检查后再重试。", "Error de envío; compruebe la impresora antes de reintentar.", "Send failed; check the printer before retrying."), "OK");
        }
        finally
        {
#if WINDOWS || ANDROID
            PrintButton.IsEnabled = true;
#endif
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e)
    {
        try
        {
            await Navigation.PopModalAsync();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("无法关闭页面。", "No se pudo cerrar la página.", "Could not close the page."), "OK");
        }
    }

    private string Text(string chinese, string spanish, string english)
    {
        return language switch
        {
            "zh" => chinese,
            "es" => spanish,
            _ => english
        };
    }

#if ANDROID
    private sealed class LocalNetworkPermission : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            OperatingSystem.IsAndroidVersionAtLeast(37)
                ? [(Android.Manifest.Permission.AccessLocalNetwork, true)]
                : [];
    }
#endif
}
