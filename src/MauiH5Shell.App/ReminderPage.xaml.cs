using System.Globalization;
using MauiH5Shell.Core.Reminders;
#if ANDROID || IOS
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;
#endif

namespace MauiH5Shell.App;

public partial class ReminderPage : ContentPage
{
    private readonly string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    private bool busy;
#if ANDROID || IOS
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly List<NotificationRequest> pending = [];
#endif

    public ReminderPage()
    {
        InitializeComponent();
        Title = Text("提醒", "Recordatorio", "Reminder");
        DateLabel.Text = Text("日期", "Fecha", "Date");
        TimeLabel.Text = Text("时间", "Hora", "Time");
        MessageLabel.Text = Text("内容", "Mensaje", "Message");
        PendingLabel.Text = Text("待发送提醒", "Recordatorios pendientes", "Pending reminders");
        PendingPicker.Title = Text("选择提醒", "Seleccione un recordatorio", "Select a reminder");
        RefreshButton.Text = Text("刷新提醒", "Actualizar recordatorios", "Refresh reminders");
        ScheduleButton.Text = Text("添加提醒", "Añadir recordatorio", "Add reminder");
        CancelReminderButton.Text = Text("取消所选提醒", "Cancelar selección", "Cancel selected reminder");
        CloseButton.Text = Text("关闭", "Cerrar", "Close");
        var initialTime = DateTime.Now.AddMinutes(5);
        ReminderDate.Date = initialTime.Date;
        ReminderTime.Time = initialTime.TimeOfDay;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
#if ANDROID || IOS
        await RefreshAsync();
#endif
    }

    private async void OnScheduleClicked(object? sender, EventArgs e)
    {
        if (busy)
        {
            return;
        }
        var message = MessageEntry.Text;
        var date = ReminderDate.Date;
        var time = ReminderTime.Time;
        if (!ReminderValidation.IsValidMessage(message) ||
            date is null || time is null ||
            !ReminderValidation.TryGetTime(date.Value.Date.Add(time.Value), DateTimeOffset.Now, TimeZoneInfo.Local, out var notifyTime))
        {
            await DisplayAlertAsync(Title, Text("请输入内容并选择有效的未来时间。", "Introduzca un mensaje y una hora futura válida.", "Enter a message and a valid future time."), "OK");
            return;
        }

        SetBusy(true);
        var submitted = false;
        try
        {
#if ANDROID || IOS
            await Gate.WaitAsync();
            try
            {
                var service = LocalNotificationCenter.Current;
                if (!await service.AreNotificationsEnabled() && !await service.RequestNotificationPermission())
                {
                    await DisplayAlertAsync(Title, Text("通知权限未授予。", "No se ha concedido permiso para notificaciones.", "Notification permission was not granted."), "OK");
                    return;
                }

                var scheduled = await service.GetPendingNotificationList();
                var delivered = await service.GetDeliveredNotificationList();
                var id = ReminderIds.Allocate(scheduled.Concat(delivered).Select(item => item.NotificationId));
                submitted = await service.Show(new NotificationRequest
                {
                    NotificationId = id,
                    Title = Title,
                    Description = message,
                    Schedule = new NotificationRequestSchedule { NotifyTime = notifyTime }
                });
                if (!submitted)
                {
                    throw new InvalidOperationException("The notification scheduler rejected the request.");
                }
            }
            finally
            {
                Gate.Release();
            }

            MessageEntry.Text = string.Empty;
            await DisplayAlertAsync(Title, Text("提醒已提交系统。", "Recordatorio enviado al sistema.", "Reminder submitted to the system."), "OK");
#else
            await ShowUnsupportedAsync();
#endif
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("设置提醒失败，请检查系统提醒后再重试。", "No se pudo programar; compruebe los recordatorios antes de reintentar.", "Could not schedule; check system reminders before retrying."), "OK");
        }
        finally
        {
            SetBusy(false);
        }
        if (submitted)
        {
            await RefreshAsync();
        }
    }

    private async void OnCancelReminderClicked(object? sender, EventArgs e)
    {
        if (busy)
        {
            return;
        }
#if ANDROID || IOS
        var selected = PendingPicker.SelectedIndex;
        if (selected < 0 || selected >= pending.Count)
        {
            await DisplayAlertAsync(Title, Text("请选择待发送提醒。", "Seleccione un recordatorio pendiente.", "Select a pending reminder."), "OK");
            return;
        }
        var id = pending[selected].NotificationId;
        SetBusy(true);
        try
        {
            await Gate.WaitAsync();
            try
            {
                var service = LocalNotificationCenter.Current;
                var current = await service.GetPendingNotificationList();
                if (!current.Any(item => item.NotificationId == id))
                {
                    throw new InvalidOperationException("The selected reminder is no longer pending.");
                }
                if (!service.Cancel(id))
                {
                    throw new InvalidOperationException("The notification scheduler rejected the cancellation.");
                }
            }
            finally
            {
                Gate.Release();
            }
            await DisplayAlertAsync(Title, Text("取消请求已提交。", "Solicitud de cancelación enviada.", "Cancellation submitted."), "OK");
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("取消提醒失败或提醒已发送，请刷新后检查。", "No se pudo cancelar o el recordatorio ya se envió; actualice la lista.", "Cancellation failed or the reminder was delivered; refresh and check."), "OK");
        }
        finally
        {
            SetBusy(false);
        }
        await RefreshAsync();
#else
        await ShowUnsupportedAsync();
#endif
    }

    private async void OnRefreshClicked(object? sender, EventArgs e)
    {
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (busy)
        {
            return;
        }
        SetBusy(true);
        try
        {
#if ANDROID || IOS
            await Gate.WaitAsync();
            try
            {
                var requests = await LocalNotificationCenter.Current.GetPendingNotificationList();
                var list = requests.Where(item => ReminderIds.IsOwned(item.NotificationId))
                    .OrderBy(item => item.Schedule?.NotifyTime)
                    .ToList();
                pending.Clear();
                pending.AddRange(list);
                PendingPicker.Items.Clear();
                foreach (var item in pending)
                {
                    PendingPicker.Items.Add($"{item.Schedule?.NotifyTime?.ToLocalTime():g} · {item.Description} (#{item.NotificationId})");
                }
            }
            finally
            {
                Gate.Release();
            }
#else
            await ShowUnsupportedAsync();
#endif
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("无法读取提醒列表。", "No se pudo leer la lista de recordatorios.", "Could not load reminders."), "OK");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e)
    {
        if (busy)
        {
            return;
        }
        try
        {
            await Navigation.PopModalAsync();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            await DisplayAlertAsync(Title, Text("无法关闭页面。", "No se pudo cerrar la página.", "Could not close the page."), "OK");
        }
    }

    protected override bool OnBackButtonPressed()
    {
        return busy || base.OnBackButtonPressed();
    }

    private void SetBusy(bool value)
    {
        busy = value;
        ScheduleButton.IsEnabled = !value;
        CancelReminderButton.IsEnabled = !value;
        RefreshButton.IsEnabled = !value;
        PendingPicker.IsEnabled = !value;
        CloseButton.IsEnabled = !value;
    }

    private Task ShowUnsupportedAsync()
    {
        return DisplayAlertAsync(Title, Text("此平台暂不支持提醒。", "Los recordatorios no están disponibles en esta plataforma.", "Reminders are not available on this platform."), "OK");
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
