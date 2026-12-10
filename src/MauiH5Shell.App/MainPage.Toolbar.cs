using MauiH5Shell.Core.Bridge;

namespace MauiH5Shell.App;

public partial class MainPage
{
    private const string ToolbarRightKey = "FloatingToolbar.Right";
    private const string ToolbarYKey = "FloatingToolbar.Y";
    private ToolbarAppearance toolbarAppearance = ToolbarAppearance.Default;
    private bool toolbarRight;
    private double toolbarY;
    private double dragStartX;
    private double dragStartY;
    private bool draggingToolbar;
    private bool toolbarMoved;
    private long lastToolbarDrag;

    private void InitializeToolbar()
    {
        toolbarRight = Preferences.Default.Get(ToolbarRightKey, true);
        var savedY = Preferences.Default.Get(ToolbarYKey, 1d);
        toolbarY = double.IsFinite(savedY) ? Math.Clamp(savedY, 0, 1) : 1;
        ApplyToolbarAppearance(ToolbarAppearance.Default);
        PositionToolbar();
    }

    private void ApplyToolbarAppearance(ToolbarAppearance appearance)
    {
        toolbarAppearance = appearance;
        FloatingToolbar.BackgroundColor = Color.FromArgb(appearance.Background);
        ToolbarHandle.TextColor = Color.FromArgb(appearance.Foreground);
        foreach (var button in new[] { RefreshButton, SettingsButton, ScanButton })
        {
            button.BackgroundColor = Color.FromArgb(appearance.Background);
            button.TextColor = Color.FromArgb(appearance.Foreground);
            button.WidthRequest = appearance.ButtonWidth;
            button.HeightRequest = appearance.ButtonHeight;
        }
        FloatingToolbar.Opacity = ToolbarActions.IsVisible ? 1 : appearance.IdleOpacity;
        if (ToolbarActions.IsVisible)
        {
            ScheduleToolbarCollapse();
        }
    }

    private async Task HandleToolbarRequestAsync(NativeRequest request, Action<string> reply, Func<bool> isCurrent)
    {
        try
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                NativeResult result;
                if (!isCurrent())
                {
                    result = new NativeResult(request.Protocol, request.RequestId, false, null, "Document changed.");
                }
                else if (!ToolbarAppearance.TryParse(request, out var appearance))
                {
                    result = new NativeResult(request.Protocol, request.RequestId, false, null, "Invalid toolbar appearance.");
                }
                else
                {
                    ApplyToolbarAppearance(appearance);
                    result = new NativeResult(request.Protocol, request.RequestId, true, "ok", null);
                }
                reply(result.ToJson());
            });
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await MainThread.InvokeOnMainThreadAsync(() => ShowStatus(Text("无法应用或返回工具栏设置。", "No se pudo aplicar o devolver la configuración de la barra.", "Could not apply or return the toolbar settings.")));
        }
    }

    private void OnToolbarSizeChanged(object? sender, EventArgs e)
    {
        if (!draggingToolbar)
        {
            PositionToolbar();
        }
    }

    private void PositionToolbar() => AbsoluteLayout.SetLayoutBounds(FloatingToolbar,
        new Rect(toolbarRight ? 1 : 0, toolbarY, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));

    private void OnToolbarHandleTapped(object? sender, TappedEventArgs e)
    {
        if (draggingToolbar || (lastToolbarDrag != 0 && Environment.TickCount64 - lastToolbarDrag < 400))
        {
            return;
        }
        if (ToolbarActions.IsVisible)
        {
            CollapseToolbar();
        }
        else
        {
            WakeToolbar();
        }
    }

    private void OnToolbarPanUpdated(object? sender, PanUpdatedEventArgs e)
    {
        var availableWidth = Math.Max(0, ToolbarLayout.Width - FloatingToolbar.Width);
        var availableHeight = Math.Max(0, ToolbarLayout.Height - FloatingToolbar.Height);
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                toolbarTimer?.Cancel();
                draggingToolbar = true;
                toolbarMoved = false;
                dragStartX = (toolbarRight ? 1 : 0) * availableWidth;
                dragStartY = toolbarY * availableHeight;
                FloatingToolbar.Opacity = 1;
                break;
            case GestureStatus.Running:
                toolbarMoved |= Math.Abs(e.TotalX) > 5 || Math.Abs(e.TotalY) > 5;
                var x = availableWidth > 0 ? Math.Clamp((dragStartX + e.TotalX) / availableWidth, 0, 1) : 0;
                var y = availableHeight > 0 ? Math.Clamp((dragStartY + e.TotalY) / availableHeight, 0, 1) : 0;
                AbsoluteLayout.SetLayoutBounds(FloatingToolbar, new Rect(x, y, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
                break;
            case GestureStatus.Completed:
                if (toolbarMoved)
                {
                    var bounds = AbsoluteLayout.GetLayoutBounds(FloatingToolbar);
                    toolbarRight = bounds.X >= 0.5;
                    toolbarY = bounds.Y;
                    Preferences.Default.Set(ToolbarRightKey, toolbarRight);
                    Preferences.Default.Set(ToolbarYKey, toolbarY);
                    lastToolbarDrag = Environment.TickCount64;
                }
                draggingToolbar = false;
                PositionToolbar();
                if (ToolbarActions.IsVisible) { ScheduleToolbarCollapse(); }
                else { FloatingToolbar.Opacity = toolbarAppearance.IdleOpacity; }
                break;
            case GestureStatus.Canceled:
                if (toolbarMoved) { lastToolbarDrag = Environment.TickCount64; }
                draggingToolbar = false;
                PositionToolbar();
                if (ToolbarActions.IsVisible) { ScheduleToolbarCollapse(); }
                else { FloatingToolbar.Opacity = toolbarAppearance.IdleOpacity; }
                break;
        }
    }
}
