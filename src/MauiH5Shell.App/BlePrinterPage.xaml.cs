using System.Globalization;
#if ANDROID
using MauiH5Shell.Core.Printing;
using Plugin.BLE;
using Plugin.BLE.Abstractions;
using Plugin.BLE.Abstractions.Contracts;
#endif

namespace MauiH5Shell.App;

public partial class BlePrinterPage : ContentPage
{
    private readonly string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    private CancellationTokenSource? operation = null;
    private readonly TaskCompletionSource<NetworkPrintOutcome> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Func<bool>? maySubmit;
    private readonly byte[]? structuredBytes;
    private bool sent = false;
    private bool uncertain = false;
    private bool closing;
#if ANDROID
    private readonly List<IDevice> devices = [];
    private readonly BleChunkWriter writer = new();
#endif

    internal Task<NetworkPrintOutcome> Result => completion.Task;

    public BlePrinterPage(string? receipt = null, Func<bool>? maySubmit = null, byte[]? structuredBytes = null)
    {
        InitializeComponent();
        this.maySubmit = maySubmit;
        this.structuredBytes = structuredBytes;
        if (receipt is not null)
        {
            ReceiptEditor.Text = receipt;
        }
        Title = Text("蓝牙打印机", "Impresora Bluetooth", "Bluetooth printer");
        ScanButton.Text = Text("搜索设备", "Buscar dispositivos", "Scan for devices");
        DeviceLabel.Text = Text("设备", "Dispositivo", "Device");
        ReceiptLabel.Text = Text("小票内容（可打印 ASCII）", "Texto del recibo (ASCII imprimible)", "Receipt text (printable ASCII)");
        if (structuredBytes is not null)
        {
            ReceiptLabel.Text = Text("打印内容（含条码、二维码和切纸选项）", "Contenido de impresión y opciones", "Print content and options");
            ReceiptEditor.IsReadOnly = true;
        }
        PrintButton.Text = Text("连接并打印小票", "Conectar e imprimir recibo", "Connect and print receipt");
        CloseButton.Text = Text("关闭", "Cerrar", "Close");
#if !ANDROID
        ScanButton.IsEnabled = false;
        StatusLabel.Text = Text("此平台暂不支持蓝牙打印。", "La impresión Bluetooth no está disponible en esta plataforma.", "Bluetooth printing is not available on this platform.");
        StatusLabel.IsVisible = true;
#endif
    }

    private async void OnScanClicked(object? sender, EventArgs e)
    {
#if ANDROID
        if (operation is not null)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        operation = cancellation;
        SetBusy(true);
        devices.Clear();
        DevicePicker.Items.Clear();
        try
        {
            if (await Permissions.RequestAsync<BlePermissions>() != PermissionStatus.Granted)
            {
                throw new InvalidOperationException("Bluetooth permission was denied.");
            }
            if (!CrossBluetoothLE.Current.IsOn)
            {
                throw new InvalidOperationException("Bluetooth is unavailable or turned off.");
            }

            var adapter = CrossBluetoothLE.Current.Adapter;
            if (adapter.IsScanning)
            {
                throw new InvalidOperationException("Another Bluetooth scan is already running.");
            }

            adapter.ScanTimeout = 8000;
            await adapter.StartScanningForDevicesAsync(cancellationToken: cancellation.Token);
            foreach (var device in adapter.DiscoveredDevices)
            {
                devices.Add(device);
                DevicePicker.Items.Add($"{(string.IsNullOrWhiteSpace(device.Name) ? Text("未命名", "Sin nombre", "Unnamed") : device.Name)} ({device.Id})");
            }
            StatusLabel.Text = devices.Count == 0
                ? Text("未找到设备。", "No se encontraron dispositivos.", "No devices found.")
                : Text("请选择设备。", "Seleccione un dispositivo.", "Select a device.");
            StatusLabel.IsVisible = true;
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            StatusLabel.Text = Text("搜索失败，请检查蓝牙和权限后重试。", "Error de búsqueda. Compruebe Bluetooth y los permisos.", "Scan failed. Check Bluetooth and permissions.");
            StatusLabel.IsVisible = true;
        }
        finally
        {
            operation = null;
            SetBusy(false);
        }
#endif
    }

    private async void OnPrintClicked(object? sender, EventArgs e)
    {
#if ANDROID
        if (operation is not null || DevicePicker.SelectedIndex < 0 || DevicePicker.SelectedIndex >= devices.Count)
        {
            await DisplayAlertAsync(Title, Text("请先选择设备。", "Seleccione un dispositivo.", "Select a device first."), "OK");
            return;
        }
        if (maySubmit is not null && !maySubmit())
        {
            await DisplayAlertAsync(Title, Text("网页已切换，打印请求已失效。", "La página cambió; la solicitud ha caducado.", "The page changed; the print request has expired."), "OK");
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

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        operation = cancellation;
        SetBusy(true);
        var device = devices[DevicePicker.SelectedIndex];
        var adapter = CrossBluetoothLE.Current.Adapter;
        var connected = false;
        try
        {
            await adapter.ConnectToDeviceAsync(device, cancellationToken: cancellation.Token);
            connected = true;
            var candidates = new List<ICharacteristic>();
            foreach (var service in await device.GetServicesAsync(cancellation.Token))
            {
                foreach (var characteristic in await service.GetCharacteristicsAsync(cancellation.Token))
                {
                    if ((characteristic.Properties & CharacteristicPropertyType.Write) != 0)
                    {
                        candidates.Add(characteristic);
                    }
                }
            }
            if (candidates.Count == 0)
            {
                throw new InvalidOperationException("No write-with-response characteristic was found.");
            }

            var choices = candidates.Select(c => $"{c.Service.Id} / {c.Id}").ToArray();
            var selection = await DisplayActionSheetAsync(
                Text("选择打印机写入特征", "Seleccione la característica de impresión", "Select the printer write characteristic"),
                Text("取消", "Cancelar", "Cancel"), null, choices);
            var index = Array.IndexOf(choices, selection);
            if (index < 0)
            {
                return;
            }
            cancellation.Token.ThrowIfCancellationRequested();
            var confirmed = await DisplayAlertAsync(Title,
                Text("确认向所选特征发送小票？", "¿Enviar el recibo a la característica seleccionada?", "Send the receipt to the selected characteristic?"),
                Text("发送", "Enviar", "Send"), Text("取消", "Cancelar", "Cancel"));
            if (!confirmed)
            {
                return;
            }
            cancellation.Token.ThrowIfCancellationRequested();
            if (maySubmit is not null && !maySubmit())
            {
                await DisplayAlertAsync(Title, Text("网页已切换，打印请求已失效。", "La página cambió; la solicitud ha caducado.", "The page changed; the print request has expired."), "OK");
                return;
            }
            var characteristicToWrite = candidates[index];
            characteristicToWrite.WriteType = CharacteristicWriteType.WithResponse;
            await writer.SendAsync(bytes, 20, async (chunk, token) =>
            {
                uncertain = true;
                var result = await MainThread.InvokeOnMainThreadAsync(() => characteristicToWrite.WriteAsync(chunk.ToArray(), token));
                if (result != 0)
                {
                    throw new InvalidOperationException($"Bluetooth write failed: {result}.");
                }
            }, cancellation.Token);
            sent = true;
            uncertain = false;
            await DisplayAlertAsync(Title, Text("数据已发送，请检查打印机。", "Datos enviados. Compruebe la impresora.", "Data sent. Check the printer."), "OK");
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("连接或发送失败；请检查打印机后再重试。", "Error de conexión o envío; compruebe la impresora antes de reintentar.", "Connection or send failed; check the printer before retrying."), "OK");
        }
        finally
        {
            if (connected)
            {
                try
                {
                    await adapter.DisconnectDeviceAsync(device);
                }
                catch (Exception exception)
                {
                    System.Diagnostics.Debug.WriteLine(exception);
                    await DisplayAlertAsync(Title, Text("蓝牙断开失败。", "No se pudo desconectar Bluetooth.", "Could not disconnect Bluetooth."), "OK");
                }
            }
            operation = null;
            SetBusy(false);
        }
        if (sent && maySubmit is not null)
        {
            await CloseAsync();
        }
        else if (sent)
        {
            sent = false;
        }
#endif
    }

    private async void OnCloseClicked(object? sender, EventArgs e)
    {
        if (operation is not null)
        {
            return;
        }
        await CloseAsync();
    }

    private async Task CloseAsync()
    {
        if (closing || operation is not null)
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
        if (operation is null)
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
            operation?.Cancel();
            completion.TrySetResult(GetOutcome());
        }
    }

    private NetworkPrintOutcome GetOutcome()
    {
        return sent ? NetworkPrintOutcome.Sent : uncertain ? NetworkPrintOutcome.Uncertain : NetworkPrintOutcome.Cancelled;
    }

    protected override void OnDisappearing()
    {
        operation?.Cancel();
        base.OnDisappearing();
    }

    private void SetBusy(bool busy)
    {
#if ANDROID
        ScanButton.IsEnabled = !busy;
        PrintButton.IsEnabled = !busy && devices.Count > 0 && (!sent || maySubmit is null);
#endif
        CloseButton.IsEnabled = !busy;
        DevicePicker.IsEnabled = !busy;
        ReceiptEditor.IsEnabled = !busy;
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
    private sealed class BlePermissions : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            OperatingSystem.IsAndroidVersionAtLeast(31)
                ? [(Android.Manifest.Permission.BluetoothScan, true), (Android.Manifest.Permission.BluetoothConnect, true)]
                : [(Android.Manifest.Permission.AccessFineLocation, true)];
    }
#endif
}
