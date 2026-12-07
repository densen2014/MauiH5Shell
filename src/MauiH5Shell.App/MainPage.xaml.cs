using System.Globalization;

namespace MauiH5Shell.App;

public partial class MainPage : ContentPage
{
    private const string HomeUrl = "https://example.com/";

    public MainPage()
    {
        InitializeComponent();

        switch (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
        {
            case "zh":
                BackButton.Text = "返回";
                RefreshButton.Text = "刷新";
                HomeButton.Text = "首页";
                break;
            case "es":
                BackButton.Text = "Atrás";
                RefreshButton.Text = "Actualizar";
                HomeButton.Text = "Inicio";
                break;
            default:
                BackButton.Text = "Back";
                RefreshButton.Text = "Refresh";
                HomeButton.Text = "Home";
                break;
        }

        Browser.Source = HomeUrl;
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
        Browser.Source = HomeUrl;
    }

    private void OnNavigated(object? sender, WebNavigatedEventArgs e)
    {
        BackButton.IsEnabled = Browser.CanGoBack;
    }
}
