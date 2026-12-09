using System.Globalization;

namespace MauiH5Shell.App;

public partial class DemoPage : ContentPage
{
    public DemoPage()
    {
        InitializeComponent();
        switch (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
        {
            case "zh":
                Title = "本地演示";
                StatusLabel.Text = "本地预览不支持扫码或打印；请使用已配置的站点体验设备功能。";
                break;
            case "es":
                Title = "Demostración local";
                StatusLabel.Text = "La vista local no admite escaneo ni impresión; use el sitio configurado para probarlos.";
                break;
            default:
                Title = "Local demo";
                StatusLabel.Text = "Local preview does not support scanning or printing; use the configured site for device features.";
                break;
        }
    }
}
