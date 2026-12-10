using System.Globalization;
using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.App;

internal enum NetworkPrintOutcome
{
    Cancelled,
    Sent,
    Uncertain
}

public partial class NetworkPrinterPage : ContentPage
{
    private const string PrinterAddressPreferenceKey = "network_printer_address";
    private const string PrinterPortPreferenceKey = "network_printer_port";
    private static readonly TcpReceiptPrinter Printer = new();
    private readonly string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    private readonly TaskCompletionSource<NetworkPrintOutcome> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Func<bool>? maySubmit;
    private readonly byte[]? structuredBytes;
    private bool printing;
    private bool sent;
    private bool uncertain;
    private bool closing;

    internal Task<NetworkPrintOutcome> Result => completion.Task;

    public NetworkPrinterPage(string? receipt = null, Func<bool>? maySubmit = null, byte[]? structuredBytes = null)
    {
        InitializeComponent();
        AddressEntry.Text = Preferences.Default.Get(PrinterAddressPreferenceKey, string.Empty);
        PortEntry.Text = Preferences.Default.Get(PrinterPortPreferenceKey, "9100");
        AddressEntry.TextChanged += OnPrinterAddressChanged;
        PortEntry.TextChanged += OnPrinterPortChanged;
        this.maySubmit = maySubmit;
        this.structuredBytes = structuredBytes;
        if (receipt is not null)
        {
            ReceiptEditor.Text = receipt;
        }
        Title = Text("网络打印机", "Impresora de red", "Network printer");
        AddressLabel.Text = Text("打印机 IP 地址或域名", "IP o nombre del servidor", "Printer IP address or hostname");
        PortLabel.Text = Text("端口", "Puerto", "Port");
        ReceiptLabel.Text = Text("小票内容（可打印 ASCII）", "Texto del recibo (ASCII imprimible)", "Receipt text (printable ASCII)");
        if (structuredBytes is not null)
        {
            ReceiptLabel.Text = Text("打印内容（含条码、二维码和切纸选项）", "Contenido de impresión y opciones", "Print content and options");
            ReceiptEditor.IsReadOnly = true;
        }
        PrintButton.Text = Text("打印小票", "Imprimir recibo", "Print receipt");
        CloseButton.Text = Text("关闭", "Cerrar", "Close");
#if !WINDOWS && !ANDROID
        PrintButton.IsEnabled = false;
        StatusLabel.Text = Text("此平台暂不支持网络打印。", "La impresión de red no está disponible en esta plataforma.", "Network printing is not available on this platform.");
        StatusLabel.IsVisible = true;
#endif
    }

    private void OnPrinterAddressChanged(object? sender, TextChangedEventArgs e)
    {
        SavePrinterPreference(PrinterAddressPreferenceKey, e.NewTextValue);
    }

    private void OnPrinterPortChanged(object? sender, TextChangedEventArgs e)
    {
        SavePrinterPreference(PrinterPortPreferenceKey, e.NewTextValue);
    }

    private void SavePrinterPreference(string key, string? value)
    {
        try
        {
            Preferences.Default.Set(key, value ?? string.Empty);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            StatusLabel.Text = Text("无法保存打印机配置。", "No se pudo guardar la configuración de la impresora.", "Could not save printer settings.");
            StatusLabel.IsVisible = true;
        }
    }

    private async void OnPrintClicked(object? sender, EventArgs e)
    {
        if (printing)
        {
            return;
        }
        if (sent)
        {
            await CloseAsync();
            return;
        }
        var host = AddressEntry.Text?.Trim() ?? string.Empty;
        if (!TcpReceiptPrinter.IsValidHost(host) ||
            !int.TryParse(PortEntry.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var port) ||
            port is < 1 or > 65535)
        {
            await DisplayAlertAsync(Title, Text("请输入有效的 IP 地址或域名和端口。", "Introduzca una IP o un nombre y un puerto válidos.", "Enter a valid IP address or hostname and port."), "OK");
            return;
        }

        byte[] bytes;
        try
        {
            bytes = structuredBytes ?? PrintableReceipt.Build(ReceiptEditor.Text);
        }
        catch (ArgumentException)
        {
            await DisplayAlertAsync(Title, Text("请输入不超过 4096 字符的可打印 ASCII 内容。", "Introduzca hasta 4096 caracteres ASCII imprimibles.", "Enter up to 4096 printable ASCII characters."), "OK");
            return;
        }

        printing = true;
        PrintButton.IsEnabled = false;
        CloseButton.IsEnabled = false;
        ReceiptEditor.IsEnabled = false;
        try
        {
            var confirmed = await DisplayAlertAsync(
                Title,
                Text($"向 {host}（端口 {port}）发送小票？此连接不加密。", $"¿Enviar el recibo a {host} (puerto {port})? La conexión no está cifrada.", $"Send the receipt to {host} (port {port})? The connection is not encrypted."),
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
                await DisplayAlertAsync(Title, Text("局域网权限未授予，仍会尝试连接；局域网目标可能无法访问。", "No se concedió acceso a la red local; se intentará la conexión igualmente.", "Local network access was denied. The connection will still be attempted, but local targets may be unreachable."), "OK");
            }
#endif
            if (maySubmit is not null && !maySubmit())
            {
                await DisplayAlertAsync(Title, Text("网页已切换，打印请求已失效。", "La página cambió; la solicitud ha caducado.", "The page changed; the print request has expired."), "OK");
                return;
            }
            uncertain = true;
            await Printer.SendAsync(host, port, bytes);
            sent = true;
            uncertain = false;
            await DisplayAlertAsync(Title, Text("数据已发送，请检查打印机。", "Datos enviados. Compruebe la impresora.", "Data sent. Check the printer."), "OK");
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("发送失败；请检查地址、网络及局域网权限。打印状态可能不确定，请检查后再重试。", "Error de envío; compruebe la dirección, la red y el permiso de red local antes de reintentar.", "Send failed; check the address, network and local network permission. Check the printer before retrying."), "OK");
        }
        finally
        {
            printing = false;
            CloseButton.IsEnabled = true;
            ReceiptEditor.IsEnabled = true;
#if WINDOWS || ANDROID
            PrintButton.IsEnabled = !sent || maySubmit is null;
#endif
        }
        if (sent && maySubmit is not null)
        {
            await CloseAsync();
        }
        else if (sent)
        {
            sent = false;
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e)
    {
        if (printing)
        {
            return;
        }
        await CloseAsync();
    }

    private async Task CloseAsync()
    {
        if (closing)
        {
            return;
        }
        closing = true;
        try
        {
            await Navigation.PopModalAsync();
            completion.TrySetResult(GetOutcome());
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            closing = false;
            await DisplayAlertAsync(Title, Text("无法关闭页面。", "No se pudo cerrar la página.", "Could not close the page."), "OK");
        }
    }

    protected override bool OnBackButtonPressed()
    {
        if (!printing)
        {
            _ = CloseAsync();
        }
        return true;
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        if (!closing)
        {
            completion.TrySetResult(GetOutcome());
        }
    }

    private NetworkPrintOutcome GetOutcome()
    {
        return sent ? NetworkPrintOutcome.Sent : uncertain ? NetworkPrintOutcome.Uncertain : NetworkPrintOutcome.Cancelled;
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
