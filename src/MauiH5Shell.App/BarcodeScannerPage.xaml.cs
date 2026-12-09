using System.Globalization;
using BarcodeScanning;
using MauiH5Shell.Core.Scanning;

namespace MauiH5Shell.App;

public partial class BarcodeScannerPage : ContentPage
{
    private readonly string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    private readonly TaskCompletionSource<ScanInput?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool closing;
    private bool active;
    private bool cameraPermitted;
    private int detected;

    public Task<ScanInput?> Result => completion.Task;

    public BarcodeScannerPage()
    {
        InitializeComponent();
        Title = Text("扫码", "Escanear", "Scan");
        StatusLabel.Text = Text("请将相机对准条码。", "Apunte la cámara al código.", "Point the camera at a barcode.");
        CancelButton.Text = Text("关闭", "Cerrar", "Close");
        KeyboardInput.Placeholder = Text("条码或扫码枪输入", "Código o entrada de escáner", "Barcode or keyboard scanner input");
        CameraView.BarcodeSymbologies = BarcodeFormats.All;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        active = true;
        try
        {
            var permission = await Permissions.CheckStatusAsync<Permissions.Camera>();
            if (permission != PermissionStatus.Granted)
            {
                permission = await Permissions.RequestAsync<Permissions.Camera>();
            }

            cameraPermitted = permission == PermissionStatus.Granted;
            if (active && !closing)
            {
                if (cameraPermitted)
                {
                    CameraView.CameraEnabled = true;
                }
                else
                {
                    StatusLabel.Text = Text("相机权限未授予。", "No se ha concedido permiso para la cámara.", "Camera permission was not granted.");
                }
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            StatusLabel.Text = Text("无法使用相机，请检查设备和权限。", "No se puede usar la cámara; compruebe el dispositivo y el permiso.", "Cannot use the camera. Check the device and camera permission.");
        }
    }

    protected override void OnDisappearing()
    {
        active = false;
        CameraView.CameraEnabled = false;
        base.OnDisappearing();
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        if (!closing)
        {
            completion.TrySetResult(null);
        }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }

    private void OnDetectionFinished(object? sender, OnDetectionFinishedEventArg e)
    {
        var value = e.BarcodeResults.FirstOrDefault()?.RawValue;
        SubmitInput(value, ScanInputSource.Camera);
    }

    private void OnKeyboardInputCompleted(object? sender, EventArgs e)
    {
        SubmitInput(KeyboardInput.Text, ScanInputSource.KeyboardOrManual);
    }

    private void SubmitInput(string? value, ScanInputSource source)
    {
        if (!ScanInput.TryCreate(value, source, out var result))
        {
            if (source == ScanInputSource.KeyboardOrManual || !string.IsNullOrWhiteSpace(value))
            {
                MainThread.BeginInvokeOnMainThread(() =>
                    StatusLabel.Text = Text("请输入不超过 4096 字符的条码。", "Introduzca un código de hasta 4096 caracteres.", "Enter a barcode of at most 4096 characters."));
            }
            return;
        }

        if (Interlocked.Exchange(ref detected, 1) != 0)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (!active || closing)
            {
                Interlocked.Exchange(ref detected, 0);
                return;
            }

            try
            {
                CameraView.CameraEnabled = false;
                await DisplayAlertAsync(Text("扫码结果", "Resultado", "Scan result"), result!.Value, "OK");
                if (active)
                {
                    await CloseAsync(result);
                }
                else
                {
                    Interlocked.Exchange(ref detected, 0);
                }
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                StatusLabel.Text = Text("无法显示扫码结果。", "No se pudo mostrar el resultado.", "Could not show the scan result.");
                Interlocked.Exchange(ref detected, 0);
                CameraView.CameraEnabled = active && cameraPermitted;
            }
        });
    }

    private async void OnCancelClicked(object? sender, EventArgs e)
    {
        await CloseAsync();
    }

    private async Task CloseAsync(ScanInput? result = null)
    {
        if (closing)
        {
            return;
        }

        closing = true;
        CameraView.CameraEnabled = false;
        try
        {
            await Navigation.PopModalAsync();
            completion.TrySetResult(result);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            closing = false;
            Interlocked.Exchange(ref detected, 0);
            CameraView.CameraEnabled = active && cameraPermitted;
            StatusLabel.Text = Text("无法关闭扫码页面，请重试。", "No se pudo cerrar el escáner; inténtelo de nuevo.", "Could not close the scanner. Try again.");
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
}
