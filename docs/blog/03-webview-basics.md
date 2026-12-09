# 第 3 篇：用 WebView 加载 H5 网站

## 从原生页面走到网页

上一篇运行了 MAUI 模板。现在，我们把模板中的计数器换成 WebView，让应用能打开一个网页。

本篇只解决最基础的页面承载和导航，不提供原生桥接，也不代表应用已经适合生产使用。

## 1. 页面结构

在 `MainPage.xaml` 中使用两行 Grid：第一行放返回、刷新和首页按钮，第二行交给 WebView。

```xml
<?xml version="1.0" encoding="utf-8" ?>
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             x:Class="MauiH5Shell.App.MainPage">
  <Grid RowDefinitions="Auto,*">
    <Grid Padding="12,8" ColumnDefinitions="*,*,*" ColumnSpacing="8">
        <Button x:Name="BackButton" Grid.Column="0" Text="Back"
                Clicked="OnBackClicked" IsEnabled="False" />
        <Button x:Name="RefreshButton" Grid.Column="1" Text="Refresh"
                Clicked="OnRefreshClicked" />
        <Button x:Name="HomeButton" Grid.Column="2" Text="Home"
                Clicked="OnHomeClicked" />
    </Grid>
    <WebView x:Name="Browser" Grid.Row="1" Navigated="OnNavigated" />
  </Grid>
</ContentPage>
```

使用 `*` 分配剩余空间，页面内容就不会被固定高度限制。按钮使用系统当前界面语言选择中文、英语或西班牙语。

## 2. 加载首页

在本章的 `MainPage.xaml.cs` 中设置首页，并实现三个按钮和导航完成事件：

```csharp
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
```

初始化界面后执行 `Browser.Source = HomeUrl;`。这是一个公开的示例地址；实际接入自己的业务站点时需要替换。本章节点还没有提供用户配置地址的界面，后续章节会继续扩展这个页面。

## 3. 返回、刷新和首页

返回之前先检查 `CanGoBack`，防止没有历史记录时执行无效操作：

```csharp
if (Browser.CanGoBack)
{
    Browser.GoBack();
}
```

刷新使用 `Browser.Reload()`，首页则重新设置 `Browser.Source`。每次导航结束后，根据 `Browser.CanGoBack` 更新按钮状态。

## 4. 运行和验证

Android 清单已包含 `INTERNET` 权限。根据开发环境构建并在设备或模拟器中启动：

```powershell
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-android37.0
dotnet build .\src\MauiH5Shell.App\MauiH5Shell.App.csproj -f net11.0-windows10.0.19041.0
```

检查首页是否加载、刷新是否生效、没有历史时返回按钮是否禁用。可使用包含同站点链接的 HTTPS 测试页面验证返回；示例首页不保证提供此类链接。

Windows 还需要可用的 WebView2 Runtime；Apple 平台需要匹配的 Xcode 和工作负载。不同平台的 WebView 行为不完全相同，应分别测试。

## 当前限制

这个版本还没有实现导航白名单、地址校验、加载错误提示或受信任来源控制，**不应接入敏感业务，也不应直接发布到商店**。下一篇会处理地址配置和错误恢复；后续再设计安全桥接。

[返回系列总序](https://github.com/densen2014/MauiH5Shell/tree/main/docs/blog/00-foreword.md)
