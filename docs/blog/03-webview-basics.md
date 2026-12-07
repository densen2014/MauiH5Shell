# 第 3 篇：用 WebView 加载 H5 网站

## 从原生页面走到网页

上一篇运行了 MAUI 模板。现在，我们把模板中的计数器换成 WebView，让应用能打开一个网页。

本篇只解决最基础的页面承载和导航，不提供原生桥接，也不代表应用已经适合生产使用。

## 1. 页面结构

在 `MainPage.xaml` 中使用两行 Grid：第一行放返回、刷新和首页按钮，第二行交给 WebView。

```xml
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
```

使用 `*` 分配剩余空间，页面内容就不会被固定高度限制。按钮使用系统当前界面语言选择中文、英语或西班牙语。

## 2. 加载首页

在 `MainPage.xaml.cs` 中设置首页：

```csharp
private const string HomeUrl = "https://example.com/";
```

初始化界面后执行 `Browser.Source = HomeUrl;`。这是一个公开的示例地址；实际接入自己的业务站点时需要替换。当前版本还没有提供用户配置地址的界面。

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

[返回系列总序](00-foreword.md)
