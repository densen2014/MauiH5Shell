using System.Globalization;
using MauiH5Shell.Core.Navigation;
using MauiH5Shell.Core.Scanning;
using MauiH5Shell.Core.Speech;

namespace MauiH5Shell.App;

public partial class MainPage : ContentPage
{
    private const string DefaultHomeUrl = "https://example.com/";
    private const string HomePreferenceKey = "home_url";
    private string homeUrl = DefaultHomeUrl;
    private string? pendingUrl;
    private bool invalidSavedHome;
    private CancellationTokenSource? speechCancellation;
    private bool scanning;
    private bool printerOpen;
    private readonly string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public MainPage()
    {
        InitializeComponent();
#if WINDOWS
        InitializeWindowsBridge();
#elif ANDROID
        InitializeAndroidBridge();
#elif IOS || MACCATALYST
        InitializeAppleBridge();
#endif

        switch (language)
        {
            case "zh":
                BackButton.Text = "返回";
                RefreshButton.Text = "刷新";
                HomeButton.Text = "首页";
                SettingsButton.Text = "设置";
                ScanButton.Text = "扫码";
                SpeakButton.Text = "朗读";
                StopSpeechButton.Text = "停止朗读";
                ReminderButton.Text = "提醒";
                PrinterButton.Text = "网络打印机";
                BlePrinterButton.Text = "蓝牙打印机";
                break;
            case "es":
                BackButton.Text = "Atrás";
                RefreshButton.Text = "Actualizar";
                HomeButton.Text = "Inicio";
                SettingsButton.Text = "Ajustes";
                ScanButton.Text = "Escanear";
                SpeakButton.Text = "Leer";
                StopSpeechButton.Text = "Detener";
                ReminderButton.Text = "Recordatorio";
                PrinterButton.Text = "Impresora de red";
                BlePrinterButton.Text = "Impresora Bluetooth";
                break;
            default:
                BackButton.Text = "Back";
                RefreshButton.Text = "Refresh";
                HomeButton.Text = "Home";
                SettingsButton.Text = "Settings";
                ScanButton.Text = "Scan";
                SpeakButton.Text = "Speak";
                StopSpeechButton.Text = "Stop";
                ReminderButton.Text = "Reminder";
                PrinterButton.Text = "Network printer";
                BlePrinterButton.Text = "Bluetooth printer";
                break;
        }

        var savedUrl = Preferences.Default.Get(HomePreferenceKey, DefaultHomeUrl);
        if (WebAddress.TryParseHttps(savedUrl, out var savedAddress))
        {
            homeUrl = savedAddress!.AbsoluteUri;
        }
        else
        {
            invalidSavedHome = true;
        }
#if !ANDROID && !IOS && !MACCATALYST
        Browser.Source = homeUrl;
#endif
    }

    private void OnBackClicked(object? sender, EventArgs e)
    {
        if (Browser.CanGoBack)
        {
            Browser.GoBack();
        }
    }

    private void OnRefreshClicked(object? sender, EventArgs e)
    {
        Browser.Reload();
    }

    private void OnHomeClicked(object? sender, EventArgs e)
    {
        Browser.Source = homeUrl;
    }

    private async void OnScanClicked(object? sender, EventArgs e)
    {
        try
        {
            await OpenScannerAsync();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(
                Text("扫码失败", "Error de escaneo", "Scanning failed"),
                Text("无法打开扫码页面。", "No se pudo abrir el escáner.", "Could not open the scanner."),
                "OK");
        }
    }

    private async Task<ScanInput?> OpenScannerAsync()
    {
        if (scanning)
        {
            throw new InvalidOperationException("Scanner is busy.");
        }

        scanning = true;
        ScanButton.IsEnabled = false;
        try
        {
            var scanner = new BarcodeScannerPage();
            await Navigation.PushModalAsync(new NavigationPage(scanner));
            return await scanner.Result;
        }
        finally
        {
            scanning = false;
            ScanButton.IsEnabled = true;
        }
    }

    private async void OnSpeakClicked(object? sender, EventArgs e)
    {
        SpeakButton.IsEnabled = false;
        try
        {
            var value = await DisplayPromptAsync(
                Text("朗读", "Leer", "Speak"),
                Text("输入要朗读的内容", "Introduzca el texto", "Enter text to speak"),
                Text("朗读", "Leer", "Speak"),
                Text("取消", "Cancelar", "Cancel"),
                maxLength: SpeechText.MaximumLength);
            if (value is null)
            {
                return;
            }

            if (!SpeechText.IsValid(value))
            {
                await DisplayAlertAsync(
                    Text("内容无效", "Texto no válido", "Invalid text"),
                    Text("请输入要朗读的内容。", "Introduzca el texto que desea leer.", "Enter text to speak."),
                    "OK");
                return;
            }

            using var cancellation = new CancellationTokenSource();
            speechCancellation = cancellation;
            StopSpeechButton.IsEnabled = true;
            try
            {
                await TextToSpeech.Default.SpeakAsync(value, cancelToken: cancellation.Token);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
            }
            finally
            {
                speechCancellation = null;
                StopSpeechButton.IsEnabled = false;
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(
                Text("朗读失败", "Error de lectura", "Speech failed"),
                Text("无法使用系统语音。", "No se puede utilizar la voz del sistema.", "System speech is unavailable."),
                "OK");
        }
        finally
        {
            SpeakButton.IsEnabled = true;
        }
    }

    private void OnStopSpeechClicked(object? sender, EventArgs e)
    {
        speechCancellation?.Cancel();
#if WINDOWS
        bridgeSpeechCancellation?.Cancel();
#elif ANDROID || IOS || MACCATALYST
        mobileSpeechCancellation?.Cancel();
#endif
    }

    private async void OnReminderClicked(object? sender, EventArgs e)
    {
        ReminderButton.IsEnabled = false;
        try
        {
            await Navigation.PushModalAsync(new NavigationPage(new ReminderPage()));
        }

        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(
                Text("无法打开提醒", "No se puede abrir el recordatorio", "Cannot open reminder"),
                Text("请稍后重试。", "Inténtelo de nuevo.", "Please try again."),
                "OK");
        }
        finally
        {
            ReminderButton.IsEnabled = true;
        }
    }

    private async void OnPrinterClicked(object? sender, EventArgs e)
    {
        try
        {
            await OpenNetworkPrinterAsync(null, null);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(
                Text("无法打开打印机", "No se puede abrir la impresora", "Cannot open printer"),
                Text("请稍后重试。", "Inténtelo de nuevo.", "Please try again."),
                "OK");
        }
    }

    private async Task<NetworkPrintOutcome> OpenNetworkPrinterAsync(string? receipt, Func<bool>? maySubmit)
    {
        if (printerOpen)
        {
            throw new InvalidOperationException("Printer is busy.");
        }
        printerOpen = true;
        PrinterButton.IsEnabled = false;
        try
        {
            var page = new NetworkPrinterPage(receipt, maySubmit);
            await Navigation.PushModalAsync(new NavigationPage(page));
            return await page.Result;
        }
        finally
        {
            printerOpen = false;
            PrinterButton.IsEnabled = true;
        }
    }

    private async void OnBlePrinterClicked(object? sender, EventArgs e)
    {
        try
        {
            await OpenBlePrinterAsync(null, null);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Text("无法打开打印机", "No se puede abrir la impresora", "Cannot open printer"),
                Text("请稍后重试。", "Inténtelo de nuevo.", "Please try again."), "OK");
        }
    }

    private async Task<NetworkPrintOutcome> OpenBlePrinterAsync(string? receipt, Func<bool>? maySubmit)
    {
        if (printerOpen)
        {
            throw new InvalidOperationException("Printer is busy.");
        }
        printerOpen = true;
        BlePrinterButton.IsEnabled = false;
        PrinterButton.IsEnabled = false;
        try
        {
            var page = new BlePrinterPage(receipt, maySubmit);
            await Navigation.PushModalAsync(new NavigationPage(page));
            return await page.Result;
        }
        finally
        {
            BlePrinterButton.IsEnabled = true;
            PrinterButton.IsEnabled = true;
            printerOpen = false;
        }
    }

    protected override void OnDisappearing()
    {
        speechCancellation?.Cancel();
#if WINDOWS
        bridgeSpeechCancellation?.Cancel();
#elif ANDROID || IOS || MACCATALYST
        mobileSpeechCancellation?.Cancel();
#endif
        base.OnDisappearing();
    }

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        var value = await DisplayPromptAsync(
            Text("首页地址", "Dirección de inicio", "Home address"),
            Text("请输入 HTTPS 地址", "Introduzca una dirección HTTPS", "Enter an HTTPS address"),
            Text("保存", "Guardar", "Save"),
            Text("取消", "Cancelar", "Cancel"),
            initialValue: homeUrl,
            keyboard: Keyboard.Url);
        if (value is null)
        {
            return;
        }

        if (!WebAddress.TryParseHttps(value, out var address))
        {
            await DisplayAlertAsync(
                Text("地址无效", "Dirección no válida", "Invalid address"),
                Text("请输入不含用户名和密码的 HTTPS 地址。", "Introduzca una dirección HTTPS sin credenciales.", "Enter an HTTPS address without credentials."),
                "OK");
            return;
        }

        homeUrl = address!.AbsoluteUri;
#if ANDROID || IOS || MACCATALYST
        InvalidateMobileRequests();
#endif
        Preferences.Default.Set(HomePreferenceKey, homeUrl);
        invalidSavedHome = false;
#if ANDROID
        RefreshAndroidBridge();
#endif
        Browser.Source = homeUrl;
    }

    private void OnNavigating(object? sender, WebNavigatingEventArgs e)
    {
#if ANDROID || IOS || MACCATALYST
        InvalidateMobileRequests();
#endif
        if (!WebAddress.TryParseHttps(e.Url, out _))
        {
            e.Cancel = true;
            ShowStatus(Text("仅允许打开 HTTPS 页面。", "Solo se permiten páginas HTTPS.", "Only HTTPS pages can be opened."));
            return;
        }

        pendingUrl = e.Url;
        StatusLabel.IsVisible = false;
    }

    private void OnNavigated(object? sender, WebNavigatedEventArgs e)
    {
        BackButton.IsEnabled = Browser.CanGoBack;
        if (!string.Equals(pendingUrl, e.Url, StringComparison.Ordinal))
        {
            return;
        }

        pendingUrl = null;
        if (e.Result != WebNavigationResult.Success)
        {
            ShowStatus(Text("页面加载失败，请刷新或返回首页。", "No se pudo cargar la página. Actualice o vuelva al inicio.", "Page load failed. Refresh or return home."));
        }
        else if (invalidSavedHome)
        {
            invalidSavedHome = false;
            ShowStatus(Text("保存的地址无效，请在设置中重新保存。", "La dirección guardada no es válida; vuelva a guardarla en ajustes.", "The saved address is invalid; save a new one in settings."));
        }
    }

    private void ShowStatus(string message)
    {
        StatusLabel.Text = message;
        StatusLabel.IsVisible = true;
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
