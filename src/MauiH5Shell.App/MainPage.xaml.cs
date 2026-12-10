using System.Globalization;
using MauiH5Shell.Core.Navigation;
using MauiH5Shell.Core.Scanning;
using MauiH5Shell.Core.Speech;

namespace MauiH5Shell.App;

public partial class MainPage : ContentPage
{
    private const string HomePreferenceKey = "home_url";
    private string homeUrl = string.Empty;
    private string? pendingUrl;
    private bool invalidSavedHome;
    private bool showingDemo;
    private CancellationTokenSource? speechCancellation;
    private bool scanning;
    private bool printerOpen;
    private bool speaking;
    private bool reminderOpen;
    private CancellationTokenSource? toolbarTimer;
    private readonly string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public MainPage()
    {
        InitializeComponent();
        InitializeToolbar();
#if WINDOWS
        HomeDemoBrowser.WebViewInitializing += ConfigureDemoWebView;
        InitializeWindowsBridge();
#elif ANDROID
        InitializeAndroidBridge();
#elif IOS || MACCATALYST
        InitializeAppleBridge();
#endif

        switch (language)
        {
            case "zh":
                RefreshButton.Text = "刷新";
                SettingsButton.Text = "设置";
                ScanButton.Text = "扫码";
                break;
            case "es":
                RefreshButton.Text = "Actualizar";
                SettingsButton.Text = "Ajustes";
                ScanButton.Text = "Escanear";
                break;
            default:
                RefreshButton.Text = "Refresh";
                SettingsButton.Text = "Settings";
                ScanButton.Text = "Scan";
                break;
        }
        SemanticProperties.SetDescription(ToolbarHandle, Text("点击展开或拖动工具栏", "Toque para abrir o arrastre la barra", "Tap to open or drag the toolbar"));

        var savedUrl = Preferences.Default.Get(HomePreferenceKey, string.Empty);
        if (WebAddress.TryParsePage(savedUrl, out var savedAddress))
        {
            homeUrl = savedAddress!.AbsoluteUri;
        }
        else if (!string.IsNullOrEmpty(savedUrl))
        {
            invalidSavedHome = true;
        }
        showingDemo = string.IsNullOrEmpty(homeUrl);
#if WINDOWS
        HomeDemoBrowser.IsVisible = false;
        Browser.IsVisible = true;
#else
        HomeDemoBrowser.IsVisible = showingDemo;
        Browser.IsVisible = !showingDemo;
#endif
        if (invalidSavedHome)
        {
            ShowStatus(Text("保存的地址无效，请在设置中重新保存。", "La dirección guardada no es válida; vuelva a guardarla en ajustes.", "The saved address is invalid; save a new one in settings."));
        }
#if !ANDROID && !IOS && !MACCATALYST
        if (!showingDemo)
        {
            Browser.Source = homeUrl;
        }
#if WINDOWS
        else
        {
            Browser.Source = MauiH5Shell.Core.Bridge.WindowsDemoOrigin.Home;
        }
#endif
#endif
    }

    private void OnBackClicked(object? sender, EventArgs e)
    {
#if WINDOWS
        if (Browser.CanGoBack)
        {
            Browser.GoBack();
        }
#else
        if (showingDemo)
        {
            _ = RunDemoScriptAsync("if (!location.pathname.endsWith('/demo/index.html')) { history.back(); }");
        }
        else if (Browser.CanGoBack)
        {
            Browser.GoBack();
        }
#endif
    }

    private void OnRefreshClicked(object? sender, EventArgs e)
    {
        WakeToolbar();
#if WINDOWS
        Browser.Reload();
#else
        if (showingDemo)
        {
            _ = RunDemoScriptAsync("location.reload();");
        }
        else
        {
            Browser.Reload();
        }
#endif
    }

    private void OnHomeClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(homeUrl))
        {
            ShowDemo();
            _ = NavigateDemoHomeAsync();
        }
        else
        {
            ShowWebsite();
            Browser.Source = homeUrl;
        }
    }

    private Task NavigateDemoHomeAsync()
    {
#if WINDOWS
        Browser.Source = MauiH5Shell.Core.Bridge.WindowsDemoOrigin.Home;
        return Task.CompletedTask;
#else
        return RunDemoScriptAsync("location.assign('/demo/index.html');");
#endif
    }

#if !WINDOWS
    private async Task RunDemoScriptAsync(string script)
    {
        try
        {
            if (HomeDemoBrowser.Handler is null)
            {
                throw new InvalidOperationException("The demo browser is not ready.");
            }
            await HomeDemoBrowser.EvaluateJavaScriptAsync(script);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            ShowStatus(Text("本地演示操作失败，请重试。", "No se pudo completar la operación. Inténtelo de nuevo.", "Demo action failed. Please try again."));
        }
    }
#endif

    private void ShowDemo()
    {
#if WINDOWS
        InvalidateBridgeRequests();
        bridgeNavigation.Reset();
#elif ANDROID || IOS || MACCATALYST
        InvalidateMobileRequests();
#endif
        showingDemo = true;
        pendingUrl = null;
        StatusLabel.IsVisible = false;
#if WINDOWS
        Browser.IsVisible = true;
        HomeDemoBrowser.IsVisible = false;
#else
        Browser.IsVisible = false;
        HomeDemoBrowser.IsVisible = true;
#endif
    }

    private void ShowWebsite()
    {
#if WINDOWS
        if (showingDemo)
        {
            InvalidateBridgeRequests();
            bridgeNavigation.Reset();
        }
#endif
        showingDemo = false;
        StatusLabel.IsVisible = false;
        HomeDemoBrowser.IsVisible = false;
        Browser.IsVisible = true;
    }

#if WINDOWS
    private static void ConfigureDemoWebView(object? sender, WebViewInitializingEventArgs e)
    {
        var platformArgs = e.PlatformArgs
            ?? throw new InvalidOperationException("Windows WebView initialization options are unavailable.");
        var languages = Windows.Globalization.ApplicationLanguages.Languages;
        if (languages.Count > 0)
        {
            var options = platformArgs.EnvironmentOptions ?? new Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions();
            if (string.IsNullOrEmpty(options.Language))
            {
                options.Language = languages[0];
            }
            platformArgs.EnvironmentOptions = options;
        }
    }
#endif

    private async void OnScanClicked(object? sender, EventArgs e)
    {
        WakeToolbar();
        try
        {
            var input = await OpenScannerAsync();
            if (input is null || !input.Value.StartsWith(ScanCommand.Prefix, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            if (!ScanCommand.TryParse(input.Value, out var command, out var address))
            {
                await DisplayAlertAsync(
                    Text("扫码命令无效", "Comando no válido", "Invalid scan command"),
                    Text("不支持此命令或首页地址无效。", "El comando o la dirección no son válidos.", "The command or home address is invalid."),
                    "OK");
                return;
            }
            if (command is ScanCommandKind.OpenHome or ScanCommandKind.Refresh)
            {
                var action = command == ScanCommandKind.OpenHome
                    ? Text("打开首页", "Abrir inicio", "Open home")
                    : Text("刷新当前页面", "Actualizar la página", "Refresh current page");
                if (await DisplayAlertAsync(
                    Text("执行扫码命令", "Ejecutar comando", "Run scan command"),
                    action, Text("继续", "Continuar", "Continue"), Text("取消", "Cancelar", "Cancel")))
                {
                    if (command == ScanCommandKind.OpenHome)
                    {
                        OnHomeClicked(sender, e);
                    }
                    else
                    {
                        OnRefreshClicked(sender, e);
                    }
                }
                return;
            }

            var confirmed = await DisplayAlertAsync(
                Text("更改首页", "Cambiar inicio", "Change home"),
                address!.AbsoluteUri + (address.Scheme == Uri.UriSchemeHttp
                    ? Text("\nHTTP 未加密，内容可能被篡改。", "\nHTTP no está cifrado y puede ser modificado.", "\nHTTP is unencrypted and may be altered.")
                    : string.Empty),
                Text("保存", "Guardar", "Save"),
                Text("取消", "Cancelar", "Cancel"));
            if (!confirmed)
            {
                return;
            }
            Preferences.Default.Set(HomePreferenceKey, address.AbsoluteUri);
            homeUrl = address.AbsoluteUri;
            invalidSavedHome = false;
#if ANDROID || IOS || MACCATALYST
            InvalidateMobileRequests();
#endif
#if ANDROID
            RefreshAndroidBridge();
#endif
            ShowWebsite();
            Browser.Source = homeUrl;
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
        if (speaking)
        {
            return;
        }
        speaking = true;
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
            speaking = false;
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
        if (reminderOpen)
        {
            return;
        }
        reminderOpen = true;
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
            reminderOpen = false;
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

    private async Task<NetworkPrintOutcome> OpenNetworkPrinterAsync(string? receipt, Func<bool>? maySubmit, byte[]? structuredBytes = null)
    {
        if (printerOpen)
        {
            throw new InvalidOperationException("Printer is busy.");
        }
        printerOpen = true;
        try
        {
            var page = new NetworkPrinterPage(receipt, maySubmit, structuredBytes);
            await Navigation.PushModalAsync(new NavigationPage(page));
            return await page.Result;
        }
        finally
        {
            printerOpen = false;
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

    private async Task<NetworkPrintOutcome> OpenBlePrinterAsync(string? receipt, Func<bool>? maySubmit, byte[]? structuredBytes = null)
    {
        if (printerOpen)
        {
            throw new InvalidOperationException("Printer is busy.");
        }
        printerOpen = true;
        try
        {
            var page = new BlePrinterPage(receipt, maySubmit, structuredBytes);
            await Navigation.PushModalAsync(new NavigationPage(page));
            return await page.Result;
        }
        finally
        {
            printerOpen = false;
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (Application.Current is { } application)
        {
            application.RequestedThemeChanged += OnRequestedThemeChanged;
        }
        ApplyToolbarAppearance(toolbarAppearance);
        CollapseToolbar();
    }

    private void WakeToolbar()
    {
        ToolbarActions.IsVisible = true;
        FloatingToolbar.Opacity = 1;
        ScheduleToolbarCollapse();
    }

    private void CollapseToolbar()
    {
        toolbarTimer?.Cancel();
        ToolbarActions.IsVisible = false;
        FloatingToolbar.Opacity = toolbarAppearance.IdleOpacity;
        PositionToolbar();
    }

    private void ScheduleToolbarCollapse()
    {
        toolbarTimer?.Cancel();
        var cancellation = new CancellationTokenSource();
        toolbarTimer = cancellation;
        _ = CollapseToolbarAsync(cancellation);
    }

    private async Task CollapseToolbarAsync(CancellationTokenSource cancellation)
    {
        try
        {
            await Task.Delay(toolbarAppearance.CollapseDelayMs, cancellation.Token);
            if (ReferenceEquals(toolbarTimer, cancellation) && !draggingToolbar)
            {
                CollapseToolbar();
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(toolbarTimer, cancellation))
            {
                toolbarTimer = null;
            }
            cancellation.Dispose();
        }
    }

    private async void OnToolbarSettingsClicked(object? sender, EventArgs e)
    {
        WakeToolbar();
        var home = Text("设置首页", "Configurar inicio", "Set home");
        var back = Text("返回上一页", "Volver", "Go back");
        var goHome = Text("打开首页", "Abrir inicio", "Open home");
        var demo = Text("本地演示", "Demostración local", "Local demo");
        var resetHome = Text("使用本地演示作为首页", "Usar demostración como inicio", "Use local demo as home");
        var speak = Text("朗读", "Leer", "Speak");
        var stop = Text("停止朗读", "Detener voz", "Stop speech");
        var reminders = Text("提醒", "Recordatorios", "Reminders");
        var network = Text("网络打印", "Impresora de red", "Network printer");
        var bluetooth = Text("蓝牙打印", "Impresora Bluetooth", "Bluetooth printer");
        var selection = await DisplayActionSheetAsync(
            Text("设置与工具", "Ajustes y herramientas", "Settings and tools"),
            Text("取消", "Cancelar", "Cancel"), null,
            home, back, goHome, demo, resetHome, speak, stop, reminders, network, bluetooth);
        if (selection == home) { OnSettingsClicked(sender, e); }
        else if (selection == back) { OnBackClicked(sender, e); }
        else if (selection == goHome) { OnHomeClicked(sender, e); }
        else if (selection == demo)
        {
            ShowDemo();
            await NavigateDemoHomeAsync();
        }
        else if (selection == resetHome)
        {
            if (!string.IsNullOrEmpty(Preferences.Default.Get(HomePreferenceKey, string.Empty)) &&
                !await DisplayAlertAsync(
                    Text("恢复本地首页", "Restaurar inicio local", "Restore local home"),
                    Text("已保存的首页地址将被清除。继续吗？", "Se borrará la dirección de inicio guardada. ¿Continuar?", "The saved home address will be removed. Continue?"),
                    Text("继续", "Continuar", "Continue"), Text("取消", "Cancelar", "Cancel")))
            {
                return;
            }
            Preferences.Default.Remove(HomePreferenceKey);
            homeUrl = string.Empty;
            invalidSavedHome = false;
#if ANDROID
            RefreshAndroidBridge();
#endif
            OnHomeClicked(sender, e);
        }
        else if (selection == speak) { OnSpeakClicked(sender, e); }
        else if (selection == stop) { OnStopSpeechClicked(sender, e); }
        else if (selection == reminders) { OnReminderClicked(sender, e); }
        else if (selection == network) { OnPrinterClicked(sender, e); }
        else if (selection == bluetooth) { OnBlePrinterClicked(sender, e); }
    }

    protected override void OnDisappearing()
    {
        if (Application.Current is { } application)
        {
            application.RequestedThemeChanged -= OnRequestedThemeChanged;
        }
        toolbarTimer?.Cancel();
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
            Text("请输入 HTTP、HTTPS 或 file:/// 地址", "Introduzca una dirección HTTP, HTTPS o file:///", "Enter an HTTP, HTTPS or file:/// address"),
            Text("保存", "Guardar", "Save"),
            Text("取消", "Cancelar", "Cancel"),
            initialValue: homeUrl,
            keyboard: Keyboard.Url);
        if (value is null)
        {
            return;
        }

        if (!WebAddress.TryParsePage(value, out var address))
        {
            await DisplayAlertAsync(
                Text("地址无效", "Dirección no válida", "Invalid address"),
                Text("请输入不含用户名和密码的 HTTP、HTTPS 或本地 file:/// 地址。", "Introduzca una dirección HTTP, HTTPS o file:/// local sin credenciales.", "Enter an HTTP, HTTPS or local file:/// address without credentials."),
                "OK");
            return;
        }

        if (address!.Scheme == Uri.UriSchemeHttp &&
            !await DisplayAlertAsync(Text("不安全的连接", "Conexión insegura", "Insecure connection"),
                Text("HTTP 未加密，内容可能被篡改。仍要使用吗？", "HTTP no está cifrado y puede ser modificado. ¿Continuar?", "HTTP is unencrypted and may be altered. Continue?"),
                Text("继续", "Continuar", "Continue"), Text("取消", "Cancelar", "Cancel")))
        {
            return;
        }
        Preferences.Default.Set(HomePreferenceKey, address.AbsoluteUri);
        homeUrl = address.AbsoluteUri;
#if ANDROID || IOS || MACCATALYST
        InvalidateMobileRequests();
#endif
        invalidSavedHome = false;
#if ANDROID
        RefreshAndroidBridge();
#endif
        ShowWebsite();
        Browser.Source = homeUrl;
    }

    private void OnNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (showingDemo && (!Browser.IsVisible || string.Equals(e.Url, "about:blank", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }
#if ANDROID || IOS || MACCATALYST
        InvalidateMobileRequests();
#endif
        if (!WebAddress.TryParsePage(e.Url, out _))
        {
            e.Cancel = true;
            ShowStatus(Text("页面地址无效。", "La dirección de la página no es válida.", "Invalid page address."));
            return;
        }

        pendingUrl = e.Url;
        StatusLabel.IsVisible = false;
    }

    private void OnNavigated(object? sender, WebNavigatedEventArgs e)
    {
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
